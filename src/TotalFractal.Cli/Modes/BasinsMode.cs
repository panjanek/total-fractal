using System.Globalization;
using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Modes;

/// <summary>
/// Basins of attraction: every pixel is a start point of the frame's map, coloured by the attractor its
/// orbit settles on (basins.comp). Each attracting cycle's basin takes its own palette, bright where orbits
/// settle fast and split into shades by the cycle point they land on; the strange set's basin takes the
/// palette; escaping points a dim ramp. Gather style. The bake frames the region of bounded orbits, takes
/// a census of the map's attractors in every frame's view and tracks them, so a cycle keeps its colour
/// from frame to frame (and a cycle born by period doubling inherits its parent's).
/// </summary>
public sealed class BasinsMode : ViewMode
{
    public override string Name => PathFile.PanelBasins;
    public override RenderStyle Style => RenderStyle.Gather;
    public override MotionFamily Motions { get; } = new BasinsMotions();
    public override string[] LookFields { get; } = { "Palette", "ColorScale", "CyclePalettes", "EscapePalette", "PhaseShade" };
    public override string[] RenderFields { get; } = { "MaxIter" };
    public override int DefaultPalette(TakeRecipe r) => 8; // neon
    public override double DefaultColorScale => BasinsRenderer.DefaultColorScale;
    public override int DefaultMaxIter => 1000;

    /// <summary>ember, ice, viridis, inferno.</summary>
    public static readonly int[] DefaultCyclePalettes = { 7, 6, 2, 5 };
    public const int DefaultEscapePalette = 3; // magma

    /// <summary>Iterations of the bake's small renders (flash detection, strips).</summary>
    private const int PreviewMaxIter = 400;

    public override void Validate(TakeRecipe r)
    {
        LookSpec l = r.Look;
        if (l.CyclePalettes is { } cp)
        {
            if (cp.Count is 0 or > BasinsRenderer.Slots)
                throw new CliException($"look.cyclePalettes: give 1 to {BasinsRenderer.Slots} palettes.");
            cp.ForEach(n => PaletteId(n, "look.cyclePalettes"));
        }
        if (l.EscapePalette is { } ep)
            PlaneMode.InsideId(ep, "look.escapePalette: unknown palette");
        if (l.PhaseShade is < 0 or > 1)
            throw new CliException("look.phaseShade must be 0..1.");
        l.ColorScale?.Validate("look.colorScale", 0, 10, minExclusive: true);
        r.Render.MaxIter?.Validate("render.maxIter", 10, 100_000);
    }

    public static int PaletteId(string name, string what)
        => Palettes.TryParse(name, out int id) ? id
            : throw new CliException($"{what}: unknown palette '{name}' ({string.Join(", ", Palettes.All.Select(p => p.Name))}).");

    public override void ApplyLook(PathFile path, TakeRecipe r, float pointsPerPixel)
    {
        path.Render = new RenderSettings
        {
            MaxIterations = (int)Math.Round(r.Render.MaxIter?.At(0) ?? DefaultMaxIter),
            ColorMap = TakeResolver.Palette(r),
            ColorScale = (float)(r.Look.ColorScale?.At(0) ?? DefaultColorScale),
        };
        path.Basins ??= new BasinsSettings();
        BasinsSettings b = path.Basins;
        b.CyclePalettes = r.Look.CyclePalettes?.Select(n => PaletteId(n, "look.cyclePalettes")).ToArray() ?? DefaultCyclePalettes;
        b.EscapePalette = r.Look.EscapePalette is { } ep ? PlaneMode.InsideId(ep, "look.escapePalette: unknown palette") : DefaultEscapePalette;
        b.PhaseShade = (float)(r.Look.PhaseShade ?? BasinsRenderer.DefaultPhaseShade);
    }

    public override void Prepare(PathFile path) => path.Basins ??= new BasinsSettings();

