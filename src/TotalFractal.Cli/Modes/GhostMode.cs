using System.Globalization;
using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Modes;

/// <summary>
/// The ghost view: a strange attractor pushed just past its crisis, where it stops being an attractor.
/// Orbits started over it still trace its shape, as silk-like ribbons, for a few hundred steps before
/// they escape; the view is the density of those slowly escaping orbits (ghost.comp, tone-mapped like
/// the orbit view). Splat style. Takes move like the orbit view (walks, loops, tours that keep the
/// living attractor chaotic); the bake then pushes every frame to the same median escape time, frames
/// the ghost from its own density and measures its exposure.
/// </summary>
public sealed class GhostMode : ViewMode
{
    public override string Name => PathFile.PanelGhost;
    public override RenderStyle Style => RenderStyle.Splat;
    public override MotionFamily Motions { get; } = new GhostMotions();
    public override string[] LookFields { get; } = { "Palette", "Gamma", "Knee", "ExposureScale", "ColorBy" };
    public override string[] RenderFields { get; } = { "MaxIter", "MinEscape", "RngSeed" };
    public override int DefaultMaxIter => 3000;

    public const double DefaultEscape = 300;

    /// <summary>Largest median escape the push search can aim for.</summary>
    public const double MaxEscape = 5000;
    public const int DefaultMinEscape = 20;

    /// <summary>look.colorBy / --color-by values of the ghost view.</summary>
    public static readonly string[] ColorByNames = { "density", "direction" };

    /// <summary>ice; classic (a hue wheel) when coloured by direction.</summary>
    public static int DefaultPaletteFor(string? colorBy) => colorBy == "direction" ? 4 : 6;

    public override int DefaultPalette(TakeRecipe r) => DefaultPaletteFor(r.Look.ColorBy);

    public override void Validate(TakeRecipe r)
    {
        if (r.Look.ColorBy is { } cb && !ColorByNames.Contains(cb))
            throw new CliException($"look.colorBy in ghost mode is density or direction (got '{cb}').");
        if (r.Render.MaxIter is { IsConstant: false })
            throw new CliException("render.maxIter is a number in ghost mode (the bake searches its push with the same orbit length).");
        int maxIter = MaxIter(r), minEscape = r.Render.MinEscape ?? DefaultMinEscape;
        if (maxIter is < 50 or > 100_000)
            throw new CliException("render.maxIter must be 50..100000 in ghost mode.");
        if (minEscape < 1 || minEscape >= maxIter)
            throw new CliException("render.minEscape must be at least 1 and below render.maxIter.");
        GhostSpec g = r.Ghost ?? new GhostSpec();
        if (g.Along is { } a && a != "auto")
            GhostPush.ParseAxis(a);
        if (g.Push != null && g.Escape != null)
            throw new CliException("ghost: give escape (a median escape time to push to) or push (a fixed push), not both.");
        g.Escape?.Validate("ghost.escape", 2, MaxEscape);
        g.Push?.Validate("ghost.push", -GhostPush.MaxPush, GhostPush.MaxPush);
        if (g.Push != null && g.Along is null or "auto")
            throw new CliException("ghost.push needs ghost.along (the direction to push in), e.g. \"-a1\".");
    }

    private static int MaxIter(TakeRecipe r) => (int)Math.Round(r.Render.MaxIter?.At(0) ?? 3000);

    public ResolvedGhost ResolveGhost(TakeRecipe r)
        => new(r.Ghost?.Along ?? "auto", r.Ghost?.Escape ?? DefaultEscape, r.Ghost?.Push, MaxIter(r), r.Render.MinEscape ?? DefaultMinEscape);

    public override void ApplyLook(PathFile path, TakeRecipe r, float pointsPerPixel)
    {
        path.Render = new RenderSettings { MaxIterations = MaxIter(r), ColorMap = TakeResolver.Palette(r) };
        path.Ghost ??= new GhostSettings();
        GhostSettings g = path.Ghost;
        g.PointsPerPixel = pointsPerPixel;
        g.MinEscape = r.Render.MinEscape ?? DefaultMinEscape;
        g.RngSeed = r.Render.RngSeed ?? 12345;
        g.Gamma = (float)(r.Look.Gamma?.At(0) ?? 1);
        g.Knee = (float)(r.Look.Knee?.At(0) ?? OrbitDensityRenderer.DefaultKnee);
        g.ColorBy = r.Look.ColorBy is null or "density" ? null : r.Look.ColorBy;
    }

