using System.Diagnostics;
using System.Globalization;
using OpenTK.Mathematics;
using TotalFractal.Cli.Modes;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Infrastructure;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

/// <summary>tfractal render: one still image of any panel (the CLI successor of --screenshot).</summary>
public static class RenderCommand
{
    public static int Run(CliArgs a)
    {
        PolyMap map = Coeffs.Parse(a.Str("coeffs", "z2"));
        string panelName = a.Str("panel", "escape");
        if (panelName.Equals(PathFile.PanelOrbits, StringComparison.OrdinalIgnoreCase))
            return RunOrbits(a, map);
        if (ViewModes.Find(panelName) is PlaneMode plane)
            return RunPlane(a, map, plane);
        if (panelName.Equals(PathFile.PanelGhost, StringComparison.OrdinalIgnoreCase))
            return RunGhost(a, map);
        if (panelName.Equals(PathFile.PanelBasins, StringComparison.OrdinalIgnoreCase))
            return RunBasins(a, map);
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
            if (p < 1 || p > map.Count || q < 1 || q > map.Count || p == q)
                throw new CliException($"--pair expects two different coefficient numbers 1..{map.Count}, e.g. 1,7.");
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
    private static int RunOrbits(CliArgs a, PolyMap map)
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
    private static int RunPlane(CliArgs a, PolyMap map, PlaneMode mode)
    {
        int w = a.Int("width", 1920), h = a.Int("height", 1080), ss = a.Int("ss", 1);
        int[] axes = PlaneMode.Axes(Names(a.Str("axes")), "--axes", map.Count);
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
        bool both = PlaneMode.BothCritical(a.Str("critical"), "--critical");
        int[]? copies = a.Str("copy-palettes") is { } cp ? PlaneMode.CopyIds(cp.Split(','), "--copy-palettes") : null;
        if (both && mode.Kind != PlaneKind.Slice)
            throw new CliException("--critical both is for slices.");
        if (both && start != null)
            throw new CliException("--critical both and --start exclude each other.");
        if (both && map.Count <= MapFamily.Quadratic.Count)
            throw new CliException("--critical both needs a cubic map (a quadratic map has one critical point).");
        if (copies != null && !both)
            throw new CliException("--copy-palettes colours the copies of --critical both.");
        string? edge = a.Str("edge");
        if (edge != null && mode.Kind != PlaneKind.Lyapunov)
            throw new CliException("--edge is for --panel lyapunov.");
        LyapunovEdge edgeMode = PlaneMode.EdgeOf(edge, "--edge");
        bool marker = a.Flag("marker");
        int seed = a.Int("seed", 1);
        string outPath = a.Str("out", "render.png");
        a.EnsureAllUsed();
        if (span <= 0)
            throw new CliException("--span must be positive.");

        CoefficientPlane g;
        string label = $"a{axes[0] + 1}/a{axes[1] + 1}";
        if (toward is null)
            g = CoefficientPlane.Axes(map.Count, axes[0], axes[1]);
        else if (toward.Equals("random", StringComparison.OrdinalIgnoreCase))
        {
            g = CoefficientPlane.TowardRandom(map.Count, axes[0], axes[1], seed);
            label += " -> random";
        }
        else
        {
            int[] to = PlaneMode.Axes(Names(toward), "--toward", map.Count);
            if (to.Intersect(axes).Any())
                throw new CliException("--toward: turn towards two coefficients other than --axes (or random).");
            g = CoefficientPlane.Axes(map.Count, axes[0], axes[1], to[0], to[1]);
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
                Critical = both ? "both" : null, CopyMaps = copies, Edge = PlaneMode.EdgeName(edgeMode),
            },
        };
        using IModeRenderer r = mode.CreateRenderer(path, new FrameJob { Width = w, Height = h, Ss = ss });
        var px = new byte[w * h * 4];
        r.Render(new FrameState(map.ToArray(), vw, null, (float)turn), null, px);
        ScreenshotWriter.Save(px, w, h, outPath);
        Console.WriteLine($"wrote {outPath} ({w}x{h}, {r.Describe()}, {sw.ElapsedMilliseconds} ms)");
        return 0;
    }