    public override string? ReadFrameOptions(CliArgs a, PathFile path, FrameJob job)
    {
        BasinsSettings b = path.Basins!;
        if (a.Str("cycle-palettes") is { } cp)
            b.CyclePalettes = cp.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(n => PaletteId(n, "--cycle-palettes")).ToArray();
        if (a.Str("escape-palette") is { } ep)
            b.EscapePalette = PlaneMode.InsideId(ep, "unknown escape palette");
        b.PhaseShade = a.Float("phase-shade", b.PhaseShade);
        b.Settle = a.Int("settle", b.Settle);
        if (b.CyclePalettes.Length == 0 || b.PhaseShade is < 0 or > 1 || b.Settle < 0)
            throw new CliException("Basins options need --cycle-palettes with at least one palette, --phase-shade 0..1 and --settle >= 0.");
        return null;
    }

    public override IReadOnlyList<string> WriteDiagnostics(BakeResult b, string stem)
    {
        int w = 240, h = Math.Max(16, (int)Math.Round(w / b.Path.Aspect));
        using var r = new Renderer(b.Path, w, h, 1, PreviewMaxIter);
        PathStrips.Rendered(b.Path, stem + "_strip.png", r, w, h, f => "f{0} " + (f.Attractors?.Short() ?? ""));
        return new[] { stem + "_strip.png" };
    }

    /// <summary>Where to start looking for the bounded region: the attractor's frame, doubled, or the origin (the search widens it as needed).</summary>
    public static OrbitView StartBox(double[] coeffs, double aspect)
    {
        AttractorStats st = AttractorAnalysis.Quick(coeffs, aspect);
        return st.Bounded && st.Frame.HalfHeight > 1e-6 ? st.Frame with { HalfHeight = st.Frame.HalfHeight * 2 } : new OrbitView(0, 0, 2);
    }

    /// <summary>The region of start points that stay bounded, framed.</summary>
    public override float[]? AutoFrame(double[] coeffs, float aspect, out string note)
    {
        OrbitView? v = Basins.BoundedFrame(coeffs, StartBox(coeffs, aspect), aspect);
        if (v is not { } view)
        {
            note = "every start point escapes";
            return null;
        }
        note = Basins.Census(coeffs, view.Rect(aspect)).Describe();
        return OrbitOutput.ViewArray(view);
    }

    public override IModeRenderer CreateRenderer(PathFile path, FrameJob job) => new Renderer(path, job.Width, job.Height, job.Ss);

    /// <summary>Small renders of every frame (and its mix), compared step by step.</summary>
    public override List<Dissolves.Jump> DetectFlashes(PathFile path, FrameJob job, out int candidates)
    {
        int w = Dissolves.RenderedDetectWidth, h = Dissolves.RenderedDetectHeight(path.Aspect);
        using var r = new Renderer(path, w, h, 1, Math.Min(path.Render.MaxIterations, PreviewMaxIter));
        var buf = new byte[w * h * 4];
        return Dissolves.DetectRendered(path, w, h, s =>
        {
            r.Render(s, null, buf);
            return buf;
        }, out candidates);
    }

    public override string DescribeQuality(RenderProfile p, PathFile path) => $"ss {p.Ss}, maxiter {path.Render.MaxIterations}";

    public override string DescribeLook(TakeRecipe r)
    {
        string cycles = string.Join(", ", r.Look.CyclePalettes ?? DefaultCyclePalettes.Select(Palettes.NameOf).ToList());
        return $", cycles {cycles}, escape {r.Look.EscapePalette ?? Palettes.NameOf(DefaultEscapePalette)}, " +
               $"colour scale {EscapeMode.V(r.Look.ColorScale, DefaultColorScale)}, phase shade {(r.Look.PhaseShade ?? BasinsRenderer.DefaultPhaseShade).ToString("0.##", CultureInfo.InvariantCulture)}";
    }

    public override string DescribeRender(BakeSpec spec, TakeRecipe r) => $"maxiter {EscapeMode.V(r.Render.MaxIter, DefaultMaxIter)}";

    /// <summary>
    /// Basins frames through <see cref="BasinsRenderer"/>, with the frame's tracked census (or one taken
    /// on the spot for paths without it); a palette cross-fade renders the state twice.
    /// </summary>
    internal sealed class Renderer : IModeRenderer
    {
        private readonly BasinsRenderer _r;
        private readonly RenderSettings _s;
        private readonly BasinsSettings _b;
        private readonly int? _maxIterOverride;
        private readonly double _aspect;
        private byte[]? _scratch;
        private object? _censusKey;
        private BasinCensus? _census;

