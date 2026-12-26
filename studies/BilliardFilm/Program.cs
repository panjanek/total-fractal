using System.Globalization;
using System.Text.Json;
using TotalFractal.Cli.Billiards;
using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using TotalFractal.Infrastructure;
using static System.Math;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
bool range = args.Length > 3 && args[3] == "--range";
if (range ? args.Length is < 8 or > 10 : args.Length is < 3 or > 6)
    throw new ArgumentException("Expected cut.json ID output.mp4 [--range width fps start length [scale] [palette]] or cut.json ID still.png frame [width] [palette].");
var shots = JsonSerializer.Deserialize<Shot[]>(File.ReadAllText(args[0]),
    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
if (args[1] == "--outlines")
{
    var tables = shots.ToDictionary(s => s.Id, s => s.Outlines());
    File.WriteAllText(args[2], JsonSerializer.Serialize(tables));
    return 0;
}
var shot = shots.Single(s => s.Id == args[1]);
if (range)
    shot = shot with { Fps = int.Parse(args[5]), SampleScale = args.Length >= 9 ? double.Parse(args[8]) : 1 };
if (args.Length is 6 or 10) shot = shot with { Palette = args[^1], Grade = args[^1] };
if (shot.Fps is not (30 or 60) || !(shot.SampleScale > 0 && shot.SampleScale <= 8) ||
    !(shot.RampFrom >= 0 && shot.RampFrom < shot.RampTo && shot.RampTo <= 1))
    throw new ArgumentException("Expected 30 or 60 fps, scale in (0,8] and an ordered ramp within [0,1].");
int width = args.Length > 4 ? int.Parse(args[4]) : 1920;
int height = width * 9 / 16;
if (width < 32 || width % 32 != 0 || shot.Ss < 1)
    throw new ArgumentException("Use a positive multiple of 32 for width and at least one sample.");
var renderer = new Renderer(shot, width, height);
if (!range && args.Length >= 4)
{
    byte[] image = new byte[width * height * 4];
    int frame = int.Parse(args[3]);
    if ((uint)frame >= shot.Frames) throw new ArgumentOutOfRangeException(nameof(frame));
    renderer.Draw(frame, image);
    ScreenshotWriter.Save(image, width, height, args[2]);
    return 0;
}
int start = range ? int.Parse(args[6]) : 0;
int end = range ? checked(start + int.Parse(args[7])) : shot.Frames;
if (start < 0 || end <= start || end > shot.Frames) throw new ArgumentOutOfRangeException(nameof(start));
var job = new FrameJob { Width = width, Height = height, Fps = shot.Fps, Start = start, End = end, Crf = 12, Video = args[2] };
return FrameOutput.Write(job, shot.Frames, shot.Fps, shot.Name, (index, pixels, _) => renderer.Draw(index, pixels));

// Poster, Start and the two holds use 30 fps reference frames in cut.json.
// A --range start and count use the requested output fps, relative to this shot.
internal sealed record Shot(string Id, string Name, string Kind, int Poster, string? Source = null, int Seconds = 8,
    int Start = 0, double A = 0, double B = 1, double Yaw = 0, double Turn = 0, double Pitch = 0,
    double Zoom = 1, double Gain = 1, string Palette = "moon", int Ss = 1,
    int HoldStart = 0, int HoldEnd = 0, int? Points = null, string? Grade = null,
    CameraKey[]? Flight = null, double? EndGain = null, int Fps = 30, double SampleScale = 1,
    int? DeepPoints = null, double RampFrom = 0, double RampTo = 1,
    double? SplatSigma = null, Dolly? Dolly = null, double UhdScale = 1, double? UhdDeepScale = null,
    string? Pattern = null)
{
    public int Frames => Seconds * Fps;
    public bool IsSection => Id.StartsWith("citadel", StringComparison.Ordinal);

    public static double Ease(double t, double amount) => t - amount * Sin(Tau * t) / Tau;

    // Only the shape eases to rest. The camera and illustration keep moving on their own clocks.
    public double Fraction(double t)
    {
        if (HoldStart + HoldEnd == 0) return A + (B - A) * (IsSection ? t : Ease(t, .74));
        double span = Frames - 1 - (HoldStart + HoldEnd) * Fps / 30d;
        if (span <= 0) throw new ArgumentException("Holds leave no room for motion.");
        double u = Clamp((t * (Frames - 1) - HoldStart * Fps / 30d) / span, 0, 1);
        if (u == 0) return A;
        if (u == 1) return B;
        // A cubic approach stretches the final few percent of the transition.
        double eased = HoldEnd > 0
            ? 1 - Pow(1 - u, 3) * (1 + 2.55 * u)
            : u * u * (3 - 2 * u);
        return A + (B - A) * eased;
    }

    public Arena Table(double t)
    {
        double f = Fraction(t);
        return Kind switch
        {
            "inside" => new Arena(1, 0, .56, f),
            "tilt" => new Arena(1, 0, .56, f, 27),
            "square" => new Arena(1, f),
            "oval" => new Arena(1.48, f, stretch: 1.48),
            _ => throw new InvalidOperationException(Kind)
        };
    }

    private const double Radius = .56;

    public BilliardRecipe SourceRecipe() =>
        BilliardRecipe.Load($"examples/billiards/{Source}.billiard.json");

    public static double Cap(BilliardRecipe r, double t) =>
        BilliardPlan.Mix(r.Table.CapX ?? r.Table.Radius, r.To.Table!.CapX, Ease(t, r.Ease));

    // Export the same frame clock and geometry to the Python compositor.
    public IEnumerable<TableOutline> Outlines()
    {
        var source = Source == null ? null : SourceRecipe();
        for (int i = 0; i < Frames; i++)
        {
            double t = (double)i / (Frames - 1);
            if (Kind == "bounce")
            {
                var o = Circle(i);
                yield return new([1, 1, 0, 0], [[o.X, o.Y, o.Radius, o.Radius, 0]]);
            }
            else if (source == null)
                yield return Table(t).Outline;
            else
            {
                var a = source.Table;
                var b = source.To.Table!;
                if (source.Motion != "ease" || b.Radius != null)
                    throw new InvalidOperationException("Expected an eased stadium with fixed height.");
                double time = Ease(t, source.Ease);
                double half = BilliardPlan.Mix(a.HalfLength, b.HalfLength, time);
                double cap = Cap(source, t);
                var holes = a.Obstacles.Select((o, j) =>
                {
                    double r = BilliardPlan.Mix(o.Radius, b.Obstacles?[j].Radius, time);
                    return new double[] { o.X, o.Y, r, r, 0 };
                }).ToArray();
                yield return new([half + cap, a.Radius, cap, a.Radius], holes);
            }
        }
    }

    // Sample the 30-second track once per frame. The disk stays centred for 5 s,
    // then moves with 0.8 s ramps. Its centre is fixed throughout each collision sequence.
    public ObstacleSpec Circle(int frame)
    {
        const double ramp = .8, length = 25 - ramp;
        static double Ramp(double u) => u / 2 - ramp * Sin(PI * u / ramp) / (2 * PI);
        static double Reflect(double p) => (1 - Radius - 1e-7) * (1 - Abs((p + 1) % 4 - 2));
        double t = Clamp(Start / 30d + frame / (double)Fps - 5, 0, 25);
        double phase = (t < ramp ? Ramp(t) : t > length ? length - Ramp(25 - t) : t - ramp / 2) / length;
        return new(Reflect(6 * phase), Reflect(4 * phase), Radius);
    }
}

// The depth motion has its own clock, independent of rotation and table geometry.
internal sealed record Dolly(double From, double To, bool Retreat, double Focal, double InsideGain)
{
    public double Approach(double t)
    {
        if (!(From >= 0 && From < To && To <= 1 && Focal > 0 && InsideGain > 0))
            throw new ArgumentException("Invalid dolly range, focal length or exposure.");
        double u = Clamp((t - From) / (To - From), 0, 1);
        double a = u * u * (3 - 2 * u);
        return Retreat ? 1 - a : a;
    }
}

internal sealed partial class Renderer
{
    private readonly Shot shot;
    private readonly int width, height, initialPoints;
    private readonly int[] colors;
    private readonly double baseGain;
    private readonly ParallelOptions parallel = new();
    private readonly BilliardRecipe recipe;
    private readonly BilliardPlan? original;
    private readonly BilliardDensity? density;

    public Renderer(Shot shot, int width, int height)
    {
        this.shot = shot;
        this.width = width;
        this.height = height;
        colors = Palette.Create(shot.Palette);
        if (shot.Source != null)
        {
            recipe = shot.SourceRecipe();
            if (shot.Kind == "bounce")
            {
                bool orchid = shot.Source == "square-orchid";
                const double distance = 9;
                recipe = recipe with
                {
                    Motion = "cycle",
                    Camera = new CameraKey(Yaw: -31, Pitch: 14, Zoom: orchid ? .745 : .726, Distance: distance, Lens: distance),
                    To = new BilliardTarget { Camera = new CameraKey(Yaw: 329) },
                    Plot = recipe.Plot with { Gain = orchid ? .5 : .68 },
                    Sampling = recipe.Sampling with { Points = orchid ? 6_600_000 : 10_400_000 }
                };
                recipe.Table.Obstacles[0] = shot.Circle(0);
            }
            recipe = recipe with
            {
                Frames = shot.Kind == "bounce" ? 30 * shot.Fps : shot.Frames,
                Poster = shot.Poster,
                Width = width,
                Height = height
            };
            if (shot.Flight is { Length: > 1 } path)
            {
                recipe = recipe with
                {
                    Camera = path[0] with { At = null },
                    Path = path,
                    To = recipe.To with { Camera = null, Gain = shot.EndGain ?? recipe.To.Gain }
                };
            }
            recipe = recipe with { Plot = recipe.Plot with { SplatSigma = shot.SplatSigma ?? recipe.Plot.SplatSigma } };
            if (shot.Pattern != null)
                recipe = recipe with { Sampling = recipe.Sampling with { Pattern = shot.Pattern } };
            if (shot.Grade != null) recipe.Plot.Palette = shot.Grade;
            if (shot.Points != null) recipe.Sampling.Points = shot.Points.Value;
            initialPoints = recipe.Sampling.Points;
            baseGain = recipe.Plot.Gain;
            if (shot.Kind != "cap") original = new BilliardPlan(recipe, Environment.ProcessorCount, BaseCount(initialPoints));
            return;
        }
        recipe = new BilliardRecipe
        {
            Width = width,
            Height = height,
            Plot = new PlotSpec { Study = shot.Id, SplatSigma = shot.SplatSigma },
            Camera = new CameraKey(Yaw: shot.Yaw, Pitch: shot.Pitch, Zoom: shot.Zoom),
            To = new BilliardTarget { Camera = new CameraKey(Yaw: shot.Yaw + shot.Turn) }
        };
        if (shot.IsSection || shot.Kind != "oval")
            density = new BilliardDensity(recipe, parallel, colors);
    }

    private int BaseCount(int initial) => Min(SampleCount(0, initial), SampleCount(1, initial));

    private int SampleCount(double t, int initial)
    {
        double u = Clamp((t - shot.RampFrom) / (shot.RampTo - shot.RampFrom), 0, 1);
        u = u * u * (3 - 2 * u);
        double a = initial * (width == 3840 ? shot.UhdScale : 1);
        double b = (shot.DeepPoints ?? initial) * (width == 3840 ? shot.UhdDeepScale ?? shot.UhdScale : 1);
        int n = checked((int)Round(shot.SampleScale * (a + (b - a) * u)));
        if (n is < 1 or > 500_000_000) throw new ArgumentOutOfRangeException(nameof(shot));
        return n;
    }

    public void Draw(int frame, byte[] pixels)
    {
        double t = (double)frame / (shot.Frames - 1);
        if (original != null)
        {
            if (shot.Kind == "bounce")
                recipe.Table.Obstacles[0] = shot.Circle(frame);
            recipe.Sampling.Points = SampleCount(t, initialPoints);
            int index = shot.Start * shot.Fps / 30 + frame;
            if (shot.Dolly is { } move && shot.Kind == "bounce")
            {
                double approach = move.Approach(t);
                recipe.Plot.Gain = baseGain + (move.InsideGain - baseGain) * approach;
                var camera = new BilliardCamera(recipe, (double)index / recipe.Frames, approach, move.Focal);
                original.DrawFrame(index, pixels, camera);
            }
            else original.Draw(index, pixels);
        }
        else if (shot.IsSection) Expose(frame, pixels);
        else if (shot.Kind is "cap" or "oval") Map(t, pixels);
        else Surface(t, pixels);
    }
}
