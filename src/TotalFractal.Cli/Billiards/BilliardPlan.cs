namespace TotalFractal.Cli.Billiards;

internal enum Surface { Lantern, ThreeFlights, Staircase, Nautilus, Doublet, Orchid, Kite, Crossing }

internal sealed class BilliardPlan
{
    private readonly BilliardRecipe recipe;
    private readonly BilliardMap? map;
    private readonly BilliardPortrait? portrait;
    private readonly Surface study;
    private readonly int boundary, cells;
    private readonly int[] palette;
    private readonly ParallelOptions parallel;
    private BilliardDensity? density;

    public BilliardPlan(BilliardRecipe r, int workers, int? strata = null)
    {
        recipe = r;
        if (r.Width < 2 || r.Height < 2 || (long)r.Width * r.Height > 36_000_000 ||
            r.Frames is < 1 or > 1_000_000 || !(r.Fps is > 0 and <= 1000) ||
            r.Poster < 0 || r.Poster >= r.Frames || workers < 1)
            throw new CliException("Invalid dimensions, frames, fps, poster or worker count.");
        if (r.Motion is not ("linear" or "ease" or "loop" or "cycle") || !(r.Ease is >= 0 and <= 1))
            throw new CliException("Use linear, ease, loop or cycle motion and ease in [0,1].");
        if (!(r.Plot.Gain is > 0 and <= 1e6) || r.To.Gain is <= 0 or > 1e6 ||
            r.Plot.Blur is < 0 or > .5 || r.Sampling.Points is < 1 or > 500_000_000)
            throw new CliException("Invalid gain, blur or point count.");
        if (r.Plot.SplatSigma is double sigma && (sigma is < .25 or > 3 || r.Plot.Type == "map"))
            throw new CliException("Use splatSigma in [0.25,3] for surfaces or portraits.");
        if (r.Sampling.Pattern is not ("r2" or "random" or "stratified") ||
            (r.Plot.Type != "surface" && r.Sampling.Pattern != "r2"))
            throw new CliException("Use sampling.pattern r2, random or stratified on a surface.");
        cells = strata ?? r.Sampling.Points;
        if (cells is < 1 or > 500_000_000) throw new ArgumentOutOfRangeException(nameof(strata));
        r.Table.Validate();
        if (r.To.Table?.Obstacles is { } changes &&
            (changes.Length != r.Table.Obstacles.Length || changes.Any(o => o == null)))
            throw new CliException("Give one target per obstacle, in the same order.");
        var final = Geometry(1);
        final.Validate();
        // Cover mixed changes of wall and obstacle size with a conservative envelope.
        if (r.To.Table != null && final.Obstacles.Length > 0)
        {
            var smallest = r.Table with
            {
                HalfLength = Math.Min(r.Table.HalfLength, final.HalfLength),
                Radius = Math.Min(r.Table.Radius, final.Radius),
                CapX = r.Table.Shape == "rectangle" ? null :
                    Math.Min(r.Table.CapX ?? r.Table.Radius, final.CapX ?? final.Radius),
                Obstacles = r.Table.Obstacles.Zip(final.Obstacles, (a, b) => a with
                {
                    Radius = Math.Max(a.Radius, b.Radius),
                    RadiusY = Math.Max(a.Vertical(), b.Vertical())
                }).ToArray()
            };
            smallest.Validate();
        }
        boundary = r.Sampling.Boundary switch
        {
            "outer" when r.Sampling.Obstacle == null => -2,
            "all" when r.Sampling.Obstacle == null => -1,
            "obstacle" when (uint)(r.Sampling.Obstacle ?? 0) < r.Table.Obstacles.Length => r.Sampling.Obstacle ?? 0,
            _ => throw new CliException("Use outer, all or obstacle with a valid zero-based obstacle index.")
        };
        r.Camera.Validate();
        r.To.Camera?.Validate();
        if (r.Camera.At != null || r.To.Camera?.At != null ||
            r.Camera.Distance == null && r.To.Camera?.Distance != null)
            throw new CliException("Use at only on path keys. Set camera.distance for perspective.");
        if (r.Path is { } path)
        {
            if (r.To.Camera != null || path.Length < 2 || path.Any(k => k?.At == null) ||
                path[0].At != 0 || path[^1].At != 1 || path.Zip(path.Skip(1)).Any(p => p.First.At >= p.Second.At))
                throw new CliException("Use a camera path with increasing times from 0 to 1, or to.camera.");
            foreach (var k in path)
            {
                k.Validate();
                if (k.Distance != null && r.Camera.Distance == null)
                    throw new CliException("Set camera.distance for perspective.");
            }
        }
        palette = BilliardPalette.Create(r.Plot.Palette);
        parallel = new ParallelOptions { MaxDegreeOfParallelism = workers };
        if (r.Plot.Type != "portrait" && (r.Portrait != null || r.To.PortraitZoom != null))
            throw new CliException("Portrait settings need plot.type portrait.");
        if (r.Plot.Type == "map")
        {
            map = new BilliardMap(r);
            return;
        }
        if (r.Map != null || r.To.Map != null) throw new CliException("Map settings need plot.type map.");
        if (r.Plot.Type == "portrait")
        {
            portrait = new BilliardPortrait(r, final, parallel);
            return;
        }
        if (r.Plot.Type != "surface") throw new CliException("Expected a map, portrait or surface plot.");
        study = r.Plot.Study switch
        {
            "lantern" => Surface.Lantern,
            "three-flights" => Surface.ThreeFlights,
            "staircase" => Surface.Staircase,
            "nautilus" => Surface.Nautilus,
            "doublet" => Surface.Doublet,
            "orchid" => Surface.Orchid,
            "kite" => Surface.Kite,
            "crossing" => Surface.Crossing,
            _ => throw new CliException($"Unknown billiard surface '{r.Plot.Study}'.")
        };
    }