    public override void Prepare(PathFile path) => path.Ghost ??= new GhostSettings();

    public override string? ReadFrameOptions(CliArgs a, PathFile path, FrameJob job)
    {
        GhostSettings g = path.Ghost!;
        g.PointsPerPixel = a.Float("ppp", g.PointsPerPixel);
        g.Gamma = a.Float("gamma", g.Gamma);
        g.Knee = a.Float("knee", g.Knee);
        g.RngSeed = (uint)a.Int("rng", (int)g.RngSeed);
        g.MinEscape = a.Int("min-escape", g.MinEscape);
        if (a.Str("color-by") is { } cb)
            g.ColorBy = ColorByNames.Contains(cb.ToLowerInvariant())
                ? cb.ToLowerInvariant() == "density" ? null : cb.ToLowerInvariant()
                : throw new CliException("--color-by in ghost mode is density or direction.");
        if (g.PointsPerPixel <= 0 || g.Gamma <= 0 || g.Knee <= 0 || g.MinEscape < 1)
            throw new CliException("Ghost options need --ppp > 0, --gamma > 0, --knee > 0 and --min-escape >= 1.");
        job.Seeds = OrbitOutput.SeedsOverride(a);
        job.ExposureScale = a.Float("exposure-scale", 1f);
        return a.Has("ss") || a.Has("color-scale") ? "note: --ss and --color-scale are not used for ghost paths (raise --ppp for less grain)." : null;
    }

    public override IReadOnlyList<string> WriteDiagnostics(BakeResult b, string stem)
    {
        int w = 240, h = Math.Max(16, (int)Math.Round(w / b.Path.Aspect));
        using var r = new Renderer(b.Path, w, h, null, 1f);
        PathStrips.Rendered(b.Path, stem + "_strip.png", r, w, h,
            f => f.Push is { } p ? $"f{{0}} {p.ToString("0.0000", CultureInfo.InvariantCulture)}" : "f{0}");
        return new[] { stem + "_strip.png" };
    }

    /// <summary>The living attractor's frame (the ghost spreads further; the bake frames it from its density).</summary>
    public override float[]? AutoFrame(double[] coeffs, float aspect, out string note)
    {
        AttractorStats st = AttractorAnalysis.Analyze(coeffs, aspect, 1000, 20000, true, 4000);
        note = OrbitOutput.Describe(st);
        return st.Bounded && st.Frame.HalfHeight > 0 ? OrbitOutput.ViewArray(st.Frame) : null;
    }

    public override IModeRenderer CreateRenderer(PathFile path, FrameJob job)
        => new Renderer(path, job.Width, job.Height, job.Seeds, job.ExposureScale);

    /// <summary>Small renders of every frame (and its mix) at the baked exposure, compared step by step.</summary>
    public override List<Dissolves.Jump> DetectFlashes(PathFile path, FrameJob job, out int candidates)
    {
        int w = Dissolves.RenderedDetectWidth, h = Dissolves.RenderedDetectHeight(path.Aspect);
        using var r = new Renderer(path, w, h, null, 1f, palette: 6);
        var buf = new byte[w * h * 4];
        return Dissolves.DetectRendered(path, w, h, s =>
        {
            r.Render(s, null, buf);
            return buf;
        }, out candidates);
    }

    public override string DescribeQuality(RenderProfile p, PathFile path) => $"{p.Ppp:G4} points per pixel";

    public override string DescribeLook(TakeRecipe r)
        => (r.Look.ColorBy is "direction" ? ", colour by direction" : "") + $", gamma {EscapeMode.V(r.Look.Gamma, 1)}, knee {EscapeMode.V(r.Look.Knee, OrbitDensityRenderer.DefaultKnee)}, exposure x{EscapeMode.V(r.Look.ExposureScale, 1)}";

