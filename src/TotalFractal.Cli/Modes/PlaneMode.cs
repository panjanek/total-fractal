using System.Globalization;
using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
using TotalFractal.Cli.Search;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Modes;

/// <summary>
/// Parameter-plane views: every pixel is a map, the frame's map moved within a plane of the
/// coefficient space (<see cref="CoefficientPlane"/>), iterated from its critical point. Gather style.
/// The camera works in plane coordinates (coefficient units); the auto camera centres on the frame's own
/// map, so as the take moves the plane slides and morphs around it. Any motion of the escape or
/// attractor families can drive it; keyframes run at constant parameter speed.
/// </summary>
public abstract class PlaneMode : ViewMode
{
    protected PlaneMode() => Motions = new PlaneMotions(this);

    public abstract PlaneKind Kind { get; }
    public override RenderStyle Style => RenderStyle.Gather;
    public override MotionFamily Motions { get; }
    public override string[] LookFields { get; } = { "Palette", "ColorScale", "InsidePalette", "Marker", "CopyPalettes", "Edge" };

    /// <summary>Palettes of the two critical points' copies when the recipe names none (ember, viridis).</summary>
    public static readonly int[] DefaultCopyMaps = { 7, 2 };
    public override string[] RenderFields { get; } = { "MaxIter" };

    /// <summary>Palette of bounded orbits when the recipe names none.</summary>
    public abstract int DefaultInside { get; }

    /// <summary>Half-height of the auto camera (coefficient units) when plane.span is not given.</summary>
    public abstract double DefaultSpan { get; }

    /// <summary>Iterations of the bake's small renders (flash detection, strips).</summary>
    private const int PreviewMaxIter = 400;

    public override void Validate(TakeRecipe r)
    {
        PlaneSpec p = r.Plane ?? new PlaneSpec();
        int[] axes = Axes(p.Axes, "plane.axes");
        if (p.Toward is { } t && !(t.Count == 1 && t[0] == "random"))
        {
            int[] to = Axes(t, "plane.toward");
            if (to.Intersect(axes).Any())
                throw new CliException("plane.toward: turn towards two coefficients other than the axes (or \"random\").");
        }
        if (p.Turn != null && p.Toward is null)
            throw new CliException("plane.turn needs plane.toward (the directions the plane turns towards).");
        p.Turn?.Validate("plane.turn", -3600, 3600);
        if (p.Span is <= 0)
            throw new CliException("plane.span must be positive.");
        if (p.Start is { Length: not 2 })
            throw new CliException("plane.start is a point [x, y].");
        if (r.Look.InsidePalette is { } ip)
            InsideId(ip);
        if (r.Look.Edge is { } edge)
        {
            if (Kind != PlaneKind.Lyapunov)
                throw new CliException("look.edge is for lyapunov mode (how its stable and chaotic sides meet) and escape mode (sharp or soft edges of the set).");
            EdgeOf(edge, "look.edge");
        }
        bool both = BothCritical(p.Critical, "plane.critical");
        if (both && Kind != PlaneKind.Slice)
            throw new CliException("plane.critical 'both' is for slices (a Lyapunov map follows one orbit).");
        if (both && p.Start != null)
            throw new CliException("plane.critical 'both' and plane.start exclude each other (a fixed start has no critical points).");
        if (r.Look.CopyPalettes is { } cp)
        {
            if (!both)
                throw new CliException("look.copyPalettes colours the copies of a slice with plane.critical 'both'.");
            CopyIds(cp, "look.copyPalettes");
        }
    }

    /// <summary>"one" (or null) -> false, "both" -> true.</summary>
    public static bool BothCritical(string? critical, string what)
        => critical?.Trim().ToLowerInvariant() switch
        {
            null or "one" => false,
            "both" => true,
            _ => throw new CliException($"{what} must be one or both (got '{critical}')."),
        };

