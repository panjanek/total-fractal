using TotalFractal.Cli.Billiards;
using static System.Math;

internal sealed partial class Renderer
{
    private void Surface(double t, byte[] pixels)
    {
        var g = shot.Table(t);
        double approach = shot.Dolly?.Approach(t) ?? 0;
        var camera = new BilliardCamera(recipe, t, approach, shot.Dolly?.Focal ?? 1);
        double gain = shot.Gain + ((shot.Dolly?.InsideGain ?? shot.Gain) - shot.Gain) * approach;
        int count = SampleCount(t, shot.Points ?? 5_100_000);
        var sampler = new SurfaceSampler(shot.Pattern ?? "r2", 0, count, BaseCount(shot.Points ?? 5_100_000), .96);
        density!.Accumulate((lane, stride, layer) =>
        {
            for (int i = lane; i < count; i += stride)
            {
                var (s, p) = sampler.Launch(i);
                Ray a = g.Launch(s, p);
                Ray b = a;
                g.Hit(ref b);
                Ray c = b;
                g.Hit(ref c);
                (double x, double y, double z) = shot.Kind switch
                {
                    "inside" => ((a.x + b.x + c.x) / 3, (a.y + b.y + c.y) / 3, (a.p + b.p + c.p) / 3),
                    "square" => ((b.x - a.x) / 2, (b.y - a.y) / 2, c.p),
                    "tilt" => ((a.x - c.x) / 2, (a.y - c.y) / 2, b.p),
                    _ => throw new InvalidOperationException(shot.Kind)
                };
                camera.Deposit(density, layer, x, y, z);
            }
        });
        density.Finish(pixels, gain * width * height / count);
    }

    private void Section(double t, byte[] pixels)
    {
        var g = shot.Table(t);
        const int orbits = 360;
        int steps = Max(3500, (int)(30000d * width * height / (1920 * 1080)));
        density!.Accumulate((lane, stride, layer) =>
        {
            for (int i = lane; i < orbits; i += stride)
            {
                double x = (.17 + .7548776662466927 * i) % 1;
                double u = (.34 + .5698402909980532 * i) % 1;
                Ray q = new(x * 1.48, 0, u, Sqrt(1 - u * u));
                double rate = Growth(g, q, 52) / 52;
                double weight = .10 + .88 * Exp(-10 * rate);
                for (int j = 0; j < steps; j++)
                {
                    var old = q;
                    g.Hit(ref q);
                    if ((old.y < 0) == (q.y < 0)) continue;
                    // Exact y=0 crossing on the flight. Include reflections in both symmetry axes.
                    double pos = (old.x - old.y * old.u / old.v) / 1.48 * .485 * width;
                    double v = old.u * .485 * height;
                    density.Deposit(layer, pos, v, weight);
                    density.Deposit(layer, -pos, v, weight);
                    density.Deposit(layer, pos, -v, weight);
                    density.Deposit(layer, -pos, -v, weight);
                }
            }
        });
        density.Finish(pixels, shot.Gain * width * height / (orbits * steps));
    }

    // Citadel averages nine rendered frames at the output rate, including for a
    // single still. Clamp at the shot ends so an excerpt has the same exposure.
    private static readonly int[] Weights = [1, 4, 9, 14, 18, 14, 9, 4, 1];
    private readonly (int Index, byte[]? Pixels)[] ring = new (int, byte[]?)[Weights.Length];

    private void Expose(int frame, byte[] pixels)
    {
        byte[][] sources = new byte[Weights.Length][];
        int total = Weights.Sum();
        for (int j = 0; j < Weights.Length; j++)
        {
            int index = Clamp(frame + j - Weights.Length / 2, 0, shot.Frames - 1);
            ref var entry = ref ring[index % ring.Length];
            if (entry.Pixels == null || entry.Index != index)
            {
                entry.Pixels ??= new byte[pixels.Length];
                Section(index / (shot.Frames - 1d), entry.Pixels);
                entry.Index = index;
            }
            sources[j] = entry.Pixels;
        }
        Parallel.For(0, height, y =>
        {
            for (int i = y * width * 4; i < (y + 1) * width * 4; i++)
            {
                int sum = 0;
                for (int j = 0; j < Weights.Length; j++) sum += sources[j][i] * Weights[j];
                pixels[i] = (byte)((sum + total / 2) / total);
            }
        });
    }
}