        public Renderer(PathFile path, int width, int height, int ss, int? maxIter = null)
        {
            _s = path.Render;
            _b = path.Basins!;
            _maxIterOverride = maxIter;
            _aspect = (double)width / height;
            _r = new BasinsRenderer(width, height) { Supersample = ss };
        }

        public string Describe()
            => $"basins, ss {_r.Supersample}, maxiter {_maxIterOverride ?? _s.MaxIterations}, set {Palettes.NameOf(_s.ColorMap)}, " +
               $"cycles {string.Join("/", _b.CyclePalettes.Select(Palettes.NameOf))}, escape {PlaneMode.InsideName(_b.EscapePalette)}";

        private BasinCensus Census(FrameState state, double[] c, OrbitView view)
        {
            object key = (object?)state.Attractors ?? state.Coeffs;
            if (!ReferenceEquals(key, _censusKey) || _census is null)
            {
                _censusKey = key;
                if (state.Attractors is { } fa)
                    _census = fa.ToCensus();
                else
                {
                    _census = Basins.Census(c, view.Rect(_aspect), 4096);
                    BasinsBake.Track(null, _census, view.HalfHeight);
                }
            }
            return _census;
        }

        public void Render(FrameState state, FrameLook? look, byte[] bgra)
        {
            double[] c = state.Coeffs.Select(v => (double)v).ToArray();
            OrbitView view = OrbitOutput.View(state.View);
            BasinCensus census = Census(state, c, view);
            _r.MaxIterations = _maxIterOverride ?? look?.MaxIter ?? _s.MaxIterations;
            _r.ColorScale = look?.ColorScale ?? _s.ColorScale;
            _r.SetPalette = look?.ColorMap ?? _s.ColorMap;
            _r.SlotPalettes = _b.CyclePalettes;
            _r.EscapePalette = _b.EscapePalette;
            _r.PhaseShade = _b.PhaseShade;
            _r.Settle = _b.Settle;
            _r.Render(c, census, view, bgra);
            if (look is { Mix: > 0f } l)
            {
                _scratch ??= new byte[bgra.Length];
                _r.SetPalette = l.ColorMap2;
                _r.Render(c, census, view, _scratch);
                Dissolves.Blend(bgra, _scratch, bgra.Length, l.Mix);
            }
        }

        public string? Stats => _census?.Describe();

        public void Dispose() => _r.Dispose();
    }
}

/// <summary>
/// Motions of the basins view: escape keyframes (at constant parameter speed), attractor walks, loops and
/// tours (they keep the frame's strange attractor alive), and exact curves and static views; the bake
/// then frames, takes the census and tracks the attractors (<see cref="BasinsBake"/>).
/// </summary>
public sealed class BasinsMotions : MotionFamily
{
    private static readonly AttractorMotions Attractor = new();

    public override IReadOnlyDictionary<string, string[]> Types { get; } = new Dictionary<string, string[]>
    {
        ["keyframes"] = new[] { "Candidates", "Base", "Keys", "Closed", "Spline", "Ease", "EaseTime", "Dims" },
        ["walk"] = new[] { "Candidates", "Base", "Start", "Speed", "Jitter", "MinFill", "MinLyapunov", "Dims" },
        ["loop"] = new[] { "Candidates", "Base", "Start", "Planes", "Scale", "MinFill", "MinLyapunov", "Dims" },
        ["tour"] = new[] { "Candidates", "Base", "Keys", "Speed", "Jitter", "MinFill", "MinLyapunov", "Xfade", "Dims" },
        ["curve"] = new[] { "Candidates", "Base", "Dims", "Shape" },
        ["static"] = new[] { "Candidates", "Base", "Start" },
    };

    private static bool Attractors(string motion) => motion is "walk" or "loop" or "tour";

    public override KeySpec? DefaultCurveBase => new() { Ref = "z2" };

    public override void Validate(TakeRecipe r)
    {
        if (r.Motion.Shape?.Samples != null)
            throw new CliException("motion.shape.samples is for escape mode (curves in basins mode are computed every frame).");
    }

