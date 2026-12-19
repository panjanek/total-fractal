using System.Diagnostics;
using System.Globalization;
using OpenTK.Mathematics;
using TotalFractal.Cli.Modes;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Infrastructure;
using TotalFractal.Model;

namespace TotalFractal.Cli.Commands;

/// <summary>tfractal render: one still image of any panel (the CLI successor of --screenshot).</summary>
public static class RenderCommand
{
    public static int Run(CliArgs a)
    {
        QuadraticMap map = Coeffs.Parse(a.Str("coeffs", "z2"));
        string panelName = a.Str("panel", "escape");
        if (panelName.Equals(PathFile.PanelOrbits, StringComparison.OrdinalIgnoreCase))
            return RunOrbits(a, map);
        if (ViewModes.Find(panelName) is PlaneMode plane)
            return RunPlane(a, map, plane);
        Panel panel = ParsePanel(panelName);
        int w = a.Int("width", 1920), h = a.Int("height", 1080);
        int ss = a.Int("ss", 1);
        var settings = new RenderSettings
        {
            MaxIterations = a.Int("maxiter", 5000),
            ColorMap = a.ColorMap("colormap", 3),
            ColorScale = a.Float("color-scale", TotalFractal.Rendering.Renderer.DefaultColorScale),
        };
        float[]? view = a.Floats("view", 3);
        float[]? pair = a.Floats("pair", 2);
        bool thumbnails = a.Flag("thumbnails");
        // Grid-panel options (same meaning as the GUI controls).
        int axis = a.Int("axis", 20), points = a.Int("points", 1000), iterations = a.Int("iterations", 1);
        int splat = a.Int("splat", 1);
        bool plotAll = a.Flag("plotall");
        float intensity = a.Float("intensity", 0.5f);
        string outPath = a.Str("out", "render.png");
        a.EnsureAllUsed();

        int pi = -1, pj = -1;
        if (pair != null || panel == Panel.Coeffs)
        {
            int p = pair is null ? 1 : (int)pair[0], q = pair is null ? 7 : (int)pair[1];
            if (p < 1 || p > 12 || q < 1 || q > 12 || p == q)
                throw new CliException("--pair expects two different coefficient numbers 1..12, e.g. 1,7.");
            pi = Math.Min(p, q) - 1;
            pj = Math.Max(p, q) - 1;
        }

        Vector2 center;
        float halfHeight;
        if (view != null)
        {
            center = new Vector2(view[0], view[1]);
            halfHeight = view[2];
        }
        else if (panel == Panel.Escape)
        {
            float[] v = ViewModes.Escape.AutoFrame(Coeffs64(map), (float)w / h, out string note)!;
            center = new Vector2(v[0], v[1]);
            halfHeight = v[2];
            Console.WriteLine($"auto-framed view: --view {F(center.X)},{F(center.Y)},{F(halfHeight)}  ({note})");
        }
        else
        {
            center = Vector2.Zero;
            halfHeight = 2.5f;
        }

        var sw = Stopwatch.StartNew();
        using var fr = new FrameRenderer(w, h, panel, pi, pj, thumbnails);
        fr.Configure(settings, ss);
        var r = fr.Inner;
        r.SetSeeds(axis, points, new Vector2(-1f, -1f), new Vector2(1f, 1f));
        r.SetMap(map, splat - 1, iterations, settings.MaxIterations, plotAll, settings.ColorMap, intensity);
        r.SetView(center, halfHeight);
        r.RenderFrame();
        byte[] px = r.ReadPixels();
        ScreenshotWriter.Save(px, w, h, outPath);
        Console.WriteLine($"wrote {outPath} ({w}x{h}, ss {ss}, {sw.ElapsedMilliseconds} ms)");
        return 0;
    }

    /// <summary>
    /// Orbit (point-cloud) view: random seeds over the view, iterated through the map, accumulated as a
    /// density and log tone-mapped. Auto-framed from one long orbit unless --view is given.
    /// </summary>
    private static int RunOrbits(CliArgs a, QuadraticMap map)
    {
        int w = a.Int("width", 1920), h = a.Int("height", 1080);
        OrbitSettings os = OrbitOutput.ReadOverrides(a, new OrbitSettings());
        int colorMap = a.ColorMap("colormap", OrbitsMode.DefaultPaletteFor(OrbitsMode.ColorBy(os.ColorBy)));
        float[]? view = a.Floats("view", 3);
        int? seeds = OrbitOutput.SeedsOverride(a);
        float exposure = a.Float("exposure", float.NaN);
        string outPath = a.Str("out", "render.png");
        a.EnsureAllUsed();

        float[]? auto = ViewModes.Orbits.AutoFrame(Coeffs64(map), (float)w / h, out string note);
        Console.WriteLine("orbit from (0.05, 0.05): " + note);
        float[] v;
        if (view != null)
            v = view;
        else if (auto != null)
        {
            v = auto;
            Console.WriteLine($"auto-framed view: --view {F(v[0])},{F(v[1])},{F(v[2])}");
        }
        else
        {
            v = new[] { 0f, 0f, 2.5f };
            Console.WriteLine("nothing to frame; using --view 0,0,2.5");
        }

        var sw = Stopwatch.StartNew();
        var path = new PathFile { Panel = PathFile.PanelOrbits, Aspect = (float)w / h, Render = new RenderSettings { ColorMap = colorMap }, Orbits = os };
        path.Frames.Add(new PathFrame { Coeffs = map.ToArray(), View = v });
        var job = new FrameJob { Width = w, Height = h, Seeds = seeds };
        using IModeRenderer r = ViewModes.Orbits.CreateRenderer(path, job);
        var px = new byte[w * h * 4];
        r.Render(new FrameState(path.Frames[0].Coeffs, v, float.IsNaN(exposure) ? null : exposure), null, px);
        ScreenshotWriter.Save(px, w, h, outPath);
        Console.WriteLine($"wrote {outPath} ({w}x{h}, {r.Describe()}, {r.Stats}, {sw.ElapsedMilliseconds} ms)");
        return 0;
    }

