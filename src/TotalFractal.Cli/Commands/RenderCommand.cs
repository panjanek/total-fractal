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
        r.Render(path.Frames[0].Coeffs, v, float.IsNaN(exposure) ? null : exposure, null, px);
        ScreenshotWriter.Save(px, w, h, outPath);
        Console.WriteLine($"wrote {outPath} ({w}x{h}, {r.Describe()}, {r.Stats}, {sw.ElapsedMilliseconds} ms)");
        return 0;
    }

    public static Panel ParsePanel(string s) => s.ToLowerInvariant() switch
    {
        "escape" or "julia" => Panel.Escape,
        "coeffs" or "mandelbrot" => Panel.Coeffs,
        "grid" => Panel.Grid,
        _ => throw new CliException($"--panel must be escape, coeffs, grid or orbits (got '{s}')."),
    };

    private static double[] Coeffs64(QuadraticMap map) => map.ToArray().Select(c => (double)c).ToArray();

    private static string F(float v) => v.ToString("G6", CultureInfo.InvariantCulture);
}