    /// <summary>Two palette names -> ids.</summary>
    public static int[] CopyIds(IReadOnlyList<string> names, string what)
    {
        if (names.Count != 2)
            throw new CliException($"{what}: name two palettes, the first and the second critical point's.");
        return names.Select(n => Palettes.TryParse(n, out int id) ? id
            : throw new CliException($"{what}: unknown palette '{n}' ({string.Join(", ", Palettes.All.Select(x => x.Name))}).")).ToArray();
    }

    /// <summary>The recipe's plane with defaults, for the bake, through the space of maps with <paramref name="count"/> coefficients.</summary>
    public ResolvedPlane ResolvePlane(TakeRecipe r, int count)
    {
        PlaneSpec p = r.Plane ?? new PlaneSpec();
        int[] ax = Axes(p.Axes, "plane.axes", count);
        string label = $"a{ax[0] + 1}/a{ax[1] + 1}";
        CoefficientPlane g;
        if (p.Toward is null)
            g = CoefficientPlane.Axes(count, ax[0], ax[1]);
        else if (p.Toward is ["random"])
        {
            g = CoefficientPlane.TowardRandom(count, ax[0], ax[1], r.Seed);
            label += " -> random";
        }
        else
        {
            int[] to = Axes(p.Toward, "plane.toward", count);
            g = CoefficientPlane.Axes(count, ax[0], ax[1], to[0], to[1]);
            label += $" -> a{to[0] + 1}/a{to[1] + 1}";
        }
        bool both = BothCritical(p.Critical, "plane.critical");
        if (both && count <= MapFamily.Quadratic.Count)
            throw new CliException("plane.critical 'both' needs cubic maps (a quadratic map has one critical point); set \"family\": \"cubic\" to lift the keys.");
        return new ResolvedPlane(label, g.U, g.V, g.TowardU, g.TowardV, p.Turn ?? 0.0, p.Span ?? DefaultSpan, p.Start, both ? "both" : null);
    }

    /// <summary>
    /// Two different coefficient names -> indices (default a1, a7), of maps with at most <paramref name="count"/>
    /// coefficients (null = any family's).
    /// </summary>
    public static int[] Axes(List<string>? names, string what, int? count = null)
    {
        if (names is null)
            return new[] { 0, 6 };
        if (names.Count != 2)
            throw new CliException($"{what}: name two coefficients, e.g. [\"a1\", \"a7\"].");
        int[] ax;
        try
        {
            ax = TakeResolver.Dims(names);
        }
        catch (CliException e)
        {
            throw new CliException(e.Message.Replace("motion.dims", what));
        }
        if (count is { } n && ax.Max() >= n)
            throw new CliException($"{what}: a{ax.Max() + 1}, but the maps have only {n} coefficients (a1..a{n}).");
        return ax;
    }

    /// <summary>A palette name or "none" (-1, black); <paramref name="unknown"/> starts the error.</summary>
    public static int InsideId(string name, string unknown = "unknown inside palette")
        => name.Equals("none", StringComparison.OrdinalIgnoreCase) ? -1
            : Palettes.TryParse(name, out int id) ? id
            : throw new CliException($"{unknown} '{name}' (none, {string.Join(", ", Palettes.All.Select(p => p.Name))}).");

    public static string InsideName(int id) => id < 0 ? "none" : Palettes.NameOf(id);

    /// <summary>"glow" (or null), "split", "dark" -> the Lyapunov edge mode.</summary>
    public static LyapunovEdge EdgeOf(string? name, string what = "edge")
        => name?.Trim().ToLowerInvariant() switch
        {
            null or "glow" => LyapunovEdge.Glow,
            "split" => LyapunovEdge.Split,
            "dark" => LyapunovEdge.Dark,
            _ => throw new CliException($"{what} must be glow, split or dark (got '{name}')."),
        };

    /// <summary>The edge mode as stored in a path file: null for the default (glow).</summary>
    public static string? EdgeName(LyapunovEdge e) => e == LyapunovEdge.Glow ? null : e.ToString().ToLowerInvariant();