    public override BakeInputs Inputs(TakeRecipe r) => new(500, 60, 100, 12345, Pace: 0, RepairPasses: 0);

    public override BakeResult Bake(BakeSpec spec, Action<string> log)
    {
        BakeResult b = spec.Motion switch
        {
            // The spline's escape-score summary says nothing about basins: leave it out.
            "keyframes" => Baker.BakeEscape(spec, m => { if (!m.StartsWith("spline through")) log(m); }, camera: false),
            "walk" or "loop" or "tour" => Baker.BakeOrbits(spec, log, camera: false),
            _ => Baker.BakeExact(spec, log),
        };
        BasinsBake.Apply(b.Path, spec, log);
        return b;
    }

    public override IReadOnlyList<KeyRating> Rate(IReadOnlyList<double[]> coeffs, BakeSpec spec)
    {
        IReadOnlyList<KeyRating>? attractor = Attractors(spec.Motion) ? Attractor.Rate(coeffs, spec) : null;
        return coeffs.Select((c, i) =>
        {
            OrbitView? v = Basins.BoundedFrame(c, BasinsMode.StartBox(c, spec.Aspect), spec.Aspect);
            if (v is not { } view)
                return new KeyRating(false, 0, attractor is null ? "every start point escapes" : $"{attractor[i].Verdict}; every start point escapes");
            BasinCensus census = Basins.Census(c, view.Rect(spec.Aspect));
            int big = census.Count(0.05);
            string verdict = $"basins: {census.Describe()}";
            return attractor is null
                ? new KeyRating(census.Count(0) > 0, big, verdict)
                : new KeyRating(attractor[i].Usable, big, $"{attractor[i].Verdict}; {verdict}");
        }).ToList();
    }

    public override string ShapeSummary(IReadOnlyList<KeyRating> ratings, BakeSpec spec)
    {
        int multi = ratings.Count(r => r.Score >= 2);
        return $"{multi} of {ratings.Count} points along it have two or more basins of 5% or more" +
               (ratings.Count(r => !r.Usable) is int none and > 0 ? $" ({none} where everything escapes)" : "");
    }

    public override string? UnusableKeysHint(int count, BakeSpec spec)
        => Attractors(spec.Motion) ? Attractor.UnusableKeysHint(count, spec)
            : $"  ! {count} key(s) have no bounded attractor (every start point escapes).";
}

/// <summary>
/// The basins part of a bake. Walk by walk: frames the region of start points that stay bounded (from
/// the motion's view, or the previous frame's for exact motions), smooths it, adds the recipe camera; then
/// takes the census of attractors in every frame's view (seeded also from the previous frame's
/// attractors, so a small basin is not lost between frames) and tracks the cycles from frame to frame.
/// </summary>
public static class BasinsBake
{
    /// <summary>Census seeds and transient steps per frame.</summary>
    private const int CensusSeeds = 2048, CensusTransient = 1500;

    /// <summary>Seconds a cycle must live along a walk to get its own colour (shorter ones blink).</summary>
    public const double MinLife = 0.2;

    /// <summary>
    /// Drop cycles that live fewer than <paramref name="minFrames"/> frames in a row (a walk through a
    /// periodic window of its strange attractor, or a cycle with a tiny basin found now and then): their
    /// basins render as the set's. A frame that loses one, or has no attractor at all, and has no set of
    /// its own borrows the nearest frame's set.
    /// Returns the cycles dropped.
    /// </summary>
    private static int FoldBlinks(BasinCensus[] censuses, int minFrames)
    {
        int n = censuses.Length, dropped = 0;
        var lost = new bool[n];
        foreach (int slot in censuses.SelectMany(c => c.Cycles.Select(y => y.Slot)).Distinct().ToList())
        {
            int i = 0;
            while (i < n)
            {
                if (!censuses[i].Cycles.Any(c => c.Slot == slot))
                {
                    i++;
                    continue;
                }
                int j = i;
                while (j < n && censuses[j].Cycles.Any(c => c.Slot == slot))
                    j++;
                if (j - i < minFrames && j - i < n)
                {
                    for (int k = i; k < j; k++)
                    {
                        censuses[k].Cycles.RemoveAll(c => c.Slot == slot);
                        lost[k] = true;
                    }
                    dropped++;
                }
                i = j;
            }
        }
        for (int i = 0; i < n; i++)
        {
            // A periodic window can take every orbit of the strange set: with its cycle gone, the frame
            // borrows the set of the nearest frame that has one.
            if (censuses[i].Set != null || (censuses[i].Cycles.Count > 0 && !lost[i]))
                continue;
            int near = Enumerable.Range(0, n).Where(k => censuses[k].Set != null).OrderBy(k => Math.Abs(k - i)).DefaultIfEmpty(-1).First();
            if (near >= 0)
                censuses[i].Set = censuses[near].Set;
        }
        return dropped;
    }