    private TableSpec Geometry(double t)
    {
        var table = recipe.Table;
        var end = recipe.To.Table;
        if (end == null) return table;
        var obstacles = table.Obstacles;
        if (end.Obstacles is { } changes)
            obstacles = obstacles.Zip(changes, (o, change) => o with
            {
                Radius = Mix(o.Radius, change.Radius, t),
                RadiusY = change.RadiusY == null ? o.RadiusY : Mix(o.Vertical(), change.RadiusY, t)
            }).ToArray();
        return table with
        {
            HalfLength = Mix(table.HalfLength, end.HalfLength, t),
            Radius = Mix(table.Radius, end.Radius, t),
            CapX = end.CapX == null ? table.CapX : Mix(table.CapX ?? table.Radius, end.CapX, t),
            Obstacles = obstacles
        };
    }

    internal static double Mix(double v, double? end, double t) => end is double b ? (1 - t) * v + t * b : v;

    private double Time(int index)
    {
        double u = recipe.Frames == 1 ? 0 : (double)index / (recipe.Frames - 1);
        return recipe.Motion switch
        {
            "ease" => u - recipe.Ease * Math.Sin(Math.Tau * u) / Math.Tau,
            "loop" => .5 - .5 * Math.Cos(Math.Tau * index / recipe.Frames),
            "cycle" => (double)index / recipe.Frames,
            _ => u
        };
    }

    public void Draw(int index, byte[] buffer)
    {
        if (portrait == null) DrawFrame(index, buffer);
        else portrait.Expose(index, buffer, DrawFrame);
    }

    private void DrawFrame(int index, byte[] buffer) => DrawFrame(index, buffer, null);

    internal void DrawFrame(int index, byte[] buffer, BilliardCamera? view)
    {
        double t = Time(index);
        var geometry = Geometry(t);
        var table = new BilliardTable(geometry);
        double gain = Mix(recipe.Plot.Gain, recipe.To.Gain, t);
        if (map != null)
        {
            map.Draw(table, t, recipe, gain, palette, parallel, buffer);
            return;
        }
        density ??= new BilliardDensity(recipe, parallel, palette);
        if (portrait != null) portrait.Accumulate(density, table, geometry, t, boundary);
        else DrawSurface(table, view ?? new BilliardCamera(recipe, t));
        density.Finish(buffer, gain * recipe.Width * recipe.Height / recipe.Sampling.Points);
    }

    private void DrawSurface(BilliardTable table, BilliardCamera camera)
    {
        var sampling = recipe.Sampling;
        int count = sampling.Points;
        var sampler = new SurfaceSampler(sampling.Pattern, sampling.Seed, count, cells);
        density!.Accumulate((lane, stride, layer) =>
        {
            for (int i = lane; i < count; i += stride)
            {
                var (s, p) = sampler.Launch(i);
                var first = table.Sample(s, p, boundary);
                var middle = first;
                table.Hit(ref middle);
                var last = middle;
                table.Hit(ref last);
                PlotSurface(table, camera, layer, first, middle, last);
            }
        });
    }

    private void PlotSurface(BilliardTable table, in BilliardCamera camera, float[] layer,
        in Particle a, in Particle b, in Particle c)
    {
        double w = table.HalfWidth, h = table.HalfHeight;
        (double x, double y, double z) = study switch
        {
            Surface.Lantern => ((a.X + c.X) / (2 * w), (a.Y + c.Y) / (2 * h), b.P),
            Surface.ThreeFlights => Flights(table, a, b, c),
            Surface.Staircase => (2 * table.Position(a) - 1, 2 * table.Position(b) - 1, 2 * table.Position(c) - 1),
            Surface.Nautilus => ((b.X - a.X) / (2 * w), (b.Y - a.Y) / (2 * h), c.P),
            Surface.Doublet => (a.X / w, b.P, c.X / w),
            Surface.Orchid => ((a.X + b.X + c.X) / (3 * w), (a.Y + b.Y + c.Y) / (3 * h), (a.P + b.P + c.P) / 3),
            Surface.Kite => (a.P, 2 * c.Length / table.Diameter - 1, b.P),
            Surface.Crossing => (b.Momentum / w, (b.Length + c.Length) / table.Diameter - 1,
                (b.Length - c.Length) / table.Diameter),
            _ => throw new InvalidOperationException()
        };
        camera.Deposit(density!, layer, x, y, z);
    }

    private static (double, double, double) Flights(BilliardTable table, in Particle a, in Particle b, in Particle c)
    {
        // The launch at a has no recorded incoming leg. Reverse it to recover
        // that distance, then pair it with the flights a → b and b → c.
        var previous = a.Reverse();
        table.Hit(ref previous);
        double scale = 2 / table.Diameter;
        return (scale * previous.Length - 1, scale * b.Length - 1, scale * c.Length - 1);
    }
}