    public override void ApplyLook(PathFile path, TakeRecipe r, float pointsPerPixel)
    {
        path.Render = new RenderSettings
        {
            MaxIterations = (int)Math.Round(r.Render.MaxIter?.At(0) ?? DefaultMaxIter),
            ColorMap = TakeResolver.Palette(r),
            ColorScale = (float)(r.Look.ColorScale?.At(0) ?? DefaultColorScale),
        };
        path.Plane ??= new PlaneSettings();
        path.Plane.InsideMap = r.Look.InsidePalette is { } ip ? InsideId(ip) : DefaultInside;
        path.Plane.Marker = r.Look.Marker ?? false;
        path.Plane.CopyMaps = r.Look.CopyPalettes is { } cp ? CopyIds(cp, "look.copyPalettes") : null;
        path.Plane.Edge = EdgeName(EdgeOf(r.Look.Edge, "look.edge"));
    }

    public override void Prepare(PathFile path) => path.Plane ??= new PlaneSettings { InsideMap = DefaultInside };

    public override string? ReadFrameOptions(CliArgs a, PathFile path, FrameJob job)
    {
        PlaneSettings p = path.Plane!;
        if (a.Str("inside-palette") is { } ip)
            p.InsideMap = InsideId(ip);
        if (a.Str("copy-palettes") is { } cp)
            p.CopyMaps = CopyIds(cp.Split(','), "--copy-palettes");
        if (a.Str("edge") is { } edge)
        {
            if (Kind != PlaneKind.Lyapunov)
                throw new CliException("--edge is for lyapunov paths.");
            p.Edge = EdgeName(EdgeOf(edge, "--edge"));
        }
        if (a.Str("marker") is { } m)
            p.Marker = m.ToLowerInvariant() switch
            {
                "on" or "true" or "yes" => true,
                "off" or "false" or "no" => false,
                _ => throw new CliException($"--marker must be on or off (got '{m}')."),
            };
        return null;
    }

    public override IReadOnlyList<string> WriteDiagnostics(BakeResult b, string stem)
    {
        PathStrips.Plane(b.Path, stem + "_strip.png", PreviewMaxIter);
        return new[] { stem + "_strip.png" };
    }

    /// <summary>The a1/a7 plane through the map, centred on it (the render command gives other planes).</summary>
    public override float[]? AutoFrame(double[] coeffs, float aspect, out string note)
    {
        note = $"plane a1/a7 through the map, half-height {DefaultSpan:G3}";
        return new[] { (float)coeffs[0], (float)coeffs[6], (float)DefaultSpan };
    }

    public override IModeRenderer CreateRenderer(PathFile path, FrameJob job)
        => new Renderer(this, path, job.Width, job.Height, job.Ss);

    /// <summary>Small renders of every frame (and its mix), compared step by step.</summary>
    public override List<Dissolves.Jump> DetectFlashes(PathFile path, FrameJob job, out int candidates)
    {
        int w = Dissolves.RenderedDetectWidth, h = Dissolves.RenderedDetectHeight(path.Aspect);
        using var r = new Renderer(this, path, w, h, 1, Math.Min(path.Render.MaxIterations, PreviewMaxIter), marker: false);
        var buf = new byte[w * h * 4];
        return Dissolves.DetectRendered(path, w, h, s =>
        {
            r.Render(s, null, buf);
            return buf;
        }, out candidates);
    }

    public override string DescribeQuality(RenderProfile p, PathFile path) => $"ss {p.Ss}, maxiter {path.Render.MaxIterations}";

    public override string DescribeLook(TakeRecipe r)
        => $", colour scale {EscapeMode.V(r.Look.ColorScale, DefaultColorScale)}, inside {r.Look.InsidePalette ?? InsideName(DefaultInside)}" +
           (BothCritical(r.Plane?.Critical, "plane.critical")
               ? $", copies {string.Join("/", r.Look.CopyPalettes ?? DefaultCopyMaps.Select(Palettes.NameOf).ToList())}" : "") +
           (Kind == PlaneKind.Lyapunov ? $", edge {r.Look.Edge ?? "glow"}" : "") +
           (r.Look.Marker == true ? ", marker" : "");