    public static void Apply(PathFile path, BakeSpec spec, Action<string> log)
    {
        double aspect = spec.Aspect, fps = spec.Fps;
        double sigma = Math.Max(0, spec.CamSmooth * fps);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var chains = WalkChains.Of(path);
        bool wrap = path.Loop && chains.Count == 1;
        bool placeholder = spec.Motion is "curve" or "static"; // exact bakes leave the views to the mode
        CameraPlan plan = spec.CameraPlan();
        CameraTrack? track = plan.IsIdentity ? null : plan.Build(path.Keyframes.Select(k => (double)(k.Frame ?? 0)).ToList());

        int unframed = 0, births = 0, deaths = 0, setFrames = 0, slotsUsed = 0, slots = 0, folded = 0;
        var periods = new SortedSet<int>();
        foreach (var chain in chains)
        {
            // The bounded region of every frame, smoothed along the walk.
            var frames = placeholder && Math.Abs(fps - OrbitPaths.WalkFps) > 1e-9 && chain.Count > 1
                ? ExactFramesResampled(chain, path, fps, aspect)
                : new OrbitView?[chain.Count];
            OrbitView? prev = null;
            for (int i = 0; i < chain.Count && frames.All(v => v is null); i++)
            {
                double[] c = Doubles(chain[i].Coeffs(path));
                OrbitView start = !placeholder ? Doubled(OrbitOutput.View(chain[i].View(path)))
                                  : prev is { } p ? p with { HalfHeight = p.HalfHeight * 1.5 } : BasinsMode.StartBox(c, aspect);
                frames[i] = Basins.BoundedFrame(c, start, aspect);
                prev = frames[i] ?? prev;
            }
            int none = frames.Count(v => v is null);
            unframed += none;
            if (none == chain.Count)
                throw new CliException("basins: every start point escapes in every frame (no bounded attractor to show).");
            OrbitPaths.FillGaps(frames, wrap);
            double[] cx = OrbitPaths.Smooth(frames.Select(v => v!.Value.Cx).ToArray(), sigma, wrap);
            double[] cy = OrbitPaths.Smooth(frames.Select(v => v!.Value.Cy).ToArray(), sigma, wrap);
            double[] lh = OrbitPaths.Smooth(frames.Select(v => Math.Log(v!.Value.HalfHeight)).ToArray(), sigma, wrap);

            // Census in the final view, tracked along the walk.
            BasinCensus? before = null;
            var seen = new HashSet<int>();
            var censuses = new BasinCensus[chain.Count];
            for (int i = 0; i < chain.Count; i++)
            {
                WalkSlot sl = chain[i];
                var auto = new CamView(cx[i], cy[i], Math.Exp(lh[i]));
                CamView v = track?.Evaluate(sl.F, auto) ?? auto;
                sl.SetView(path, new[] { (float)v.Cx, (float)v.Cy, (float)v.Hh });
                var view = new OrbitView(v.Cx, v.Cy, v.Hh);
                double[] c = Doubles(sl.Coeffs(path));
                BasinCensus census = Basins.Census(c, view.Rect(aspect), CensusSeeds, CensusTransient, 1, Continuation(before));
                var (born, died) = Track(before, census, view.HalfHeight);
                if (before != null)
                {
                    births += born;
                    deaths += died;
                }
                censuses[i] = census;
                before = census;
            }

            folded += FoldBlinks(censuses, Math.Max(2, (int)Math.Round(MinLife * fps)));
            for (int i = 0; i < chain.Count; i++)
            {
                BasinCensus census = censuses[i];
                foreach (BasinCycle cyc in census.Cycles)
                {
                    seen.Add(cyc.Slot);
                    periods.Add(cyc.Period);
                }
                if (census.Set != null)
                    setFrames++;
                slots++;
                FrameAttractors fa = FrameAttractors.From(census);
                WalkSlot sl = chain[i];
                if (sl.Mix != null)
                    sl.Mix.Attractors = fa;
                else
                {
                    PathFrame fr = path.Frames[sl.F];
                    fr.Attractors = fa;
                    fr.Score = census.Count(0.05);
                }
            }
            slotsUsed = Math.Max(slotsUsed, seen.Count);
        }

        path.Panel = PathFile.PanelBasins;
        path.Basins ??= new BasinsSettings();
        string cycles = periods.Count == 0 ? "no attracting cycles" : $"cycles of period {string.Join(", ", periods)} in {slotsUsed} colour slot(s)";
        log($"basins: {cycles}; strange set in {setFrames} of {slots} frames; {births} birth(s), {deaths} death(s) along the take" +
            (folded > 0 ? $"; {folded} cycle(s) living under {MinLife} s (periodic windows) folded into the set" : "") +
            (unframed > 0 ? $"; {unframed} frame(s) where everything escapes borrow a neighbour's view" : "") + $", {sw.Elapsed.TotalSeconds:F1}s");
    }