    /// <summary>
    /// Ghost view: --coeffs is the living attractor; it is pushed along --along (auto: the nearest crisis
    /// along +-a1 or +-a7) to a median escape of --escape steps, or by --push, then framed from the ghost's
    /// density unless --view is given.
    /// </summary>
    private static int RunGhost(CliArgs a, PolyMap map)
    {
        int w = a.Int("width", 1920), h = a.Int("height", 1080);
        double aspect = (double)w / h;
        string along = a.Str("along", "auto");
        double target = a.Double("escape", GhostMode.DefaultEscape);
        double? push = a.Has("push") ? a.Double("push", 0) : null;
        var gs = new GhostSettings
        {
            PointsPerPixel = a.Float("ppp", 64f),
            MinEscape = a.Int("min-escape", GhostMode.DefaultMinEscape),
            RngSeed = (uint)a.Int("rng", 12345),
            Gamma = a.Float("gamma", 1f),
            Knee = a.Float("knee", OrbitDensityRenderer.DefaultKnee),
        };
        string colorBy = a.Str("color-by", "density").ToLowerInvariant();
        if (!GhostMode.ColorByNames.Contains(colorBy))
            throw new CliException("--color-by in ghost mode is density or direction.");
        gs.ColorBy = colorBy == "density" ? null : colorBy;
        int maxIter = a.Int("maxiter", ViewModes.Ghost.DefaultMaxIter);
        int colorMap = a.ColorMap("colormap", GhostMode.DefaultPaletteFor(gs.ColorBy));
        int? seeds = OrbitOutput.SeedsOverride(a);
        float exposure = a.Float("exposure", float.NaN);
        float[]? view = a.Floats("view", 3);
        string outPath = a.Str("out", "render.png");
        a.EnsureAllUsed();
        if (push != null && along == "auto")
            throw new CliException("--push needs --along (the direction to push in), e.g. --along=-a1.");
        if (gs.MinEscape < 1 || gs.MinEscape >= maxIter || target < 2 || target > GhostMode.MaxEscape)
            throw new CliException($"--min-escape must be 1..maxiter, and --escape 2..{GhostMode.MaxEscape}.");

        double[] c = Coeffs64(map);
        AttractorStats st = AttractorAnalysis.Analyze(c, aspect, 1000, 20000, true, 4000);
        Console.WriteLine("living map: " + OrbitOutput.Describe(st));
        if (!st.Bounded || st.Frame.HalfHeight <= 0)
            throw new CliException("the map's orbit escapes: give the living attractor's coefficients (the push is found from there).");
        OrbitView frame = st.Frame;
        var sw = Stopwatch.StartNew();
        int axis, sign;
        double p;
        string how;
        if (push is { } fixedPush)
        {
            (axis, sign) = GhostPush.ParseAxis(along);
            p = fixedPush;
            how = "given";
        }
        else
        {
            using var gp = new GhostPush(target);
            GhostFit fit;
            if (along == "auto")
            {
                var best = gp.BestAxis(c, frame, aspect) ?? throw new CliException("no crisis along +-a1 or +-a7 within reach; give --along.");
                (axis, sign, fit) = best;
            }
            else
            {
                (axis, sign) = GhostPush.ParseAxis(along);
                fit = gp.Find(c, GhostPush.Axis(c.Length, axis, sign), frame, aspect) ?? throw new CliException($"no crisis along {along} within a push of {GhostPush.MaxPush}.");
            }
            p = fit.Push;
            how = $"median escape {fit.Median:F0} steps, {fit.Escaped:P0} escape within {4 * target:F0}, found in {sw.ElapsedMilliseconds} ms";
        }
        double[] dir = GhostPush.Axis(c.Length, axis, sign);
        float[] coeffs = c.Select((v, i) => (float)(v + p * dir[i])).ToArray();
        Console.WriteLine($"push {GhostPush.AxisName(axis, sign)} by {p:G4} ({how}): --coeffs={string.Join(",", coeffs.Select(F))}");

        float[] seedView = OrbitOutput.ViewArray(frame);
        float[] vw;
        if (view != null)
            vw = view;
        else
        {
            using var small = new OrbitDensityRenderer(320, Math.Max(16, (int)Math.Round(320 / aspect)));
            OrbitView? gv = GhostBake.Frame(small, coeffs, seedView, gs.Sampling(small.Width, small.Height, maxIter: maxIter));
            vw = gv is { } v ? OrbitOutput.ViewArray(v) : seedView;
            Console.WriteLine(gv is null ? "no orbit lingers in view; using the attractor's frame" : $"ghost framed: --view {F(vw[0])},{F(vw[1])},{F(vw[2])}");
        }

        sw.Restart();
        var path = new PathFile { Panel = PathFile.PanelGhost, Aspect = (float)aspect, Render = new RenderSettings { MaxIterations = maxIter, ColorMap = colorMap }, Ghost = gs };
        using IModeRenderer r = ViewModes.Ghost.CreateRenderer(path, new FrameJob { Width = w, Height = h, Seeds = seeds });
        var px = new byte[w * h * 4];
        r.Render(new FrameState(coeffs, vw, float.IsNaN(exposure) ? null : exposure, 0f, seedView), null, px);
        long ms = sw.ElapsedMilliseconds;
        ScreenshotWriter.Save(px, w, h, outPath);
        Console.WriteLine($"wrote {outPath} ({w}x{h}, {r.Describe()}, {r.Stats}, {ms} ms)");
        return 0;
    }