    public override string DescribeRender(BakeSpec spec, TakeRecipe r)
    {
        ResolvedPlane p = spec.Plane!;
        string turn = p.TowardU is null ? "" : $", turn {p.Turn} deg";
        string start = p.Start is { } s ? $"start ({F(s[0])}, {F(s[1])})"
            : p.Critical == "both" ? "orbits from both of each map's critical points" : "start at each map's critical point";
        return $"plane {p.Label}{turn}, span {F(p.Span)}, {start}; maxiter {EscapeMode.V(r.Render.MaxIter, DefaultMaxIter)}";
    }

    internal static string F(double v) => v.ToString("G4", CultureInfo.InvariantCulture);

    /// <summary>
    /// Plane-space camera for a baked path: the plane basis of every frame (turning over the take), auto
    /// views centred on the frame's own map at the plane's span, and the recipe camera (keys, zoom) on top.
    /// </summary>
    internal static void Frame(PathFile path, BakeSpec spec)
    {
        ResolvedPlane rp = spec.Plane!;
        CoefficientPlane g = rp.Geometry();
        CameraTrack track = spec.CameraPlan().Build(path.Keyframes.Select(k => k.Frame ?? 0).ToList());
        bool turning = rp.TowardU != null;
        for (int f = 0; f < path.Frames.Count; f++)
        {
            PathFrame fr = path.Frames[f];
            double turn = rp.Turn.At(f / spec.Fps);
            var (e1, e2) = g.Basis(turn);
            fr.Turn = turning ? (float)turn : null;
            fr.View = View(fr.Coeffs);
            if (fr.Mix != null)
                fr.Mix.View = View(fr.Mix.Coeffs);

            float[] View(float[] coeffs)
            {
                var (u, v) = CoefficientPlane.Project(coeffs.Select(c => (double)c).ToArray(), e1, e2);
                CamView cv = track.Evaluate(f, new CamView(u, v, rp.Span));
                return new[] { (float)cv.Cx, (float)cv.Cy, (float)cv.Hh };
            }
        }
        path.Plane = new PlaneSettings { Label = rp.Label, U = rp.U, V = rp.V, TowardU = rp.TowardU, TowardV = rp.TowardV, Start = rp.Start, Critical = rp.Critical };
    }

    /// <summary>Plane frames through <see cref="PlaneRenderer"/>; a palette cross-fade renders the state twice.</summary>
    internal sealed class Renderer : IModeRenderer
    {
        private readonly PlaneRenderer _r;
        private readonly string _name;
        private readonly RenderSettings _s;
        private readonly PlaneSettings _p;
        private readonly CoefficientPlane _g;
        private readonly double _aspect;
        private readonly int? _maxIterOverride;
        private byte[]? _scratch;

        public Renderer(PlaneMode mode, PathFile path, int width, int height, int ss, int? maxIter = null, bool? marker = null)
        {
            _name = mode.Name;
            _s = path.Render;
            _p = path.Plane!;
            _g = _p.Geometry();
            _aspect = (double)width / height;
            _maxIterOverride = maxIter;
            _r = new PlaneRenderer(width, height)
            {
                Kind = mode.Kind,
                Supersample = ss,
                InsideMap = _p.InsideMap,
                Start = _p.Start is { } st ? (st[0], st[1]) : null,
                MarkerSize = (marker ?? _p.Marker) ? Math.Max(6f, 0.022f * height) : 0f,
                BothCritical = _p.Critical == "both",
                Edge = EdgeOf(_p.Edge, "plane.edge"),
            };
            int[] copies = _p.CopyMaps ?? DefaultCopyMaps;
            _r.CopyMaps = (copies[0], copies[1]);
        }

        public string Describe()
            => $"{_name} {_p.Label}, ss {_r.Supersample}, maxiter {_maxIterOverride ?? _s.MaxIterations}, colormap {Palettes.NameOf(_s.ColorMap)}, inside {InsideName(_p.InsideMap)}" +
               (_r.Kind == PlaneKind.Lyapunov ? $", edge {_r.Edge.ToString().ToLowerInvariant()}" : "") +
               (_r.BothCritical ? $", both critical points, copies {Palettes.NameOf(_r.CopyMaps.First)}/{Palettes.NameOf(_r.CopyMaps.Second)}" : "");