    /// <summary>
    /// The bounded region of every frame of an exact motion (static, curve) at a frame rate other than 30 fps.
    /// Each frame's search starts from the previous frame's region, so that chain runs on the 30 fps grid
    /// (<see cref="OrbitPaths.WalkFps"/>) and is resampled to the take's frames: the camera then moves as it
    /// does at 30 fps instead of a chain twice as long wandering elsewhere.
    /// </summary>
    private static OrbitView?[] ExactFramesResampled(List<WalkSlot> chain, PathFile path, double fps, double aspect)
    {
        int n = chain.Count;
        double perRef = fps / OrbitPaths.WalkFps; // take frames per 30 fps frame
        int nRef = (int)Math.Floor((n - 1) / perRef + 1e-9) + 1;
        var refs = new OrbitView?[nRef];
        OrbitView? prev = null;
        for (int r = 0; r < nRef; r++)
        {
            double[] c = Doubles(chain[Math.Min(n - 1, (int)Math.Round(r * perRef))].Coeffs(path));
            OrbitView start = prev is { } p ? p with { HalfHeight = p.HalfHeight * 1.5 } : BasinsMode.StartBox(c, aspect);
            refs[r] = Basins.BoundedFrame(c, start, aspect);
            prev = refs[r] ?? prev;
        }
        if (refs.All(v => v is null))
            return new OrbitView?[n];
        OrbitPaths.FillGaps(refs, false);
        var frames = new OrbitView?[n];
        for (int i = 0; i < n; i++)
        {
            double x = Math.Min(i / perRef, nRef - 1);
            int r0 = Math.Min((int)Math.Floor(x), nRef - 1), r1 = Math.Min(r0 + 1, nRef - 1);
            double t = x - r0;
            OrbitView a = refs[r0]!.Value, b = refs[r1]!.Value;
            frames[i] = new OrbitView(a.Cx + (b.Cx - a.Cx) * t, a.Cy + (b.Cy - a.Cy) * t,
                                      Math.Exp(Math.Log(a.HalfHeight) + (Math.Log(b.HalfHeight) - Math.Log(a.HalfHeight)) * t));
        }
        return frames;
    }

    private static double[] Doubles(float[] v) => v.Select(x => (double)x).ToArray();

    private static OrbitView Doubled(OrbitView v) => v with { HalfHeight = Math.Max(v.HalfHeight, 1e-3) * 2 };

    /// <summary>Start points that find the previous frame's attractors again: every cycle point, and some points of the set.</summary>
    private static IReadOnlyList<(double X, double Y)>? Continuation(BasinCensus? before)
    {
        if (before is null)
            return null;
        var pts = new List<(double, double)>();
        foreach (BasinCycle c in before.Cycles)
            for (int i = 0; i < c.Period; i++)
                pts.Add((c.X[i], c.Y[i]));
        if (before.Set is { } s)
            for (int i = 0; i < s.X.Length; i += Math.Max(1, s.X.Length / 16))
                pts.Add((s.X[i], s.Y[i]));
        return pts;
    }

