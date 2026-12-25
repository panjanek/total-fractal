using static System.Math;

namespace TotalFractal.Cli.Billiards;

internal sealed record Opening(string Wall, double Center, double HalfWidth)
{
    public bool Includes(in Particle b) => b.Face switch
    {
        Face.Right => Wall == "right" && Abs(b.Y - Center) < HalfWidth,
        Face.Left => Wall == "left" && Abs(b.Y - Center) < HalfWidth,
        Face.Top => Wall == "top" && Abs(b.X - Center) < HalfWidth,
        Face.Bottom => Wall == "bottom" && Abs(b.X - Center) < HalfWidth,
        _ => false
    };
}

internal sealed record MapView
{
    public string Axes { get; init; } = "s-p";
    public double X { get; init; } = .5;
    public double Y { get; init; }
    public double Width { get; init; } = 1;
    public double Height { get; init; } = 2;
    public double Angle { get; init; }
    public double LineX { get; init; }
    public int Collisions { get; init; } = 8;
    public double Time { get; init; } = 10;
    public int Ss { get; set; } = 1;
    public double Phase { get; init; }
    public double MeanWeight { get; init; }
    public Opening[] Openings { get; init; } = [];
}

internal sealed record MapChange(double? X = null, double? Y = null, double? Zoom = null, double? Angle = null);

/// <summary>One initial state per subpixel. The map is evaluated at absolute frame time,
/// including deep zooms, so skipped frames and independent stills need no previous state.</summary>
internal sealed class BilliardMap
{
    private readonly MapView view;
    private readonly MapChange end;
    private readonly string study;
    private readonly bool escape;

    public BilliardMap(BilliardRecipe r)
    {
        view = r.Map ?? throw new CliException("A map plot needs a map object.");
        end = r.To.Map ?? new MapChange();
        study = r.Plot.Study;
        escape = study is "escape-time" or "exit" or "survival";
        if (!escape && study is not ("momentum" or "position" or "angle" or "heading" or
            "length" or "sensitivity" or "timed-position"))
            throw new CliException($"Unknown billiard map '{study}'.");
        if (view.Axes is not ("s-p" or "xy" or "y-angle") || view.Ss is < 1 or > 8 ||
            view.Collisions is < 1 or > 10000 || view.MeanWeight is < 0 or > 1 ||
            view.Width is <= 0 or > 1e6 || view.Height is <= 0 or > 1e6 ||
            view.Time is <= 0 or > 1e6 || end.Zoom is < 1e-9 or > 1e12 ||
            new[] { view.X, view.Y, view.LineX, view.Angle, view.Phase, end.X, end.Y, end.Angle }
                .Any(x => x is < -1e6 or > 1e6))
            throw new CliException("Invalid map axes, bounds, collisions, ss, time, angle, zoom or meanWeight.");
        if (study == "survival" && view.Axes != "s-p")
            throw new CliException("Two-way survival uses s-p boundary coordinates.");
        if (view.Openings == null || view.Openings.Any(o => o == null || o.HalfWidth <= 0 ||
            o.Wall is not ("right" or "left" or "top" or "bottom")) || escape != (view.Openings.Length > 0))
            throw new CliException("Specify wall openings only for exit, escape-time or survival.");
        if (r.Path != null || r.Camera != new CameraKey() || r.To.Camera != null ||
            r.Sampling.Boundary != "outer" || r.Sampling.Obstacle != null)
            throw new CliException("Use map coordinates and to.map for initial-condition maps.");
    }

