using System.Reflection;
using OpenTK.Mathematics;
using TotalFractal.Cli.Modes;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Model;

namespace TotalFractal.Cli.Recipes;

public sealed record BakeResult(BakeSpec Spec, PathFile Path, List<DenseSample>? Dense);

/// <summary>
/// Turns a resolved recipe into a bake (per-frame coefficients, camera and exposure), with the same
/// builders the 'path' command uses: the escape keyframe spline (repair, pacing, auto camera) and the
/// orbit walk / loop / tour. The look settings of the recipe are stored too, so 'frames' can render a
/// bake on its own.
/// </summary>
public static class Baker
{
    public static BakeResult Bake(BakeSpec spec, TakeRecipe recipe, Action<string> log)
    {
        ViewMode mode = ViewModes.Get(spec.Mode);
        BakeResult b = mode.Motions.Bake(spec, log);
        b.Path.Panel = mode.Name;
        mode.ApplyLook(b.Path, recipe, 64f);
        return b;
    }

    /// <summary>Write the bake and the mode's diagnostics (thumbnail strip, dense samples) next to it.</summary>
    public static void Save(BakeResult b, string outPath, Action<string> log)
    {
        b.Path.Save(outPath);
        IReadOnlyList<string> written = ViewModes.Get(b.Spec.Mode).WriteDiagnostics(b, OutputStem(outPath));
        log($"wrote {string.Join(", ", written.Prepend(outPath))}");
    }