    /// <summary>
    /// Give <paramref name="cur"/>'s cycles their colour slots: a cycle near one of the previous frame's
    /// (same period, or one twice or half as long: period doubling) keeps its slot, its points rotated to
    /// line up so its phases do not jump; a new one takes the lowest slot free in both frames (the first
    /// frame: by basin size). Returns the cycles born and died.
    /// </summary>
    public static (int Born, int Died) Track(BasinCensus? prev, BasinCensus cur, double hh)
    {
        if (prev is null)
        {
            int k = 0;
            foreach (BasinCycle c in cur.Cycles.OrderByDescending(c => c.Share))
                c.Slot = k++;
            return (cur.Cycles.Count, 0);
        }
        var pairs = new List<(double Cost, int C, int P, int Shift)>();
        for (int i = 0; i < cur.Cycles.Count; i++)
            for (int j = 0; j < prev.Cycles.Count; j++)
            {
                var (cost, shift) = Match(cur.Cycles[i], prev.Cycles[j]);
                if (cost < 0.25 * hh)
                    pairs.Add((cost + (cur.Cycles[i].Period == prev.Cycles[j].Period ? 0 : 0.1 * hh), i, j, shift));
            }
        var usedC = new HashSet<int>();
        var usedP = new HashSet<int>();
        foreach (var (_, ci, pi, shift) in pairs.OrderBy(p => p.Cost))
        {
            if (usedC.Contains(ci) || usedP.Contains(pi))
                continue;
            usedC.Add(ci);
            usedP.Add(pi);
            cur.Cycles[ci].Slot = prev.Cycles[pi].Slot;
            cur.Cycles[ci].Rotate(shift);
        }
        var taken = new HashSet<int>(prev.Cycles.Select(c => c.Slot));
        foreach (int ci in usedC)
            taken.Add(cur.Cycles[ci].Slot);
        int born = 0;
        foreach (BasinCycle c in cur.Cycles.Where((_, i) => !usedC.Contains(i)).OrderByDescending(c => c.Share))
        {
            int slot = 0;
            while (taken.Contains(slot))
                slot++;
            c.Slot = slot;
            taken.Add(slot);
            born++;
        }
        return (born, prev.Cycles.Count - usedP.Count);
    }

    /// <summary>
    /// How far cycle <paramref name="c"/> is from <paramref name="p"/> (the largest distance from a point to
    /// its match), and the rotation of c's points that lines its point 0 up with p's.
    /// </summary>
    private static (double Cost, int Shift) Match(BasinCycle c, BasinCycle p)
    {
        static double D(double x0, double y0, double x1, double y1) => Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        if (c.Period == p.Period)
        {
            double best = double.MaxValue;
            int shift = 0;
            for (int s = 0; s < c.Period; s++)
            {
                double worst = 0;
                for (int i = 0; i < c.Period && worst < best; i++)
                    worst = Math.Max(worst, D(c.X[(i + s) % c.Period], c.Y[(i + s) % c.Period], p.X[i], p.Y[i]));
                if (worst < best)
                    (best, shift) = (worst, s);
            }
            return (best, shift);
        }
        if (c.Period % p.Period != 0 && p.Period % c.Period != 0)
            return (double.MaxValue, 0);
        // Period doubling (either way): every point of the longer cycle near some point of the shorter.
        BasinCycle lng = c.Period > p.Period ? c : p, sht = c.Period > p.Period ? p : c;
        double cost = 0;
        for (int i = 0; i < lng.Period; i++)
        {
            double near = double.MaxValue;
            for (int j = 0; j < sht.Period; j++)
                near = Math.Min(near, D(lng.X[i], lng.Y[i], sht.X[j], sht.Y[j]));
            cost = Math.Max(cost, near);
        }
        int first = 0;
        double d0 = double.MaxValue;
        for (int s = 0; s < c.Period; s++)
            if (D(c.X[s], c.Y[s], p.X[0], p.Y[0]) is double d && d < d0)
                (d0, first) = (d, s);
        return (cost, first);
    }
}
