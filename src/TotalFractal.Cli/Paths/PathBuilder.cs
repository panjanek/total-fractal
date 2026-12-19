using System.Globalization;
using OpenTK.Mathematics;
using TotalFractal.Cli.Search;
using TotalFractal.Model;

namespace TotalFractal.Cli.Paths;

public sealed class PathOptions
{
    public int Frames { get; set; } = 1800;
    public double Fps { get; set; } = 30;
    public bool Loop { get; set; }

    /// <summary>Score below which a point of the path counts as dead (boring).</summary>
    public float Dead { get; set; } = 0.2f;

    /// <summary>Waypoint-repair passes (0 = plain spline through the keyframes).</summary>
    public int RepairPasses { get; set; } = 6;

    /// <summary>Pacing: share of visual change vs. parameter distance in the time parametrisation.</summary>
    public float Pace { get; set; } = 0.75f;

    /// <summary>Camera smoothing (Gaussian sigma) in seconds.</summary>
    public float CameraSmoothSeconds { get; set; } = 0.5f;

    public int Seed { get; set; } = 1;

    /// <summary>Spline knot exponent (0.5 = centripetal) and straight segments instead of Catmull-Rom.</summary>
    public double Alpha { get; set; } = 0.5;
    public bool Linear { get; set; }

    /// <summary>Pinned frame position per keyframe (NaN = paced automatically); null = none pinned.</summary>
    public double[]? PinFrames { get; set; }

    /// <summary>Camera keys and zoom applied over the smoothed auto camera (null = auto camera only).</summary>
    public CameraPlan? Camera { get; set; }

    /// <summary>Hold per keyframe in frames (null = none).</summary>
    public double[]? HoldFrames { get; set; }

    /// <summary>Ease per keyframe: "in", "out", "inout" or null (null = none).</summary>
    public string?[]? Eases { get; set; }

    /// <summary>Length of an ease ramp in frames.</summary>
    public double EaseFrames { get; set; } = 30;

    /// <summary>Coefficient indices waypoints may move in (null = all 12).</summary>
    public int[]? Dims { get; set; }

    /// <summary>Dense samples per spline segment for pacing and the auto camera.</summary>
    public int DensePerSegment { get; set; } = 96;
}

/// <summary>Per-dense-sample diagnostics of a built path (written to *_dense.csv).</summary>
public sealed record DenseSample(double U, float Score, double Visual, double Param, Vector2 Center, float HalfHeight);

/// <summary>
/// Turns keyframes into a smooth, well-paced, well-framed frame sequence:
///  1. a centripetal Catmull-Rom spline through the keyframes (12-D);
///  2. repair: a straight spline between two good keyframes often crosses dead regions (~18% of the
///     path in experiments), so dead segments get a waypoint chosen from random candidates around the
///     midpoint whose sub-segments stay interesting (repeated up to RepairPasses times);
///  3. pacing: the image changes up to ~60x faster per unit of parameter distance in some places than
///     others, so time follows a blend of visual change and parameter distance;
///  4. camera: every dense sample is auto-framed; centre and log half-height are Gaussian-smoothed.
/// </summary>
public sealed class PathBuilder
{
    private const int ProbesPerSegment = 32;   // dead-segment detection resolution
    private const int WaypointCandidates = 48;

    private readonly Scorer _scorer;
    private readonly PathOptions _o;
    private readonly Action<string> _log;
    private readonly Random _rnd;
    private readonly int DensePerSegment;      // pacing / camera resolution

    public PathBuilder(Scorer scorer, PathOptions options, Action<string> log)
    {
        _scorer = scorer;
        _o = options;
        _log = log;
        _rnd = new Random(options.Seed);
        DensePerSegment = options.DensePerSegment;
    }