        public void Render(FrameState state, FrameLook? look, byte[] bgra)
        {
            var (e1, e2) = _g.Basis(state.Turn);
            double[] c = state.Coeffs.Select(v => (double)v).ToArray();
            double[] b = CoefficientPlane.Base(c, e1, e2);
            var me = CoefficientPlane.Project(c, e1, e2);
            double cx = state.View[0], cy = state.View[1], hh = state.View[2], hw = hh * _aspect;
            _r.MaxIterations = _maxIterOverride ?? look?.MaxIter ?? _s.MaxIterations;
            _r.ColorScale = look?.ColorScale ?? _s.ColorScale;
            _r.ColorMap = look?.ColorMap ?? _s.ColorMap;
            _r.Render(b, e1, e2, cx - hw, cy - hh, cx + hw, cy + hh, me, bgra);
            if (look is { Mix: > 0f } l)
            {
                _scratch ??= new byte[bgra.Length];
                _r.ColorMap = l.ColorMap2;
                _r.Render(b, e1, e2, cx - hw, cy - hh, cx + hw, cy + hh, me, _scratch);
                Dissolves.Blend(bgra, _scratch, bgra.Length, l.Mix);
            }
        }

        public void Dispose() => _r.Dispose();
    }
}

/// <summary>
/// The slice view: escape time of each map's critical orbit outside, its stability inside: the
/// coefficients panel through any plane, moving with the take. On z2 with axes a1/a7 it is the Mandelbrot set.
/// </summary>
public sealed class SliceMode : PlaneMode
{
    public override string Name => PathFile.PanelSlice;
    public override PlaneKind Kind => PlaneKind.Slice;
    public override int DefaultPalette(TakeRecipe r) => 3;  // magma
    public override int DefaultInside => 6;                 // ice
    public override double DefaultSpan => 1.2;

    // High enough that maps whose critical orbit lingers near the edge before escaping are not cut off and
    // drawn as interior (speckle along the edge at 600); bounded orbits that settle on a cycle stop early.
    public override int DefaultMaxIter => 4000;
}

/// <summary>
/// The Lyapunov map: each map's largest Lyapunov exponent along its critical orbit. Chaotic maps take
/// the palette, stable ones the inside palette (brightest at the edge of chaos), escaping ones a dim grey;
/// look.edge sets how the two sides meet.
/// </summary>
public sealed class LyapunovMode : PlaneMode
{
    public override string Name => PathFile.PanelLyapunov;
    public override PlaneKind Kind => PlaneKind.Lyapunov;
    public override int DefaultPalette(TakeRecipe r) => 6;  // ice
    public override int DefaultInside => 5;                 // inferno
    public override double DefaultSpan => 0.3;
    public override double DefaultColorScale => 0.5;

    // Near the edge of chaos orbits wander for thousands of steps before they settle on a cycle, and
    // near a crisis before they escape; at 900 many were cut off and drawn chaotic (speckle). Measured
    // against a float64 reference: 9-14% of pixels wrong at 900, under 2% at 3600-4000. Cycles stop
    // early, so a frame costs well under twice as much.
    public override int DefaultMaxIter => 4000;
}

/// <summary>
/// Motions of the plane modes: escape keyframes (at constant parameter speed: the escape score says nothing
/// about a plane), attractor walks, loops and tours (they keep the frame's map chaotic), and exact curves
/// and static views. Keys rate by what the plane shows around them at the take's span.
/// </summary>
public sealed class PlaneMotions : MotionFamily
{
    private readonly PlaneMode _mode;
    private static readonly AttractorMotions Attractor = new();

    public PlaneMotions(PlaneMode mode) => _mode = mode;