    public override string DescribeRender(BakeSpec spec, TakeRecipe r)
    {
        ResolvedGhost g = spec.Ghost!;
        string along = g.Along == "auto" ? "the nearest crisis along +-a1 or +-a7" : g.Along;
        string how = g.Push is { } p ? $"push {g.Along} by {p}" : $"push towards {along} to a median escape of {g.Escape} steps";
        return $"{how}; maxiter {g.MaxIter}, min escape {g.MinEscape}, rng {spec.RngSeed}";
    }

    /// <summary>
    /// Ghost frames: accumulate once per state (seeds over the state's seed area), tone-map at the bake's
    /// exposure (times the look's scale, or measured when the state has none); a palette cross-fade only
    /// tone-maps again.
    /// </summary>
    internal sealed class Renderer : IModeRenderer
    {
        private readonly OrbitDensityRenderer _r;
        private readonly GhostSettings _g;
        private readonly int _colorMap, _maxIter, _width, _height;
        private readonly int? _seeds;
        private readonly float _exposureScale;
        private byte[]? _scratch;
        private double _exposure = double.NaN;

        public Renderer(PathFile path, int width, int height, int? seeds, float exposureScale, int? palette = null)
        {
            _g = path.Ghost!;
            _colorMap = palette ?? path.Render.ColorMap;
            _maxIter = path.Render.MaxIterations;
            _seeds = seeds;
            _exposureScale = exposureScale;
            _width = width;
            _height = height;
            _r = new OrbitDensityRenderer(width, height);
        }

        public string Describe()
        {
            GhostSampling s = _g.Sampling(_width, _height, _seeds, _maxIter);
            return $"ghost{(_g.Label.Length > 0 ? $" ({_g.Label})" : "")}, {s.Seeds} seeds of up to {s.MaxIter} steps (escaping after {s.MinEscape} or more), " +
                   $"colormap {Palettes.NameOf(_colorMap)}{(_g.By == GhostColorBy.Direction ? ", colour by direction" : "")}";
        }

        /// <summary>Accumulate a state; returns the exposure to tone-map it with.</summary>
        private double Accumulate(FrameState state, int maxIter, double scale)
        {
            float[] seeds = state.Seeds ?? state.View;
            GhostSampling s = _g.Sampling(_width, _height, _seeds, maxIter);
            _r.AccumulateGhost(QuadraticMap.FromArray(state.Coeffs), OrbitOutput.View(state.View), GhostSettings.SeedBox(seeds, _r.Aspect), s, _g.By);
            double e = (state.Exposure ?? double.NaN) * scale;
            if (double.IsNaN(e))
                e = _r.MeasureExposure();
            return double.IsNaN(e) ? 20 : e;
        }

        public void Render(FrameState state, FrameLook? look, byte[] bgra)
        {
            if (look is not { } l)
            {
                _exposure = Accumulate(state, _maxIter, _exposureScale);
                _r.Resolve(_exposure, _colorMap, _g.Gamma, _g.Knee, bgra);
                return;
            }
            _exposure = Accumulate(state, l.MaxIter, l.ExposureScale);
            _r.Resolve(_exposure, l.ColorMap, l.Gamma, l.Knee, bgra);
            if (l.Mix > 0f)
            {
                _scratch ??= new byte[bgra.Length];
                _r.Resolve(_exposure, l.ColorMap2, l.Gamma, l.Knee, _scratch);
                Dissolves.Blend(bgra, _scratch, bgra.Length, l.Mix);
            }
        }

        public string? Stats
        {
            get
            {
                if (double.IsNaN(_exposure))
                    return null;
                var (seeds, points) = _r.GhostCounts();
                return $"exposure {_exposure:F1}, {seeds} seeds drawn, {points / 1e6:F0}M points";
            }
        }

        public void Dispose() => _r.Dispose();
    }
}

/// <summary>
/// Motions of the ghost view: the attractor family's walks, loops, tours, curves and static views of the
/// living attractor, then pushed past its crisis frame by frame (<see cref="GhostBake"/>).
/// </summary>
public sealed class GhostMotions : MotionFamily
{
    private static readonly AttractorMotions Attractor = new();