    /// <summary>"dir/x.bake.json" or "dir/x.json" -> "dir/x".</summary>
    public static string OutputStem(string outPath)
    {
        string full = Path.GetFullPath(outPath);
        string name = Path.GetFileName(full);
        foreach (string ext in new[] { ".bake.json", ".json" })
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                name = name[..^ext.Length];
                break;
            }
        return Path.Combine(Path.GetDirectoryName(full) ?? ".", name);
    }

    public static BakeSource Source(string recipe, BakeSpec spec) => new()
    {
        Recipe = recipe,
        Hash = spec.Hash(),
        Tool = ToolVersion(),
        Baked = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
    };

    /// <summary>"tfractal 1.0.0+abcdef123456" (the SDK embeds the git commit in the informational version).</summary>
    public static string ToolVersion()
    {
        string v = typeof(Baker).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
        int plus = v.IndexOf('+');
        if (plus >= 0 && v.Length > plus + 13)
            v = v[..(plus + 13)];
        return "tfractal " + v;
    }

    private static List<(string id, PolyMap map)> Maps(BakeSpec spec)
        => spec.Keys.Select(k => (k.Id, PolyMap.FromArray(k.Coeffs.Select(v => (float)v).ToArray()))).ToList();

    /// <param name="camera">false: auto-framed views only (a mode that frames its own camera space ignores the recipe camera here).</param>
    internal static BakeResult BakeEscape(BakeSpec spec, Action<string> log, bool camera = true)
    {
        CameraPlan plan = camera ? spec.CameraPlan() : new CameraPlan();
        using var scorer = new Scorer(spec.Aspect, maxIterations: spec.ScoreMaxIter);
        if (spec.Curve is { } curve)
            return EscapeCurve(spec, curve, scorer, plan, log);
        if (spec.Morph is { } morph)
            return new BakeResult(spec, EscapeMorph(spec, morph, scorer, plan, log), null);
        var keys = Maps(spec);
        log("keyframes: " + string.Join(" ", keys.Select(x => x.id)));
        if (spec.Motion == "static")
            return new BakeResult(spec, EscapeStatic(spec, keys[0], scorer, plan, log), null);

        var o = new PathOptions
        {
            Frames = spec.Frames,
            Fps = spec.Fps,
            Loop = spec.Closed,
            Dead = (float)spec.Dead,
            RepairPasses = spec.RepairPasses,
            Pace = (float)spec.Pace,
            CameraSmoothSeconds = (float)spec.CamSmooth,
            Seed = spec.Seed,
            Alpha = spec.Alpha,
            Linear = spec.Spline == "linear",
            PinFrames = spec.Keys.Any(k => k.T != null) ? spec.Keys.Select(k => k.T is { } t ? spec.FrameOf(t) : double.NaN).ToArray() : null,
            Camera = plan.IsIdentity ? null : plan,
            HoldFrames = spec.Keys.Any(k => k.Hold != null) ? spec.Keys.Select(k => (k.Hold ?? 0) * spec.Fps).ToArray() : null,
            Eases = spec.Keys.Any(k => k.Ease != null) ? spec.Keys.Select(k => k.Ease).ToArray() : null,
            EaseFrames = (spec.EaseTime ?? 1) * spec.Fps,
            Dims = spec.Dims,
        };
        var (path, dense) = new PathBuilder(scorer, o, log).Build(keys);
        return new BakeResult(spec, path, dense);
    }

    /// <summary>
    /// A shape in two coefficients, sampled into a spline (no waypoint repair: the path must stay on the
    /// shape) and paced by visual change like keyframes.
    /// </summary>
    private static BakeResult EscapeCurve(BakeSpec spec, ResolvedCurve curve, Scorer scorer, CameraPlan plan, Action<string> log)
    {
        int[] dims = spec.CurveDims;
        bool closed = curve.Closed;
        int n = Math.Max(4, (int)Math.Round(curve.Samples * Math.Abs(curve.Turns)));
        var keys = Enumerable.Range(0, closed ? n : n + 1).Select(i =>
            ($"s{i + 1}", PolyMap.FromArray(curve.Coeffs(dims, curve.Theta((double)i / n)).Select(v => (float)v).ToArray()))).ToList();
        log($"curve: {curve.Describe(dims)}, {keys.Count} spline points{(closed ? ", seamless loop" : "")}");
        var o = new PathOptions
        {
            Frames = spec.Frames,
            Fps = spec.Fps,
            Loop = closed,
            Dead = (float)spec.Dead,
            RepairPasses = 0,
            Pace = (float)spec.Pace,
            CameraSmoothSeconds = (float)spec.CamSmooth,
            Seed = spec.Seed,
            Alpha = spec.Alpha,
            Camera = plan.IsIdentity ? null : plan,
            DensePerSegment = Math.Clamp(1536 / keys.Count, 16, 96),
        };
        var (path, dense) = new PathBuilder(scorer, o, log).Build(keys);
        return new BakeResult(spec, path, dense);
    }

    private static PathFile EscapeStatic(BakeSpec spec, (string id, PolyMap map) key, Scorer scorer, CameraPlan plan, Action<string> log)
    {
        ScoredView auto = scorer.Evaluate(new[] { key.map })[0];
        CameraTrack track = plan.Build(new[] { 0.0 });
        float[] c = key.map.ToArray();
        var path = new PathFile
        {
            Fps = spec.Fps,
            Aspect = spec.Aspect,
            Keyframes = new() { new PathKeyframe { Id = key.id, Coeffs = c, Frame = 0 } },
            ControlPoints = new() { c },
        };
        var views = new List<(Vector2, float)>(spec.Frames);
        for (int f = 0; f < spec.Frames; f++)
        {
            CamView v = track.Evaluate(f, new CamView(auto.Center.X, auto.Center.Y, auto.HalfHeight));
            path.Frames.Add(new PathFrame { U = 0, Coeffs = (float[])c.Clone(), View = new[] { (float)v.Cx, (float)v.Cy, (float)v.Hh } });
            views.Add((new Vector2((float)v.Cx, (float)v.Cy), (float)v.Hh));
        }
        var inView = scorer.EvaluateInViews(path.Frames.Select(_ => key.map).ToList(), views);
        for (int f = 0; f < spec.Frames; f++)
            path.Frames[f].Score = (float)Math.Round(inView[f].metrics.Score, 3);
        log($"static: {spec.Frames} frames of {key.id}, score {auto.Score:F2} auto-framed");
        return path;
    }

    /// <summary>
    /// A morph, exact at every frame. Auto views come from the scorer at up to 240 frames, filled in between
    /// and smoothed like a keyframe path's camera (running median, then Gaussian); the recipe camera goes on
    /// top, and every frame is scored in its view.
    /// </summary>
    private static PathFile EscapeMorph(BakeSpec spec, ResolvedMorph morph, Scorer scorer, CameraPlan plan, Action<string> log)
    {
        int frames = spec.Frames;
        List<float[]> coeffs = morph.Coeffs(frames, spec.Fps).Select(c => c.Select(v => (float)v).ToArray()).ToList();
        var maps = coeffs.Select(PolyMap.FromArray).ToList();
        int stride = Math.Max(1, (int)Math.Ceiling((frames - 1) / 240.0));
        var at = Enumerable.Range(0, (frames - 1) / stride + 1).Select(i => i * stride).ToList();
        if (at[^1] != frames - 1)
            at.Add(frames - 1);
        ScoredView[] auto = scorer.Evaluate(at.Select(f => maps[f]).ToList());
        double[] cx = new double[frames], cy = new double[frames], lh = new double[frames];
        for (int k = 0; k < at.Count; k++)
        {
            int f0 = at[k], f1 = k + 1 < at.Count ? at[k + 1] : f0;
            for (int f = f0; f <= f1; f++)
            {
                double w = f1 == f0 ? 0 : (f - f0) / (double)(f1 - f0);
                ScoredView a = auto[k], b = auto[Math.Min(k + 1, at.Count - 1)];
                cx[f] = a.Center.X + w * (b.Center.X - a.Center.X);
                cy[f] = a.Center.Y + w * (b.Center.Y - a.Center.Y);
                lh[f] = Math.Log(a.HalfHeight) + w * (Math.Log(b.HalfHeight) - Math.Log(a.HalfHeight));
            }
        }
        double sigma = Math.Max(0, spec.CamSmooth * spec.Fps);
        int radius = (int)Math.Ceiling(sigma);
        cx = PathBuilder.Gaussian(PathBuilder.RunningMedian(cx, radius, false), sigma, false);
        cy = PathBuilder.Gaussian(PathBuilder.RunningMedian(cy, radius, false), sigma, false);
        lh = PathBuilder.Gaussian(PathBuilder.RunningMedian(lh, radius, false), sigma, false);

        CameraTrack track = plan.Build(new[] { 0.0 });
        var path = new PathFile
        {
            Fps = spec.Fps,
            Aspect = spec.Aspect,
            Keyframes = new() { new PathKeyframe { Id = spec.Keys[0].Id, Coeffs = coeffs[0], Frame = 0 } },
        };
        var views = new List<(Vector2, float)>(frames);
        for (int f = 0; f < frames; f++)
        {
            CamView v = track.Evaluate(f, new CamView(cx[f], cy[f], Math.Exp(lh[f])));
            path.Frames.Add(new PathFrame { U = f, Coeffs = coeffs[f], View = new[] { (float)v.Cx, (float)v.Cy, (float)v.Hh } });
            views.Add((new Vector2((float)v.Cx, (float)v.Cy), (float)v.Hh));
        }
        var inView = scorer.EvaluateInViews(maps, views);
        for (int f = 0; f < frames; f++)
            path.Frames[f].Score = (float)Math.Round(inView[f].metrics.Score, 3);
        log($"morph: {morph.Describe()}; {frames} frames, score min {path.Frames.Min(fr => fr.Score):F2}, mean {path.Frames.Average(fr => fr.Score):F2}");
        return path;
    }

    private static AttractorStats StartStats(double[] c, double aspect, string id)
    {
        AttractorStats s = AttractorAnalysis.Quick(c, aspect);
        if (!s.Chaotic)
            throw new CliException($"{id}: {OrbitOutput.Describe(s)} - not a strange attractor to start from.");
        return s;
    }

    /// <param name="camera">false: auto-framed views only (a mode that frames its own camera space ignores the recipe camera here).</param>
    internal static BakeResult BakeOrbits(BakeSpec spec, Action<string> log, bool camera = true)
    {
        double aspect = spec.Aspect, fps = spec.Fps;
        int frames = spec.Frames;
        double step = spec.Speed.At(0) / fps;
        Func<int, double>? StepAt(int offset) => spec.Speed.IsConstant ? null : f => spec.Speed.At((offset + f) / fps) / fps;
        var os = new OrbitSettings { Transient = spec.Transient, Plotted = spec.Plotted, RngSeed = spec.RngSeed };
        CameraPlan plan = camera ? spec.CameraPlan() : new CameraPlan();
        if (spec.Motion is not ("static" or "curve"))
            log($"{spec.Motion}: " + string.Join(" ", spec.Keys.Select(k => k.Id)));
        if (spec.Curve is { } curve)
            return OrbitCurve(spec, curve, os, plan, log);

        var path = new PathFile
        {
            Fps = fps,
            Aspect = (float)aspect,
            Panel = PathFile.PanelOrbits,
            Keyframes = spec.Keys.Select(k => new PathKeyframe { Id = k.Id, Coeffs = k.Coeffs.Select(v => (float)v).ToArray(), Frame = 0 }).ToList(),
        };

        int unusable;
        CameraTrack? Track(IReadOnlyList<double> keyFrames) => plan.IsIdentity ? null : plan.Build(keyFrames);
        double[] c0 = spec.Keys[0].Coeffs;
        switch (spec.Motion)
        {
            case "walk":
            {
                var rule = OrbitPaths.DefaultRule(StartStats(c0, aspect, spec.Keys[0].Id), spec.MinFill, spec.MinLyapunov);
                var walk = OrbitPaths.Walk(c0, frames, step, spec.Jitter, rule, aspect, new Random(spec.Seed), StepAt(0), spec.Dims, fps);
                log($"walk: {frames} frames, length {walk.Length:F2}, net displacement {walk.Displacement:F2} " +
                    $"(coefficient units), {walk.Turns} turns away from the edge, {walk.DeadEnds} dead ends");
                path.Frames = OrbitPaths.Finish(walk.Frames, fps, false, aspect, spec.CamSmooth, rule, os, out unusable, Track(new[] { 0.0 }));
                break;
            }
            case "loop":
            {
                var rule = OrbitPaths.DefaultRule(StartStats(c0, aspect, spec.Keys[0].Id), spec.MinFill, spec.MinLyapunov);
                var (r, u, v) = OrbitPaths.BestLoop(c0, spec.Planes, rule, aspect, new Random(spec.Seed), spec.Dims);
                r *= spec.Scale;
                while (r > 0.005 && !OrbitPaths.LoopUsable(c0, u, v, r, 600, rule, aspect))
                    r *= 0.9;
                if (r <= 0.005)
                    throw new CliException("No usable loop around this attractor (it sits right next to a periodic window or escape); try a walk or another seed.");
                log($"loop: radius {r:F3} (coefficient units, best of {spec.Planes} planes, checked at 600 points)");
                var coeffs = Enumerable.Range(0, frames).Select(f => OrbitPaths.OnCircle(c0, u, v, r, 2 * Math.PI * f / frames)).ToList();
                path.Loop = true;
                path.Frames = OrbitPaths.Finish(coeffs, fps, true, aspect, spec.CamSmooth, rule, os, out unusable, Track(new[] { 0.0 }));
                break;
            }
            case "static":
            {
                AttractorStats st = AttractorAnalysis.Quick(c0, aspect);
                log($"static: {spec.Keys[0].Id} - {OrbitOutput.Describe(st)}");
                var rule = OrbitPaths.DefaultRule(st);
                var coeffs = Enumerable.Range(0, frames).Select(_ => (double[])c0.Clone()).ToList();
                path.Frames = OrbitPaths.Finish(coeffs, fps, false, aspect, spec.CamSmooth, rule, os, out unusable, Track(new[] { 0.0 }));
                break;
            }
            default:
                path.Frames = Tour(spec, step, os, plan, path, log, out unusable);
                break;
        }
        log(unusable == 0
            ? "every frame has a usable attractor"
            : $"{unusable} of {path.Frames.Count} frames are not usable by the orbit test (most still render fine; rendering dissolves over any that pop)");
        return new BakeResult(spec, path, null);
    }

    /// <summary>
    /// Curves and static views without a usable test: a shape in two coefficients evaluated exactly at every
    /// frame (uniform in angle), or one map held. Views are left to the mode (placeholders here).
    /// </summary>
    internal static BakeResult BakeExact(BakeSpec spec, Action<string> log)
    {
        int frames = spec.Frames;
        bool closed = false;
        List<double[]> coeffs;
        string first;
        if (spec.Curve is { } curve)
        {
            int[] dims = spec.CurveDims;
            closed = curve.Closed;
            coeffs = Enumerable.Range(0, frames).Select(f => curve.Coeffs(dims, curve.Theta(f / (closed ? (double)frames : frames - 1)))).ToList();
            first = "curve start";
            log($"curve: {curve.Describe(dims)}{(closed ? ", seamless loop" : "")}, exact at every frame");
        }
        else if (spec.Morph is { } morph)
        {
            coeffs = morph.Coeffs(frames, spec.Fps);
            first = spec.Keys[0].Id;
            log($"morph: {morph.Describe()}, exact at every frame");
        }
        else
        {
            coeffs = Enumerable.Range(0, frames).Select(_ => (double[])spec.Keys[0].Coeffs.Clone()).ToList();
            first = spec.Keys[0].Id;
            log($"static: {frames} frames of {first}");
        }
        var path = new PathFile
        {
            Fps = spec.Fps,
            Aspect = spec.Aspect,
            Loop = closed,
            Keyframes = new() { new PathKeyframe { Id = first, Coeffs = coeffs[0].Select(v => (float)v).ToArray(), Frame = 0 } },
            Frames = coeffs.Select((c, f) => new PathFrame { U = f, Coeffs = c.Select(v => (float)v).ToArray(), View = new[] { 0f, 0f, 1f } }).ToList(),
        };
        return new BakeResult(spec, path, null);
    }

    /// <summary>A shape in two coefficients, evaluated exactly at every frame (uniform in angle).</summary>
    private static BakeResult OrbitCurve(BakeSpec spec, ResolvedCurve curve, OrbitSettings os, CameraPlan plan, Action<string> log)
    {
        int[] dims = spec.CurveDims;
        bool closed = curve.Closed;
        int frames = spec.Frames;
        var coeffs = Enumerable.Range(0, frames).Select(f => curve.Coeffs(dims, curve.Theta(f / (closed ? (double)frames : frames - 1)))).ToList();
        AttractorStats st = AttractorAnalysis.Quick(coeffs[0], spec.Aspect);
        if (!st.Chaotic)
            throw new CliException($"curve: the shape's start point {OrbitOutput.Describe(st)} - not a strange attractor (move the shape, or its start angle).");
        var rule = OrbitPaths.DefaultRule(st, spec.MinFill, spec.MinLyapunov);
        log($"curve: {curve.Describe(dims)}{(closed ? ", seamless loop" : "")}");
        var path = new PathFile
        {
            Fps = spec.Fps,
            Aspect = spec.Aspect,
            Panel = PathFile.PanelOrbits,
            Loop = closed,
            Keyframes = new() { new PathKeyframe { Id = "curve start", Coeffs = coeffs[0].Select(v => (float)v).ToArray(), Frame = 0 } },
        };
        path.Frames = OrbitPaths.Finish(coeffs, spec.Fps, closed, spec.Aspect, spec.CamSmooth, rule, os, out int unusable,
                                        plan.IsIdentity ? null : plan.Build(new[] { 0.0 }));
        log(unusable == 0
            ? "every frame has a usable attractor"
            : $"{unusable} of {path.Frames.Count} frames are not usable by the orbit test (most still render fine; rendering dissolves over any that pop)");
        return new BakeResult(spec, path, null);
    }

    /// <summary>
    /// Segment start frame of every tour key: pinned keys at their time, the others evenly between
    /// pinned neighbours (without pins: i x (frames / keys), as the 'path' command always did).
    /// </summary>
    private static int[] TourStarts(BakeSpec spec)
    {
        int k = spec.Keys.Count;
        var starts = new int[k + 1];
        starts[k] = spec.Frames;
        var anchors = new List<int> { 0 };
        for (int i = 1; i < k; i++)
            if (spec.Keys[i].T is { } t)
            {
                starts[i] = (int)Math.Round(spec.FrameOf(t));
                anchors.Add(i);
            }
        anchors.Add(k);
        for (int a = 0; a < anchors.Count - 1; a++)
        {
            int ia = anchors[a], ib = anchors[a + 1], fa = starts[ia], fb = starts[ib];
            for (int i = ia + 1; i < ib; i++)
                starts[i] = fa + (i - ia) * ((fb - fa) / (ib - ia));
        }
        return starts;
    }

    /// <summary>
    /// One walk per key, laid end to end. The first xfade seconds of each segment after the first
    /// cross-dissolve from the previous walk (which runs on for those frames) into the new one.
    /// </summary>
    private static List<PathFrame> Tour(BakeSpec spec, double step, OrbitSettings os, CameraPlan plan, PathFile path,
                                        Action<string> log, out int unusable)
    {
        double aspect = spec.Aspect, fps = spec.Fps;
        int k = spec.Keys.Count, frames = spec.Frames;
        int[] starts = TourStarts(spec);
        var lens = Enumerable.Range(0, k).Select(i => starts[i + 1] - starts[i]).ToArray();
        int minSeg = lens.Min();
        if (minSeg < 4)
            throw new CliException($"{frames} frames are too few for {k} keys (or two pinned keys are too close).");
        int x = Math.Clamp((int)Math.Round(spec.Xfade * fps), 0, minSeg / 2);
        CameraTrack? track = plan.IsIdentity ? null : plan.Build(starts.Take(k).Select(s => (double)s).ToArray());
        for (int i = 0; i < k; i++)
            path.Keyframes[i].Frame = starts[i];

        var walks = new List<List<PathFrame>>();
        unusable = 0;
        for (int i = 0; i < k; i++)
        {
            double[] c = spec.Keys[i].Coeffs;
            var rule = OrbitPaths.DefaultRule(StartStats(c, aspect, spec.Keys[i].Id), spec.MinFill, spec.MinLyapunov);
            int len = lens[i] + (i < k - 1 ? x : 0);
            var walk = OrbitPaths.Walk(c, len, step, spec.Jitter, rule, aspect, new Random(spec.Seed + 7919 * i),
                spec.Speed.IsConstant ? null : f => spec.Speed.At((starts[i] + f) / fps) / fps, spec.Dims, fps);
            log($"  {spec.Keys[i].Id}: {len} frames, length {walk.Length:F2}, {walk.Turns} turns");
            walks.Add(OrbitPaths.Finish(walk.Frames, fps, false, aspect, spec.CamSmooth, rule, os, out int bad, track, starts[i]));
            unusable += bad;
        }

        var result = new List<PathFrame>(frames);
        for (int i = 0; i < k; i++)
            for (int j = 0; j < lens[i]; j++)
            {
                PathFrame f;
                if (i > 0 && j < x)
                {
                    f = walks[i - 1][lens[i - 1] + j];
                    PathFrame g = walks[i][j];
                    float t = (j + 0.5f) / x;
                    f.Mix = new PathMix { Coeffs = g.Coeffs, View = g.View, Exposure = g.Exposure, W = t * t * (3f - 2f * t) };
                }
                else
                    f = walks[i][j];
                f.U = i + (double)j / lens[i];
                result.Add(f);
            }
        log(spec.Keys.Any(q => q.T != null)
            ? $"tour: {k} segments of {string.Join(", ", lens.Select(l => $"{l / fps:F1}"))} s with {x}-frame cross-dissolves"
            : $"tour: {k} segments of ~{frames / k / fps:F1}s with {x}-frame cross-dissolves");
        return result;
    }
}