    public override IReadOnlyDictionary<string, string[]> Types { get; } = new Dictionary<string, string[]>
    {
        ["keyframes"] = new[] { "Candidates", "Base", "Keys", "Closed", "Spline", "Ease", "EaseTime", "Dims" },
        ["walk"] = new[] { "Candidates", "Base", "Start", "Speed", "Jitter", "MinFill", "MinLyapunov", "Dims" },
        ["loop"] = new[] { "Candidates", "Base", "Start", "Planes", "Scale", "MinFill", "MinLyapunov", "Dims" },
        ["tour"] = new[] { "Candidates", "Base", "Keys", "Speed", "Jitter", "MinFill", "MinLyapunov", "Xfade", "Dims" },
        ["curve"] = new[] { "Candidates", "Base", "Dims", "Shape" },
        ["static"] = new[] { "Candidates", "Base", "Start" },
        ["morph"] = new[] { "Blend", "Radius", "Angle" },
    };

    private static bool Attractors(string motion) => motion is "walk" or "loop" or "tour";

    public override KeySpec? DefaultCurveBase => new() { Ref = "z2" };

    public override void Validate(TakeRecipe r)
    {
        if (r.Motion.Shape?.Samples != null)
            throw new CliException($"motion.shape.samples is for escape mode (curves in {r.Mode} mode are computed every frame).");
    }

    public override BakeInputs Inputs(TakeRecipe r) => new(500, 60, 100, 12345, Pace: 0, RepairPasses: 0);

    public override BakeResult Bake(BakeSpec spec, Action<string> log)
    {
        BakeResult b = spec.Motion switch
        {
            // The spline's escape-score summary says nothing about a plane: leave it out.
            "keyframes" => Baker.BakeEscape(spec, m => { if (!m.StartsWith("spline through")) log(m); }, camera: false),
            "walk" or "loop" or "tour" => Baker.BakeOrbits(spec, log, camera: false),
            _ => Baker.BakeExact(spec, log),
        };
        PlaneMode.Frame(b.Path, spec);
        return b;
    }

    public override IReadOnlyList<KeyRating> Rate(IReadOnlyList<double[]> coeffs, BakeSpec spec)
    {
        ResolvedPlane p = spec.Plane!;
        var (e1, e2) = p.Geometry().Basis(p.Turn.At(0));
        double hh = p.Span, hw = hh * spec.Aspect;
        (double, double)? start = p.Start is { } s ? (s[0], s[1]) : null;
        IReadOnlyList<KeyRating>? attractor = Attractors(spec.Motion) ? Attractor.Rate(coeffs, spec) : null;
        return coeffs.Select((c, i) =>
        {
            var (u, v) = CoefficientPlane.Project(c, e1, e2);
            PlaneShares sh = PlaneSampler.Shares(CoefficientPlane.Base(c, e1, e2), e1, e2, u - hw, v - hh, u + hw, v + hh, start: start);
            bool plain = Math.Max(sh.Escape, Math.Max(sh.Stable, sh.Chaotic)) > 0.99;
            static string P(double x) => $"{100 * x:F0}%";
            string verdict = _mode.Kind == PlaneKind.Slice
                ? $"plane {P(sh.Bounded)} inside"
                : $"plane {P(sh.Chaotic)} chaotic, {P(sh.Stable)} stable, {P(sh.Escape)} escape";
            if (plain)
                verdict += " - a plain picture at this span";
            return attractor is null
                ? new KeyRating(!plain, _mode.Kind == PlaneKind.Slice ? sh.Bounded : sh.Chaotic, verdict)
                : new KeyRating(attractor[i].Usable, attractor[i].Score, $"{attractor[i].Verdict}; {verdict}");
        }).ToList();
    }

    public override string ShapeSummary(IReadOnlyList<KeyRating> ratings, BakeSpec spec)
    {
        int good = ratings.Count(r => r.Usable);
        return $"the plane shows structure at {good} of {ratings.Count} points along it" +
               (good < ratings.Count ? " (the rest are all escape or all inside at this span)" : "");
    }

    public override string? UnusableKeysHint(int count, BakeSpec spec)
        => Attractors(spec.Motion) ? Attractor.UnusableKeysHint(count, spec)
            : $"  ! {count} key(s) give a plain picture (all escape or all inside): widen plane.span or choose another plane.";
}