    public override IReadOnlyDictionary<string, string[]> Types => Attractor.Types;

    public override void Validate(TakeRecipe r) => Attractor.Validate(r);

    public override BakeInputs Inputs(TakeRecipe r) => new(0, 60, 100, r.Render.RngSeed ?? 12345);

    public override BakeResult Bake(BakeSpec spec, Action<string> log)
    {
        BakeResult b = Baker.BakeOrbits(spec, log, camera: false);
        GhostBake.Apply(b.Path, spec, log);
        return b;
    }

    public override IReadOnlyList<KeyRating> Rate(IReadOnlyList<double[]> coeffs, BakeSpec spec)
    {
        ResolvedGhost g = spec.Ghost!;
        var att = Attractor.Rate(coeffs, spec);
        using var gp = new GhostPush(g.Escape.At(0));
        return coeffs.Select((c, i) =>
        {
            AttractorStats st = AttractorAnalysis.Quick(c, spec.Aspect);
            if (!st.Bounded || st.Frame.HalfHeight <= 0)
                return new KeyRating(false, 0, $"{att[i].Verdict} - nothing to push");
            string ghost;
            bool found;
            if (g.Push is { } p)
            {
                var (ix, sg) = GhostPush.ParseAxis(g.Along);
                double push = p.At(0);
                var m = gp.Measure(c, GhostPush.Axis(ix, sg), new[] { push }, st.Frame, spec.Aspect, g.Escape.At(0))[0];
                found = double.IsFinite(m.Median);
                ghost = $"push {GhostPush.AxisName(ix, sg)} by {push:G3}: median escape {(found ? m.Median.ToString("F0") : "none (still bounded)")}";
            }
            else if (g.Along == "auto")
            {
                var best = gp.BestAxis(c, st.Frame, spec.Aspect);
                found = best != null;
                ghost = best is { } bb ? $"nearest crisis {GhostPush.AxisName(bb.Index, bb.Sign)} by {bb.Fit.Push:G3}" : "no crisis along +-a1 or +-a7";
            }
            else
            {
                var (ix, sg) = GhostPush.ParseAxis(g.Along);
                var fit = gp.Find(c, GhostPush.Axis(ix, sg), st.Frame, spec.Aspect);
                found = fit is { Push: > 0 };
                ghost = fit is { } f ? (f.Push > 0 ? $"push {GhostPush.AxisName(ix, sg)} by {f.Push:G3}" : "already escapes") : $"no crisis along {g.Along}";
            }
            return new KeyRating(att[i].Usable && found, att[i].Score, $"{att[i].Verdict}; ghost: {ghost}");
        }).ToList();
    }

    public override string ShapeSummary(IReadOnlyList<KeyRating> ratings, BakeSpec spec)
    {
        int good = ratings.Count(r => r.Usable);
        return $"{good} of {ratings.Count} points along it are strange attractors with a crisis to push to";
    }

    public override string? UnusableKeysHint(int count, BakeSpec spec)
        => $"  ! {count} key(s) are not strange attractors with a crisis in reach: ghosts start from chaotic attractors (search --mode attractor); try ghost.along.";
}

/// <summary>
/// The ghost part of a bake. On a path of living attractors (with their auto views): finds each frame's
/// push (to the median escape wanted, near the previous frame's), smooths it, pushes the coefficients,
/// keeps the living frame as the seed area, frames the ghost from a coarse render of its density, adds
/// the recipe camera, and measures and smooths the exposure.
/// </summary>
public static class GhostBake
{
    /// <summary>Size of the bake's measuring renders (framing and exposure).</summary>
    private const int MeasureWidth = 320;