    /// <summary>
    /// Parameter-plane views (slice, lyapunov): the plane --axes (default a1,a7) through the map, turned
    /// --turn degrees towards --toward, auto-framed on the map at --span unless --view (plane coordinates) is given.
    /// </summary>
    private static int RunPlane(CliArgs a, QuadraticMap map, PlaneMode mode)
    {
        int w = a.Int("width", 1920), h = a.Int("height", 1080), ss = a.Int("ss", 1);
        int[] axes = PlaneMode.Axes(Names(a.Str("axes")), "--axes");
        string? toward = a.Str("toward");
        double turn = a.Double("turn", 0);
        double span = a.Double("span", mode.DefaultSpan);
        float[]? start = a.Floats("start", 2);
        float[]? view = a.Floats("view", 3);
        var settings = new RenderSettings
        {
            MaxIterations = a.Int("maxiter", mode.DefaultMaxIter),
            ColorMap = a.ColorMap("colormap", mode.DefaultPalette(new Recipes.TakeRecipe())),
            ColorScale = a.Float("color-scale", (float)mode.DefaultColorScale),
        };
        int inside = a.Str("inside-palette") is { } ip ? PlaneMode.InsideId(ip) : mode.DefaultInside;
        bool marker = a.Flag("marker");
        int seed = a.Int("seed", 1);
        string outPath = a.Str("out", "render.png");
        a.EnsureAllUsed();
        if (span <= 0)
            throw new CliException("--span must be positive.");

        CoefficientPlane g;
        string label = $"a{axes[0] + 1}/a{axes[1] + 1}";
        if (toward is null)
            g = CoefficientPlane.Axes(axes[0], axes[1]);
        else if (toward.Equals("random", StringComparison.OrdinalIgnoreCase))
        {
            g = CoefficientPlane.TowardRandom(axes[0], axes[1], seed);
            label += " -> random";
        }
        else
        {
            int[] to = PlaneMode.Axes(Names(toward), "--toward");
            if (to.Intersect(axes).Any())
                throw new CliException("--toward: turn towards two coefficients other than --axes (or random).");
            g = CoefficientPlane.Axes(axes[0], axes[1], to[0], to[1]);
            label += $" -> a{to[0] + 1}/a{to[1] + 1}";
        }
        if (turn != 0 && toward is null)
            throw new CliException("--turn needs --toward.");

        var (e1, e2) = g.Basis(turn);
        var (u, v) = CoefficientPlane.Project(Coeffs64(map), e1, e2);
        float[] vw = view ?? new[] { (float)u, (float)v, (float)span };
        if (view is null)
            Console.WriteLine($"plane {label} through the map at ({F((float)u)}, {F((float)v)}): --view {F(vw[0])},{F(vw[1])},{F(vw[2])}");

        var sw = Stopwatch.StartNew();
        var path = new PathFile
        {
            Panel = mode.Name,
            Aspect = (float)w / h,
            Render = settings,
            Plane = new PlaneSettings
            {
                Label = label, U = g.U, V = g.V, TowardU = g.TowardU, TowardV = g.TowardV,
                Start = start is null ? null : new double[] { start[0], start[1] }, InsideMap = inside, Marker = marker,
            },
        };
        using IModeRenderer r = mode.CreateRenderer(path, new FrameJob { Width = w, Height = h, Ss = ss });
        var px = new byte[w * h * 4];
        r.Render(new FrameState(map.ToArray(), vw, null, (float)turn), null, px);
        ScreenshotWriter.Save(px, w, h, outPath);
        Console.WriteLine($"wrote {outPath} ({w}x{h}, {r.Describe()}, {sw.ElapsedMilliseconds} ms)");
        return 0;
    }

    /// <summary>"a1,a7" or "1,7" -> ["a1", "a7"].</summary>
    private static List<string>? Names(string? list)
        => list?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
               .Select(n => char.IsDigit(n[0]) ? "a" + n : n).ToList();

    public static Panel ParsePanel(string s) => s.ToLowerInvariant() switch
    {
        "escape" or "julia" => Panel.Escape,
        "coeffs" or "mandelbrot" => Panel.Coeffs,
        "grid" => Panel.Grid,
        _ => throw new CliException($"--panel must be escape, coeffs, grid, orbits, slice or lyapunov (got '{s}')."),
    };

    private static double[] Coeffs64(QuadraticMap map) => map.ToArray().Select(c => (double)c).ToArray();

    private static string F(float v) => v.ToString("G6", CultureInfo.InvariantCulture);
}
