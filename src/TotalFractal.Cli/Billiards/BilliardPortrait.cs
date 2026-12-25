using static System.Math;

namespace TotalFractal.Cli.Billiards;

internal sealed record PortraitSpec
{
    public int Orbits { get; init; } = 100;
    public double Start { get; init; } = .25;
    public double Spread { get; init; } = .05;
    public double PRange { get; init; } = 1.99;
    public double Center { get; init; } = .25;
    public double Zoom { get; init; } = 1;
    public string Hits { get; init; } = "outer";
    public double Memory { get; init; }
    public int RingStarts { get; init; }
    public double RingSpan { get; init; } = .164;
    public bool Symmetry { get; init; }
    public int Window { get; init; }
}

/// <summary>Long trajectories in boundary position / tangential speed coordinates.</summary>
internal sealed class BilliardPortrait
{
    private readonly PortraitSpec spec;
    private readonly BilliardRecipe recipe;
    private readonly ParallelOptions parallel;
    private readonly (int Index, byte[]? Pixels)[] history;

    public BilliardPortrait(BilliardRecipe r, TableSpec end, ParallelOptions parallel)
    {
        recipe = r;
        this.parallel = parallel;
        spec = r.Portrait ?? throw new CliException("A portrait needs a portrait object.");
        if (r.Plot.Study != "archipelago" || r.Path != null || r.Camera != new CameraKey() || r.To.Camera != null)
            throw new CliException("Use archipelago and portrait coordinates for a portrait.");
        if (spec.Orbits < 1 || spec.Orbits > r.Sampling.Points || spec.RingStarts < 0 ||
            spec.RingStarts > spec.Orbits || spec.PRange is <= 0 or > 2 || spec.RingSpan is <= 0 or >= 1 ||
            spec.Start is < 0 or > 1 || spec.Spread is < 0 or > 1 || spec.Center is < 0 or > 1 ||
            spec.Zoom is <= 0 or > 1e6 || r.To.PortraitZoom is <= 0 or > 1e6 || spec.Window is < 0 or > 2)
            throw new CliException("Invalid portrait sampling, view or window.");
        if (spec.Hits is not ("all" or "outer" or "obstacle") || spec.Memory is < 0 or > 1 ||
            r.Table.Obstacles.Length == 0 && (spec.Memory > 0 || spec.Hits == "obstacle"))
            throw new CliException("Invalid portrait boundary filter or obstacle memory.");
        if (spec.Symmetry && (r.Table.Obstacles.Length != 0 || spec.Center != .25))
            throw new CliException("Portrait symmetry needs a clear table centred at .25.");
        if (spec.RingStarts > 0)
        {
            if (r.Table.Shape != "stadium" || r.Table.Obstacles.Length > 0 || r.Sampling.Boundary != "outer" ||
                r.Table.HalfLength <= 0 || end.HalfLength <= 0)
                throw new CliException("Ring starts need an unobstructed stadium with positive halfLength.");
            _ = Pivot(r.Table);
            _ = Pivot(end);
        }
        history = new (int, byte[]?)[2 * spec.Window + 1];
    }

    // At the upper-right vertex of a four-hit bow tie, a vertical incoming
    // ray reflects towards the origin. Solve the normal-bisector condition.
    private (double S, double P) Pivot(TableSpec table)
    {
        double a = table.HalfLength / table.Radius, b = (table.CapX ?? table.Radius) / table.Radius;
        double lo = 0, hi = PI / 2;
        for (int i = 0; i < 55; i++)
        {
            double q = (lo + hi) / 2;
            var (y, cos) = SinCos(q);
            double x = a + b * cos;
            if (cos / b * (Sqrt(x * x + y * y) + y) > x * y) lo = q;
            else hi = q;
        }
        var (sn, cs) = SinCos(hi);
        double p = cs / Sqrt(cs * cs + b * b * sn * sn);
        if (p + spec.RingSpan >= 1) throw new CliException("Decrease portrait.ringSpan to keep p below 1.");
        return (hi / (4 * a + Tau), p);
    }

    public void Accumulate(BilliardDensity density, BilliardTable table, TableSpec geometry, double t, int boundary)
    {
        int count = recipe.Sampling.Points, n = spec.Orbits;
        double zoom = BilliardPlan.Mix(spec.Zoom, recipe.To.PortraitZoom, t);
        var pivot = spec.RingStarts > 0 ? Pivot(geometry) : default;
        density.Accumulate((lane, stride, layer) =>
        {
            for (int orbit = lane; orbit < n; orbit += stride)
            {
                double s = spec.Start + spec.Spread * Sin((orbit + (double)recipe.Sampling.Seed) * 1.1268);
                double p = ((orbit + .5) / n - .5) * spec.PRange;
                if (orbit < spec.RingStarts)
                {
                    s = pivot.S;
                    p = pivot.P + spec.RingSpan * (orbit + .5) / spec.RingStarts;
                }
                var ball = table.Sample(s, p, boundary);
                int age = 1000;
                double last = 0;
                int steps = count / n + (orbit < count % n ? 1 : 0);
                for (int k = 0; k < steps; k++)
                {
                    table.Hit(ref ball);
                    if (ball.Face == Face.Obstacle)
                    {
                        last = ball.P;
                        age = 0;
                        if (spec.Hits == "outer") continue;
                    }
                    else
                    {
                        age++;
                        if (spec.Hits == "obstacle") continue;
                    }
                    double position = spec.Hits == "outer" ? table.OuterPosition(ball) : table.Position(ball);
                    double offset = position - spec.Center;
                    double x = (offset - Floor(offset + .5)) * .96 * recipe.Width * zoom;
                    double y = ball.P * .47 * recipe.Height * zoom;
                    if (spec.Symmetry)
                    {
                        density.Deposit(layer, x, y, .25);
                        density.Deposit(layer, -x, y, .25);
                        density.Deposit(layer, x, -y, .25);
                        density.Deposit(layer, -x, -y, .25);
                    }
                    else
                    {
                        double weight = spec.Memory == 0 ? 1 :
                            Exp(spec.Memory * (-1.5 + 3 * Exp(-.215 * Max(0, age - 1)) * (1 + last)));
                        density.Deposit(layer, x, y, weight);
                    }
                }
            }
        });
    }

    // Centred triangular shutter. Cache by absolute frame so a still, range and full video agree.
    public void Expose(int index, byte[] pixels, Action<int, byte[]> draw)
    {
        int radius = spec.Window;
        if (radius == 0)
        {
            draw(index, pixels);
            return;
        }
        byte[][] sources = new byte[history.Length][];
        for (int j = -radius; j <= radius; j++)
        {
            int f = Clamp(index + j, 0, recipe.Frames - 1);
            ref var entry = ref history[f % history.Length];
            if (entry.Pixels == null || entry.Index != f)
            {
                entry.Pixels ??= new byte[recipe.Width * recipe.Height * 4];
                draw(f, entry.Pixels);
                entry.Index = f;
            }
            sources[j + radius] = entry.Pixels;
        }
        Parallel.For(0, recipe.Height, parallel, row =>
        {
            int end = (row + 1) * recipe.Width * 4;
            int divisor = (radius + 1) * (radius + 1);
            for (int i = row * recipe.Width * 4; i < end; i++)
            {
                int sum = 0;
                for (int j = -radius; j <= radius; j++)
                    sum += (radius + 1 - Abs(j)) * sources[j + radius][i];
                pixels[i] = (byte)((sum + divisor / 2) / divisor);
            }
        });
    }
}