    public static void Apply(PathFile path, BakeSpec spec, Action<string> log)
    {
        ResolvedGhost g = spec.Ghost!;
        double aspect = spec.Aspect, fps = spec.Fps;
        int n = path.Frames.Count;
        bool loop = path.Loop;
        double sigma = Math.Max(0, spec.CamSmooth * fps);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        // Walks, as chains of (frame, mix) slots: a tour's cross-fade starts the next walk in the mixes,
        // and the main frames carry on with it once the fade is over. Each walk is searched and smoothed
        // on its own, so nothing blurs across the cut between two attractors.
        var chains = new List<List<Slot>> { new() };
        int mainChain = 0, mixChain = -1;
        for (int f = 0; f < n; f++)
        {
            PathFrame fr = path.Frames[f];
            chains[mainChain].Add(new Slot(f, null));
            if (fr.Mix is { } m)
            {
                if (mixChain < 0)
                {
                    chains.Add(new List<Slot>());
                    mixChain = chains.Count - 1;
                }
                chains[mixChain].Add(new Slot(f, m));
                if (f + 1 == n || path.Frames[f + 1].Mix is null)
                    (mainChain, mixChain) = (mixChain, -1);
            }
        }
        bool wrap = loop && chains.Count == 1;
        foreach (var chain in chains)
            foreach (var sl in chain)
                sl.Seeds = sl.View(path);

        // Direction: given, or per walk the nearest crisis of its first frame.
        using var gp = new GhostPush(g.Escape.At(0));
        var axes = new (int Index, int Sign)[chains.Count];
        for (int k = 0; k < chains.Count; k++)
        {
            if (g.Along != "auto")
            {
                axes[k] = GhostPush.ParseAxis(g.Along);
                continue;
            }
            Slot first = chains[k][0];
            var best = gp.BestAxis(Doubles(first.Coeffs(path)), OrbitOutput.View(first.Seeds!), aspect)
                       ?? throw new CliException($"ghost: no crisis along +-a1 or +-a7 within reach of {(chains.Count > 1 ? $"walk {k + 1}'s" : "the first frame's")} attractor; give ghost.along.");
            axes[k] = (best.Index, best.Sign);
        }
        string Axes() => string.Join(", ", axes.Select(a => GhostPush.AxisName(a.Index, a.Sign)).Distinct());
        if (g.Along == "auto")
            log($"ghost: auto direction {string.Join(", ", axes.Select(a => GhostPush.AxisName(a.Index, a.Sign)))} (nearest crisis{(chains.Count > 1 ? " of each walk" : "")})");

        // Pushes, chained along each walk.
        int missing = 0, slots = 0;
        var allPushes = new List<double>();
        for (int k = 0; k < chains.Count; k++)
        {
            var chain = chains[k];
            double[] dir = GhostPush.Axis(axes[k].Index, axes[k].Sign);
            var push = new double?[chain.Count];
            double? near = null;
            for (int i = 0; i < chain.Count; i++)
            {
                Slot sl = chain[i];
                if (g.Push is { } pc)
                {
                    push[i] = pc.At(sl.F / fps);
                    continue;
                }
                GhostFit? fit = gp.Find(Doubles(sl.Coeffs(path)), dir, OrbitOutput.View(sl.Seeds!), aspect, near, g.Escape.At(sl.F / fps));
                near = fit is { Push: > 0 } ok ? ok.Push : null;
                push[i] = fit?.Push;
            }
            int miss = push.Count(p => p is null);
            missing += miss;
            slots += chain.Count;
            if (miss == chain.Count)
                throw new CliException($"ghost: no frame of {(chains.Count > 1 ? $"walk {k + 1}" : "the path")} reaches a crisis along {GhostPush.AxisName(axes[k].Index, axes[k].Sign)} within a push of {GhostPush.MaxPush}.");
            for (int i = 0; i < chain.Count; i++)
                chain[i].Found = push[i] != null;
            OrbitPaths.FillGaps(push, wrap);
            double[] pushes = push.Select(p => p!.Value).ToArray();
            if (g.Push is null)
                pushes = OrbitPaths.Smooth(pushes, sigma, wrap);
            for (int i = 0; i < chain.Count; i++)
                chain[i].Push(path, dir, pushes[i]);
            allPushes.AddRange(pushes);
        }
        log($"ghost: push {Axes()} by {allPushes.Min():G3}..{allPushes.Max():G3}" +
            (g.Push is null ? $" (median escape {g.Escape} steps)" : "") +
            (missing > 0 ? $"; {missing} of {slots} frames without a crisis in reach borrow a neighbour's push" : "") +
            $", {sw.Elapsed.TotalSeconds:F1}s");

        // Frame each ghost from its density, smooth along the walk, then the recipe camera; exposure in the final view.
        int mw = MeasureWidth, mh = Math.Max(16, (int)Math.Round(mw / aspect));
        var s = new GhostSettings { MinEscape = g.MinEscape, RngSeed = spec.RngSeed }.Sampling(mw, mh, maxIter: g.MaxIter);
        using var r = new OrbitDensityRenderer(mw, mh);
        CameraPlan plan = spec.CameraPlan();
        CameraTrack? track = plan.IsIdentity ? null : plan.Build(path.Keyframes.Select(k => (double)(k.Frame ?? 0)).ToList());
        int unframed = 0;
        foreach (var chain in chains)
        {
            var frames = chain.Select(sl => Frame(r, sl.Coeffs(path), sl.Seeds!, s)).ToArray();
            int none = frames.Count(v => v is null);
            unframed += none;
            if (none == chain.Count)
                throw new CliException("ghost: no orbit lingers in view in any frame (pushed too far? raise ghost.escape).");
            OrbitPaths.FillGaps(frames, wrap);
            double[] cx = OrbitPaths.Smooth(frames.Select(v => v!.Value.Cx).ToArray(), sigma, wrap);
            double[] cy = OrbitPaths.Smooth(frames.Select(v => v!.Value.Cy).ToArray(), sigma, wrap);
            double[] lh = OrbitPaths.Smooth(frames.Select(v => Math.Log(v!.Value.HalfHeight)).ToArray(), sigma, wrap);
            var exposure = new double?[chain.Count];
            for (int i = 0; i < chain.Count; i++)
            {
                Slot sl = chain[i];
                var auto = new CamView(cx[i], cy[i], Math.Exp(lh[i]));
                CamView v = track?.Evaluate(sl.F, auto) ?? auto;
                float[] view = { (float)v.Cx, (float)v.Cy, (float)v.Hh };
                sl.SetView(path, view);
                exposure[i] = Exposure(r, sl.Coeffs(path), view, sl.Seeds!, s);
            }
            OrbitPaths.FillGaps(exposure, wrap);
            double[] le = OrbitPaths.Smooth(exposure.Select(e => Math.Log(e!.Value)).ToArray(), sigma, wrap);
            for (int i = 0; i < chain.Count; i++)
                chain[i].SetExposure(path, (float)Math.Exp(le[i]));
        }

        path.Panel = PathFile.PanelGhost;
        path.Ghost = new GhostSettings
        {
            MinEscape = g.MinEscape,
            RngSeed = spec.RngSeed,
            Label = g.Push is null ? $"{Axes()} to a median escape of {g.Escape} steps" : $"{Axes()} by {g.Push}",
        };
        log($"ghost: framed and exposed {n} frames{(chains.Count > 1 ? $" ({chains.Count} walks)" : "")}{(unframed > 0 ? $" ({unframed} with nothing in view borrow a neighbour's frame)" : "")}, {sw.Elapsed.TotalSeconds:F1}s in all");
    }

    /// <summary>One frame of one walk: a path frame (Mix null) or a tour cross-fade's mix.</summary>
    private sealed class Slot(int f, PathMix? mix)
    {
        public int F { get; } = f;
        public float[]? Seeds;
        public bool Found = true;

        public float[] Coeffs(PathFile p) => mix?.Coeffs ?? p.Frames[F].Coeffs;
        public float[] View(PathFile p) => mix?.View ?? p.Frames[F].View;

        public void Push(PathFile p, double[] dir, double push)
        {
            if (mix != null)
            {
                mix.Seeds = Seeds;
                mix.Coeffs = Pushed(mix.Coeffs, dir, push);
                mix.Push = (float)push;
                return;
            }
            PathFrame fr = p.Frames[F];
            fr.Seeds = Seeds;
            fr.Coeffs = Pushed(fr.Coeffs, dir, push);
            fr.Push = (float)push;
            fr.Score = Found ? 1f : 0f;
        }

        public void SetView(PathFile p, float[] view)
        {
            if (mix != null)
                mix.View = view;
            else
                p.Frames[F].View = view;
        }

        public void SetExposure(PathFile p, float e)
        {
            if (mix != null)
                mix.Exposure = e;
            else
                p.Frames[F].Exposure = e;
        }
    }

    private static double[] Doubles(float[] v) => v.Select(x => (double)x).ToArray();

    private static float[] Pushed(float[] c, double[] dir, double push) => c.Select((v, i) => (float)(v + push * dir[i])).ToArray();

    /// <summary>
    /// The ghost's frame: a coarse render over three times its seed area (widened and re-centred while the
    /// ghost reaches its edge: a ghost can be several times the size of its attractor); the box holding
    /// all but 0.4% of the density on each side, with a 15% margin. Null when (almost) nothing stays in view.
    /// </summary>
    public static OrbitView? Frame(OrbitDensityRenderer r, float[] coeffs, float[] seeds, GhostSampling s)
    {
        var wide = new OrbitView(seeds[0], seeds[1], seeds[2] * 3);
        for (int round = 0; ; round++)
        {
            var (box, edge) = Box(r, coeffs, seeds, s, wide);
            if (box is not { } b || !edge || round == 3)
                return box;
            wide = new OrbitView(b.Cx, b.Cy, Math.Max(wide.HalfHeight * 2, b.HalfHeight * 2));
        }
    }

    /// <summary>The density box in one measuring window, and whether it reaches the window's edge.</summary>
    private static (OrbitView? Box, bool Edge) Box(OrbitDensityRenderer r, float[] coeffs, float[] seeds, GhostSampling s, OrbitView wide)
    {
        r.AccumulateGhost(QuadraticMap.FromArray(coeffs), wide, GhostSettings.SeedBox(seeds, r.Aspect), s);
        uint[] d = r.ReadDensity();
        int w = r.Width, h = r.Height;
        var col = new double[w];
        var row = new double[h];
        double total = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double v = d[y * w + x];
                col[x] += v;
                row[y] += v;
                total += v;
            }
        if (total < 1000 * OrbitDensityRenderer.SplatScale)
            return (null, false);
        var (x0, y0, x1, y1) = wide.Rect(r.Aspect);
        var (ca, cb) = Quantiles(col, total, 0.004);
        var (ra, rb) = Quantiles(row, total, 0.004);
        double fx0 = x0 + ca * (x1 - x0) / w, fx1 = x0 + cb * (x1 - x0) / w;
        double fy0 = y0 + ra * (y1 - y0) / h, fy1 = y0 + rb * (y1 - y0) / h;
        double hh = Math.Max((fy1 - fy0) / 2, (fx1 - fx0) / 2 / r.Aspect) * 1.15;
        bool edge = ca < 0.02 * w || cb > 0.98 * w || ra < 0.02 * h || rb > 0.98 * h;
        return (hh > 0 ? new OrbitView((fx0 + fx1) / 2, (fy0 + fy1) / 2, hh) : null, edge);
    }

    /// <summary>Pixel positions (continuous) where the cumulative sum passes q and 1 - q of the total.</summary>
    private static (double Lo, double Hi) Quantiles(double[] sums, double total, double q)
    {
        double acc = 0, lo = 0, hi = sums.Length;
        bool haveLo = false;
        for (int i = 0; i < sums.Length; i++)
        {
            double next = acc + sums[i];
            if (!haveLo && next >= q * total)
            {
                lo = i + (sums[i] > 0 ? (q * total - acc) / sums[i] : 0);
                haveLo = true;
            }
            if (next >= (1 - q) * total)
            {
                hi = i + (sums[i] > 0 ? ((1 - q) * total - acc) / sums[i] : 1);
                break;
            }
            acc = next;
        }
        return (lo, hi);
    }

    private static double? Exposure(OrbitDensityRenderer r, float[] coeffs, float[] view, float[] seeds, GhostSampling s)
    {
        r.AccumulateGhost(QuadraticMap.FromArray(coeffs), OrbitOutput.View(view), GhostSettings.SeedBox(seeds, r.Aspect), s);
        double e = r.MeasureExposure();
        return double.IsNaN(e) ? null : e;
    }
}