    /// <summary>
    /// Basins view: a census of the map's attractors in the view (auto: the region of start points that stay
    /// bounded), then every start point coloured by the one its orbit settles on.
    /// </summary>
    private static int RunBasins(CliArgs a, PolyMap map)
    {
        int w = a.Int("width", 1920), h = a.Int("height", 1080), ss = a.Int("ss", 1);
        double aspect = (double)w / h;
        BasinsMode mode = ViewModes.Basins;
        var settings = new RenderSettings
        {
            MaxIterations = a.Int("maxiter", mode.DefaultMaxIter),
            ColorMap = a.ColorMap("colormap", mode.DefaultPalette(new Recipes.TakeRecipe())),
            ColorScale = a.Float("color-scale", (float)mode.DefaultColorScale),
        };
        var bs = new BasinsSettings
        {
            CyclePalettes = a.Str("cycle-palettes") is { } cp
                ? cp.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(n => BasinsMode.PaletteId(n, "--cycle-palettes")).ToArray()
                : BasinsMode.DefaultCyclePalettes,
            EscapePalette = a.Str("escape-palette") is { } ep ? PlaneMode.InsideId(ep, "unknown escape palette") : BasinsMode.DefaultEscapePalette,
            PhaseShade = a.Float("phase-shade", BasinsRenderer.DefaultPhaseShade),
            Settle = a.Int("settle", BasinsRenderer.DefaultSettle),
        };
        int censusSeeds = a.Int("census-seeds", 4096);
        float[]? view = a.Floats("view", 3);
        string outPath = a.Str("out", "render.png");
        a.EnsureAllUsed();
        if (bs.CyclePalettes.Length == 0 || bs.PhaseShade is < 0 or > 1 || bs.Settle < 0 || censusSeeds < 16)
            throw new CliException("--cycle-palettes needs a palette, --phase-shade 0..1, --settle >= 0, --census-seeds >= 16.");

        double[] c = Coeffs64(map);
        var sw = Stopwatch.StartNew();
        OrbitView vw;
        if (view != null)
            vw = OrbitOutput.View(view);
        else
        {
            vw = Basins.BoundedFrame(c, BasinsMode.StartBox(c, aspect), aspect)
                 ?? throw new CliException("every start point escapes (no bounded attractor); give --view to look anyway.");
            Console.WriteLine($"bounded region: --view {F((float)vw.Cx)},{F((float)vw.Cy)},{F((float)vw.HalfHeight)}");
        }
        BasinCensus census = Basins.Census(c, vw.Rect(aspect), censusSeeds);
        BasinsBake.Track(null, census, vw.HalfHeight);
        Console.WriteLine($"attractors ({sw.ElapsedMilliseconds} ms): {census.Describe()}");
        foreach (BasinCycle cy in census.Cycles.OrderBy(x => x.Slot))
            Console.WriteLine($"  slot {cy.Slot}: period {cy.Period}, at ({F((float)cy.X[0])}, {F((float)cy.Y[0])}), contraction {cy.Rate:F3} per step, basin {cy.Share:P0}");

        sw.Restart();
        var path = new PathFile { Panel = PathFile.PanelBasins, Aspect = (float)aspect, Render = settings, Basins = bs };
        using IModeRenderer r = mode.CreateRenderer(path, new FrameJob { Width = w, Height = h, Ss = ss });
        var px = new byte[w * h * 4];
        r.Render(new FrameState(map.ToArray(), OrbitOutput.ViewArray(vw), Attractors: FrameAttractors.From(census, 256)), null, px);
        long ms = sw.ElapsedMilliseconds;
        ScreenshotWriter.Save(px, w, h, outPath);
        Console.WriteLine($"wrote {outPath} ({w}x{h}, {r.Describe()}, {ms} ms)");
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
        _ => throw new CliException($"--panel must be escape, coeffs, grid, orbits, slice, lyapunov, ghost or basins (got '{s}')."),
    };

    private static double[] Coeffs64(PolyMap map) => map.ToArray().Select(c => (double)c).ToArray();

    private static string F(float v) => v.ToString("G6", CultureInfo.InvariantCulture);
}