    public (PathFile path, List<DenseSample> dense) Build(IReadOnlyList<(string id, QuadraticMap map)> keys)
    {
        int minKeys = 2;
        if (keys.Count < minKeys)
            throw new CliException($"A path needs at least {minKeys} keyframes (got {keys.Count}).");

        var ctrl = keys.Select(k => k.map.ToArray()).ToList();
        var keyIdx = Enumerable.Range(0, keys.Count).ToList(); // where each keyframe sits among the control points

        // 1-2) Scan for dead stretches and repair them with waypoints.
        var scan = Scan(ctrl);
        _log($"spline through {keys.Count} keyframes: {scan.deadFrac:P1} of path dead (score < {_o.Dead}), mean score {scan.mean:F2}");
        for (int pass = 0; pass < _o.RepairPasses; pass++)
        {
            int inserted = 0;
            for (int s = scan.segMin.Length - 1; s >= 0; s--) // back to front: insertions don't shift earlier indices
            {
                if (scan.segMin[s] >= _o.Dead)
                    continue;
                float[] a = ctrl[s], b = ctrl[(s + 1) % ctrl.Count];
                var (wp, value) = FindWaypoint(a, b);
                if (wp != null && value > scan.segMin[s])
                {
                    ctrl.Insert(s + 1, wp);
                    for (int q = 0; q < keyIdx.Count; q++)
                        if (keyIdx[q] > s)
                            keyIdx[q]++;
                    inserted++;
                }
            }
            if (inserted == 0)
                break;
            float before = scan.deadFrac;
            scan = Scan(ctrl);
            _log($"repair pass {pass + 1}: +{inserted} waypoints -> {ctrl.Count} control points, {scan.deadFrac:P1} dead, mean score {scan.mean:F2}");
            if (scan.deadFrac > before - 0.005f && pass >= 1)
                break; // no longer improving
        }

        // 3) Dense samples: auto-framed views, visual change and parameter distance between neighbours.
        var spline = NewSpline(ctrl);
        int segs = spline.SegmentCount;
        int d = segs * DensePerSegment;
        var us = Enumerable.Range(0, d + 1).Select(i => segs * (double)i / d).ToArray();
        var pts = us.Select(u => spline.At(u)).ToList();
        ScoredView[] ev = _scorer.Evaluate(pts.Select(QuadraticMap.FromArray).ToList(), keepImages: true);

        var visual = new double[d + 1];
        var param = new double[d + 1];
        for (int i = 1; i <= d; i++)
        {
            visual[i] = visual[i - 1] + ImageDifference(ev[i - 1].Image!, ev[i].Image!);
            param[i] = param[i - 1] + Spline.Distance(pts[i - 1], pts[i]);
        }
        var arc = new double[d + 1];
        double pace = Math.Clamp(_o.Pace, 0f, 1f);
        for (int i = 0; i <= d; i++)
            arc[i] = pace * visual[i] / Math.Max(visual[d], 1e-12) + (1 - pace) * param[i] / Math.Max(param[d], 1e-12);

        // Frames at uniform steps of the blended arc length (a loop excludes the end = start frame),
        // piecewise between pinned keyframes: (frame position, arc) anchors.
        int frames = _o.Frames;
        double endF = _o.Loop ? frames : frames - 1;
        var keyArc = keyIdx.Select(ci => arc[ci * DensePerSegment]).ToArray();
        var anchors = new List<(double f, double arc)> { (0, 0) };
        if (_o.PinFrames != null)
            for (int k = 1; k < keys.Count; k++)
                if (!double.IsNaN(_o.PinFrames[k]) && (_o.Loop || k < keys.Count - 1))
                {
                    double pf = _o.PinFrames[k];
                    if (pf <= anchors[^1].f || pf >= endF)
                        throw new CliException($"keyframe {k + 1}: pinned time must be after the previous pinned key and before the end.");
                    anchors.Add((pf, keyArc[k]));
                }
        anchors.Add((endF, 1));
        double Linear(double f)
        {
            int a = 0;
            while (a < anchors.Count - 2 && anchors[a + 1].f <= f)
                a++;
            var (f0, a0) = anchors[a];
            var (f1, a1) = anchors[a + 1];
            return (f - f0) / (f1 - f0) * (a1 - a0) + a0;
        }
        Func<double, double> Target = Linear;
        var keyFrames = keyArc.Select((ka, k) => k == 0 ? 0.0 : (!_o.Loop && k == keys.Count - 1) ? endF : FrameAt(anchors, ka)).ToArray();
        double[]? departFrames = null;
        if (_o.HoldFrames?.Any(h => h > 0) == true || _o.Eases?.Any(e => e != null) == true)
        {
            // Holds or eased stops: a timeline of cruise stretches, ramps and holds between the same anchors.
            string?[] eases = _o.Eases ?? new string?[keys.Count];
            var tl = new KeyTimeline(keyArc, _o.Loop, endF, _o.PinFrames, _o.HoldFrames ?? new double[keys.Count],
                eases.Select(e => e is "in" or "inout").ToArray(), eases.Select(e => e is "out" or "inout").ToArray(), _o.EaseFrames);
            Target = tl.ArcAt;
            keyFrames = tl.Arrive;
            departFrames = tl.Depart;
        }

        var fu = new double[frames];
        var cx = new double[frames];
        var cy = new double[frames];
        var lh = new double[frames];
        int j = 1;
        for (int f = 0; f < frames; f++)
        {
            double target = Target(f);
            while (j < d && arc[j] < target)
                j++;
            double w = Math.Clamp((target - arc[j - 1]) / Math.Max(arc[j] - arc[j - 1], 1e-12), 0, 1);
            fu[f] = us[j - 1] + w * (us[j] - us[j - 1]);
            cx[f] = Mix(ev[j - 1].Center.X, ev[j].Center.X, w);
            cy[f] = Mix(ev[j - 1].Center.Y, ev[j].Center.Y, w);
            lh[f] = Mix(Math.Log(ev[j - 1].HalfHeight), Math.Log(ev[j].HalfHeight), w);
        }

        // 4) Smooth camera: a running median first rejects one-off framing outliers (the auto-framer
        //    occasionally zooms far out for a diffuse glow), then a Gaussian removes jitter. Log
        //    half-height keeps zoom speed perceptually even.
        double sigma = Math.Max(0, _o.CameraSmoothSeconds * _o.Fps);
        int medianRadius = (int)Math.Ceiling(sigma);
        cx = Gaussian(RunningMedian(cx, medianRadius, _o.Loop), sigma, _o.Loop);
        cy = Gaussian(RunningMedian(cy, medianRadius, _o.Loop), sigma, _o.Loop);
        lh = Gaussian(RunningMedian(lh, medianRadius, _o.Loop), sigma, _o.Loop);

        var file = new PathFile
        {
            Fps = _o.Fps,
            Loop = _o.Loop,
            Aspect = _scorer.Aspect,
            Keyframes = keys.Select((k, i) => new PathKeyframe { Id = k.id, Coeffs = k.map.ToArray(), Frame = Math.Round(keyFrames[i], 3) }).ToList(),
            ControlPoints = ctrl,
        };
        CameraTrack? track = _o.Camera is { IsIdentity: false } plan ? plan.Build(keyFrames, departFrames) : null;
        var maps = new List<QuadraticMap>(frames);
        var views = new List<(Vector2, float)>(frames);
        for (int f = 0; f < frames; f++)
        {
            float[] c = spline.At(fu[f]);
            float h = (float)Math.Exp(lh[f]), x = (float)cx[f], y = (float)cy[f];
            if (track != null)
            {
                CamView v = track.Evaluate(f, new CamView(cx[f], cy[f], Math.Exp(lh[f])));
                (x, y, h) = ((float)v.Cx, (float)v.Cy, (float)v.Hh);
            }
            file.Frames.Add(new PathFrame { U = Math.Round(fu[f], 6), Coeffs = c, View = new[] { x, y, h } });
            maps.Add(QuadraticMap.FromArray(c));
            views.Add((new Vector2(x, y), h));
        }

        // Diagnostics: score every frame in its actual (smoothed) camera view.
        var inView = _scorer.EvaluateInViews(maps, views);
        for (int f = 0; f < frames; f++)
            file.Frames[f].Score = (float)Math.Round(inView[f].metrics.Score, 3);
        float deadFrames = file.Frames.Count(fr => fr.Score < _o.Dead) / (float)frames;
        _log($"{frames} frames ({frames / _o.Fps:F1}s @ {_o.Fps} fps): {deadFrames:P1} below {_o.Dead} in the final camera, mean {file.Frames.Average(fr => fr.Score):F2}");

        double maxStep = 0, medianStep;
        var steps = Enumerable.Range(1, d).Select(i => visual[i] - visual[i - 1]).OrderBy(v => v).ToList();
        medianStep = steps[steps.Count / 2];
        maxStep = steps[^1];
        _log($"visual change per dense step: median {medianStep:F4}, max {maxStep:F4} ({maxStep / Math.Max(medianStep, 1e-9):F0}x) - pacing slows down where it is high");

        var dense = Enumerable.Range(0, d + 1)
            .Select(i => new DenseSample(us[i], ev[i].Score, visual[i], param[i], ev[i].Center, ev[i].HalfHeight)).ToList();
        return (file, dense);
    }