    public void Draw(BilliardTable table, double t, BilliardRecipe r, double gain, int[] palette,
        ParallelOptions parallel, byte[] pixels)
    {
        int ss = view.Ss, samples = ss * ss;
        double x0 = BilliardPlan.Mix(view.X, end.X, t), y0 = BilliardPlan.Mix(view.Y, end.Y, t);
        double zoom = Pow(end.Zoom ?? 1, t);
        double spanX = view.Width / zoom, spanY = view.Height / zoom;
        double angle = BilliardPlan.Mix(view.Angle, end.Angle, t);
        var (v, u) = SinCos(angle * PI / 180);
        Parallel.For(0, r.Height, parallel, row =>
        {
            int dst = (r.Height - 1 - row) * r.Width * 4;
            for (int col = 0; col < r.Width; col++)
            {
                double red = 0, green = 0, blue = 0;
                for (int sy = 0; sy < ss; sy++)
                for (int sx = 0; sx < ss; sx++)
                {
                    double x = x0 + spanX * ((col + (sx + .5) / ss) / r.Width - .5);
                    double y = y0 + spanY * (.5 - (row + (sy + .5) / ss) / r.Height);
                    Particle b;
                    if (view.Axes == "s-p")
                    {
                        if (Abs(y) >= 1) continue;
                        b = table.Launch(x, y);
                    }
                    else
                    {
                        bool line = view.Axes == "y-angle";
                        double startX = line ? view.LineX : x;
                        if (!table.Inside(startX, y)) continue;
                        var (vy, vx) = line ? SinCos((angle + x) * PI / 180) : (v, u);
                        b = new Particle { X = startX, Y = y, U = vx, V = vy };
                    }
                    double value = escape ? Escape(table, b) : Measure(table, b);
                    if (!double.IsFinite(value)) continue;
                    double color = view.Phase + gain * value;
                    int rgb = palette[(int)((color - Floor(color)) * palette.Length) & (palette.Length - 1)];
                    red += rgb >> 16;
                    green += (rgb >> 8) & 255;
                    blue += rgb & 255;
                }
                pixels[dst++] = (byte)Round(blue / samples);
                pixels[dst++] = (byte)Round(green / samples);
                pixels[dst++] = (byte)Round(red / samples);
                pixels[dst++] = 255;
            }
        });
    }

    private int Trace(BilliardTable table, Particle b, out int gate)
    {
        for (int i = 1; i <= view.Collisions; i++)
        {
            table.Hit(ref b);
            for (int k = 0; k < view.Openings.Length; k++)
                if (view.Openings[k].Includes(b))
                {
                    gate = k;
                    return i;
                }
        }
        gate = -1;
        return view.Collisions;
    }

    private double Escape(BilliardTable table, Particle b)
    {
        int f = Trace(table, b, out int gate);
        if (study == "exit") return gate < 0 ? double.NaN : (gate + .5) / view.Openings.Length;
        if (study == "escape-time") return gate < 0 ? double.NaN : (double)f / (view.Collisions + 1);
        int back = Trace(table, b.Reverse(), out _);
        return ((1 - view.MeanWeight) * Min(f, back) + .5 * view.MeanWeight * (f + back)) / view.Collisions;
    }

    private double Measure(BilliardTable table, Particle b)
    {
        double remaining = view.Time, separation = 0, derivative = 1, logScale = 0;
        for (int i = 0; i < view.Collisions; i++)
        {
            var prev = b;
            table.Hit(ref b);
            if (study == "timed-position")
            {
                if (remaining <= b.Length)
                    return .5 + .5 * (prev.X + prev.U * remaining) / table.HalfWidth;
                remaining -= b.Length;
            }
            if (study == "sensitivity")
            {
                // Transport an infinitesimal angular perturbation along the chord and through reflection.
                separation += b.Length * derivative;
                derivative = 2 * table.Curvature(b) * separation / Sqrt(Max(1e-16, 1 - b.P * b.P)) - derivative;
                separation = -separation;
                // Keep the tangent vector finite on long chaotic itineraries.
                double norm = Max(Abs(separation), Abs(derivative));
                if (norm > 1e100)
                {
                    separation /= norm;
                    derivative /= norm;
                    logScale += Log(norm);
                }
            }
        }
        return study switch
        {
            "momentum" => .5 + .5 * b.Momentum / table.HalfWidth,
            "position" => table.Position(b),
            "angle" => .5 + Asin(Clamp(b.P, -1, 1)) / PI,
            "heading" => Atan2(b.V, b.U) / Tau,
            "length" => b.Length / table.Diameter,
            "sensitivity" => (logScale + .5 * Log(Exp(-2 * logScale) + separation * separation + derivative * derivative)) / view.Collisions,
            _ => double.NaN // Timed launch exhausted its collision budget.
        };
    }
}