    private Spline NewSpline(List<float[]> ctrl) => new(ctrl, _o.Loop, _o.Alpha, _o.Linear);

    /// <summary>Frame position where the piecewise-linear frame-to-arc mapping reaches <paramref name="arc"/>.</summary>
    private static double FrameAt(List<(double f, double arc)> anchors, double arc)
    {
        for (int a = 0; a < anchors.Count - 1; a++)
            if (arc <= anchors[a + 1].arc || a == anchors.Count - 2)
            {
                var (f0, a0) = anchors[a];
                var (f1, a1) = anchors[a + 1];
                return a1 > a0 ? f0 + (arc - a0) / (a1 - a0) * (f1 - f0) : f0;
            }
        return anchors[^1].f;
    }

    /// <summary>Score the spline at ProbesPerSegment points per segment (auto-framed).</summary>
    private (float[] segMin, float deadFrac, float mean) Scan(List<float[]> ctrl)
    {
        var spline = NewSpline(ctrl);
        int segs = spline.SegmentCount;
        var maps = new List<QuadraticMap>(segs * ProbesPerSegment);
        for (int s = 0; s < segs; s++)
            for (int k = 0; k < ProbesPerSegment; k++)
                maps.Add(QuadraticMap.FromArray(spline.At(s + k / (double)ProbesPerSegment)));
        ScoredView[] ev = _scorer.Evaluate(maps);
        var segMin = new float[segs];
        for (int s = 0; s < segs; s++)
        {
            float m = float.MaxValue;
            for (int k = 0; k < ProbesPerSegment; k++)
                m = Math.Min(m, ev[s * ProbesPerSegment + k].Score);
            segMin[s] = m;
        }
        return (segMin, ev.Count(e => e.Score < _o.Dead) / (float)ev.Length, ev.Average(e => e.Score));
    }

    /// <summary>
    /// Random candidates around the midpoint of a..b at three distances (Gaussian offsets of about
    /// 0.15, 0.35 and 0.7 segment lengths - long hops between unlike keyframes need wide detours);
    /// pick the one whose straight sub-segments a->c->b score best (0.7 * min + 0.3 * mean).
    /// </summary>
    private (float[]? point, float minScore) FindWaypoint(float[] a, float[] b)
    {
        const int probe = 8;
        float len = Spline.Distance(a, b);
        float[] mid = Spline.Lerp(a, b, 0.5f);
        double[] scales = { 0.15, 0.35, 0.7 };
        var cands = new List<float[]>(WaypointCandidates);
        for (int c = 0; c < WaypointCandidates; c++)
        {
            double sd = scales[c % scales.Length] * len / Math.Sqrt(_o.Dims?.Length ?? a.Length);
            var p = new float[a.Length];
            for (int k = 0; k < p.Length; k++)
            {
                double g = Gauss() * sd;
                p[k] = mid[k] + (float)(_o.Dims is null || _o.Dims.Contains(k) ? g : 0);
            }
            cands.Add(p);
        }

        int per = 2 * probe - 1;
        var maps = new List<QuadraticMap>(cands.Count * per);
        foreach (float[] c in cands)
            for (int k = 1; k < 2 * probe; k++)
                maps.Add(QuadraticMap.FromArray(k < probe ? Spline.Lerp(a, c, k / (float)probe) : Spline.Lerp(c, b, (k - probe) / (float)probe)));
        ScoredView[] ev = _scorer.Evaluate(maps);

        int best = -1;
        float bestValue = float.MinValue, bestMin = 0f;
        for (int c = 0; c < cands.Count; c++)
        {
            float min = float.MaxValue, sum = 0f;
            for (int k = 0; k < per; k++)
            {
                float s = ev[c * per + k].Score;
                min = Math.Min(min, s);
                sum += s;
            }
            float value = 0.7f * min + 0.3f * sum / per;
            if (value > bestValue)
            {
                bestValue = value;
                bestMin = min;
                best = c;
            }
        }
        return best < 0 ? (null, 0f) : (cands[best], bestMin);
    }

    private double Gauss() => Math.Sqrt(-2 * Math.Log(1 - _rnd.NextDouble())) * Math.Cos(2 * Math.PI * _rnd.NextDouble());

    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    /// <summary>Mean absolute difference of display luminance (magma ramp value) between two images.</summary>
    private static double ImageDifference(float[] a, float[] b)
    {
        double s = 0;
        for (int i = 0; i < a.Length; i++)
            s += Math.Abs(Ramp(a[i]) - Ramp(b[i]));
        return s / a.Length;
    }

    private static float Ramp(float e) => e < 0f ? 0f : 1f - MathF.Exp(-0.12f * e);

    private static double[] RunningMedian(double[] x, int radius, bool wrap)
    {
        int n = x.Length;
        radius = Math.Min(radius, (n - 1) / 2);
        if (radius < 1)
            return x;
        var y = new double[n];
        var window = new double[2 * radius + 1];
        for (int i = 0; i < n; i++)
        {
            for (int k = -radius; k <= radius; k++)
                window[k + radius] = x[wrap ? ((i + k) % n + n) % n : Math.Clamp(i + k, 0, n - 1)];
            Array.Sort(window);
            y[i] = window[radius];
        }
        return y;
    }

    private static double[] Gaussian(double[] x, double sigma, bool wrap)
    {
        if (sigma < 0.5 || x.Length < 3)
            return x;
        int n = x.Length;
        int r = Math.Min((int)Math.Ceiling(3 * sigma), wrap ? n / 2 : n);
        var kernel = Enumerable.Range(-r, 2 * r + 1).Select(k => Math.Exp(-0.5 * k * k / (sigma * sigma))).ToArray();
        var y = new double[n];
        for (int i = 0; i < n; i++)
        {
            double s = 0, ws = 0;
            for (int k = -r; k <= r; k++)
            {
                int idx = wrap ? ((i + k) % n + n) % n : Math.Clamp(i + k, 0, n - 1);
                s += kernel[k + r] * x[idx];
                ws += kernel[k + r];
            }
            y[i] = s / ws;
        }
        return y;
    }

    public static void WriteDenseCsv(string path, IEnumerable<DenseSample> dense)
    {
        using var w = new StreamWriter(path);
        w.WriteLine("u,score,visual,param,cx,cy,hh");
        foreach (DenseSample s in dense)
            w.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F5},{3:F5},{4:G6},{5:G6},{6:G6}",
                s.U, s.Score, s.Visual, s.Param, s.Center.X, s.Center.Y, s.HalfHeight));
    }
}
