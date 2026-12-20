using TotalFractal.Cli.Output;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Paths;

/// <summary>
/// Trajectories for the orbit (point-cloud) view. Strange attractors of this map are islands: a straight
/// line between two of them stays chaotic only ~15% of the way, and circles around one stay chaotic only for
/// small radii (median 0.04 coefficient units). So paths move locally around an attractor and switch
/// between attractors with cross-dissolves:
///   walk - a momentum random walk that turns away from escape, periodic windows and collapsed shapes;
///   loop - a seamless circle in a random 2-plane, as large as stays usable;
///   tour - one walk per keyframe attractor, joined by cross-dissolves.
/// </summary>
public static class OrbitPaths
{
    private const int SubSteps = 3;        // walk in thirds of a frame step: finer turning, smoothed afterwards
    /// <summary>Frame rate the walk's sub-steps are laid out for; other rates sample the same path (see Walk).</summary>
    public const double WalkFps = 30;
    private const int SmoothSigma = 9;     // Gaussian over sub-steps (3 frames) to remove the turning kinks
    private const int MaxTurnTries = 80;
    private const int MaxDeadEnds = 200;

    public sealed record WalkResult(List<double[]> Frames, double Length, double Displacement, int Turns, int DeadEnds);

    /// <summary>Direction <paramref name="d"/> with only the listed coefficients kept, normalised.</summary>
    public static double[] InDims(double[] d, int[] dims)
    {
        var x = new double[d.Length];
        foreach (int i in dims)
            x[i] = d[i];
        return x.All(v => v == 0) ? InDims(Enumerable.Range(0, d.Length).Select(i => dims.Contains(i) ? 1.0 : 0).ToArray(), dims) : Normalize(x);
    }

    /// <summary>A random unit direction in the coefficient space of maps with <paramref name="dims"/> coefficients.</summary>
    public static double[] RandomDirection(int dims, Random r)
    {
        var v = new double[dims];
        double n = 0;
        for (int i = 0; i < dims; i++)
        {
            v[i] = Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
            n += v[i] * v[i];
        }
        n = Math.Sqrt(n);
        for (int i = 0; i < dims; i++)
            v[i] /= n;
        return v;
    }

    public static double Distance(double[] a, double[] b)
    {
        double s = 0;
        for (int i = 0; i < a.Length; i++)
            s += (a[i] - b[i]) * (a[i] - b[i]);
        return Math.Sqrt(s);
    }

    /// <summary>What a path frame must be: a strange attractor with at least this fill and Lyapunov exponent.</summary>
    public sealed record FrameRule(double MinFill, double MinLyapunov)
    {
        public bool Accepts(AttractorStats s) => AttractorAnalysis.Usable(s, MinFill, MinLyapunov);
    }

    /// <summary>
    /// Default rule from the start attractor: at least half its fill (lower lets walks thin out into a few
    /// filament bands; never below 0.08, a thin curve) and half its Lyapunov exponent, capped at 0.05
    /// (weaker chaos sits at the edge of periodic windows, where the cloud breaks into clumps).
    /// </summary>
    public static FrameRule DefaultRule(AttractorStats start, double? minFill = null, double? minLyapunov = null)
        => new(minFill ?? Math.Max(0.08, 0.5 * start.Fill), minLyapunov ?? Math.Min(0.05, 0.5 * start.Lyapunov));

    /// <summary>
    /// Momentum random walk of <paramref name="frames"/> frames, <paramref name="step"/> coefficient units per
    /// frame. The heading drifts by <paramref name="jitter"/> per sub-step; when the next point would not be
    /// a usable attractor the walk tries increasingly different headings and keeps the first that works.
    /// </summary>
    /// <param name="stepAt">Step per frame for frame i (variable speed; null = always <paramref name="step"/>).
    /// The walk's shape is laid out in fixed sub-steps of the largest step, so slowing down travels the
    /// same path more slowly; a step of 0 stands still.</param>
    /// <param name="dims">Coefficient indices the walk moves in (null = all of them).</param>
    /// <param name="fps">The take's frame rate. Sub-steps are a third of a 30 fps frame's step at any rate
    /// (<see cref="WalkFps"/>), and every frame samples that one path at its own time, so a take walks the same
    /// way at 30 and at 60 fps (the heading drift and the random numbers come per sub-step).</param>
    public static WalkResult Walk(double[] start, int frames, double step, double jitter, FrameRule rule, double aspect, Random rnd,
                                  Func<int, double>? stepAt = null, int[]? dims = null, double fps = WalkFps)
    {
        bool Usable(double[] x) => rule.Accepts(AttractorAnalysis.Quick(x, aspect));
        if (!Usable(start))
            throw new CliException("The start coefficients are not a usable attractor (escape, cycle, or fill / Lyapunov exponent below --min-fill / --min-lyap).");
        double[] Dir() => dims is null ? RandomDirection(start.Length, rnd) : InDims(RandomDirection(start.Length, rnd), dims);

        double ds = step / SubSteps;
        int need = frames * SubSteps + 3 * SmoothSigma;
        double[]? pos = null; // sub-step position of every frame when the speed varies or the rate is not 30 fps
        if (stepAt != null || Math.Abs(fps - WalkFps) > 1e-9)
        {
            Func<int, double> at = stepAt ?? (_ => step);
            double maxStep = Enumerable.Range(0, frames).Max(at);
            if (maxStep <= 0)
                return new WalkResult(Enumerable.Range(0, frames).Select(_ => (double[])start.Clone()).ToList(), 0, 0, 0, 0);
            ds = maxStep * fps / WalkFps / SubSteps; // a third of the largest step a 30 fps frame would take
            pos = new double[frames];
            for (int f = 1; f < frames; f++)
                pos[f] = pos[f - 1] + (at(f - 1) + at(f)) / 2 / ds;
            need = (int)Math.Ceiling(pos[^1]) + 2 + 3 * SmoothSigma;
        }

        double[] c = start, d = Dir();
        var pts = new List<double[]> { c };
        int turns = 0, deadEnds = 0;
        while (pts.Count < need)
        {
            d = Normalize(Add(d, Dir(), jitter));
            double[]? next = null;
            for (int t = 0; t < MaxTurnTries && next == null; t++)
            {
                double[] dd = t == 0 ? d : Normalize(Add(d, Dir(), 0.25 + 0.04 * t));
                double[] cn = Add(c, dd, ds);
                if (Usable(cn))
                {
                    next = cn;
                    if (t > 0)
                    {
                        turns++;
                        d = dd;
                    }
                }
            }
            if (next == null)
            {
                if (++deadEnds > MaxDeadEnds)
                    throw new CliException($"The walk got stuck after {pts.Count / SubSteps} frames; try another --seed or a smaller --step.");
                d = Dir();
                continue;
            }
            c = next;
            pts.Add(c);
        }

        var result = new List<double[]>(frames);
        for (int f = 0; f < frames; f++)
        {
            int i = pos is null ? f * SubSteps : (int)Math.Floor(pos[f]);
            double frac = pos is null ? 0 : pos[f] - i;
            var acc = new double[start.Length];
            double ws = 0;
            for (int k = -3 * SmoothSigma; k <= 3 * SmoothSigma + (pos is null ? 0 : 1); k++)
            {
                int j = Math.Clamp(i + k, 0, pts.Count - 1);
                double g = pos is null ? Math.Exp(-k * k / (2.0 * SmoothSigma * SmoothSigma))
                    : Math.Exp(-(k - frac) * (k - frac) / (2.0 * SmoothSigma * SmoothSigma));
                for (int q = 0; q < acc.Length; q++)
                    acc[q] += g * pts[j][q];
                ws += g;
            }
            result.Add(acc.Select(v => v / ws).ToArray());
        }
        double length = 0;
        for (int i = 1; i < result.Count; i++)
            length += Distance(result[i], result[i - 1]);
        return new WalkResult(result, length, Distance(result[^1], result[0]), turns, deadEnds);
    }

    /// <summary>
    /// The largest circle around <paramref name="c"/> (best of <paramref name="planes"/> random 2-planes) whose
    /// 60 samples are all usable; radius 0 when none is.
    /// </summary>
    public static (double radius, double[] u, double[] v) BestLoop(double[] c, int planes, FrameRule rule, double aspect, Random rnd,
                                                                    int[]? dims = null)
    {
        (double r, double[] u, double[] v) best = (0, new double[c.Length], new double[c.Length]);
        for (int p = 0; p < planes; p++)
        {
            double[] u = RandomDirection(c.Length, rnd), v = RandomDirection(c.Length, rnd);
            if (dims != null)
            {
                u = InDims(u, dims);
                v = InDims(v, dims);
            }
            double dot = u.Zip(v, (x, y) => x * y).Sum();
            v = Normalize(Add(v, u, -dot));
            double r = 0;
            for (double rr = 0.01; rr <= 0.8; rr += 0.01)
            {
                if (!LoopUsable(c, u, v, rr, 60, rule, aspect))
                    break;
                r = rr;
            }
            if (r > best.r)
                best = (r, u, v);
        }
        return best;
    }

    public static bool LoopUsable(double[] c, double[] u, double[] v, double r, int samples, FrameRule rule, double aspect)
        => Enumerable.Range(0, samples).AsParallel().All(k =>
            rule.Accepts(AttractorAnalysis.Quick(OnCircle(c, u, v, r, 2 * Math.PI * k / samples), aspect)));

    public static double[] OnCircle(double[] c, double[] u, double[] v, double r, double theta)
    {
        var x = new double[c.Length];
        double cs = Math.Cos(theta), sn = Math.Sin(theta);
        for (int i = 0; i < x.Length; i++)
            x[i] = c[i] + r * (u[i] * cs + v[i] * sn);
        return x;
    }

    /// <summary>
    /// Per-frame camera and exposure for a coefficient sequence. Each frame is framed from one long orbit
    /// and exposed from a small render; both are median-filtered and Gaussian-smoothed over
    /// <paramref name="camSmooth"/> seconds so the camera glides and the brightness does not pump.
    /// </summary>
    public static List<PathFrame> Finish(List<double[]> coeffs, double fps, bool loop, double aspect, double camSmooth,
                                         FrameRule rule, OrbitSettings os, out int unusable, CameraTrack? camera = null, int frameOffset = 0)
    {
        int n = coeffs.Count;
        var stats = coeffs.AsParallel().AsOrdered().Select(c => AttractorAnalysis.Analyze(c, aspect, 1000, 20000, false, 6000)).ToArray();
        unusable = stats.Count(s => !rule.Accepts(s));
        var frames = stats.Select(s => s.Bounded && s.Frame.HalfHeight > 0 ? (OrbitView?)s.Frame : null).ToArray();
        FillGaps(frames, loop);

        double sigma = Math.Max(0.0, camSmooth * fps);
        double[] cx = Smooth(frames.Select(f => f!.Value.Cx).ToArray(), sigma, loop);
        double[] cy = Smooth(frames.Select(f => f!.Value.Cy).ToArray(), sigma, loop);
        double[] lh = Smooth(frames.Select(f => Math.Log(f!.Value.HalfHeight)).ToArray(), sigma, loop);
        var views = new OrbitView[n];
        for (int i = 0; i < n; i++)
        {
            var v = new CamView(cx[i], cy[i], Math.Exp(lh[i]));
            if (camera != null)
                v = camera.Evaluate(frameOffset + i, v);
            views[i] = new OrbitView(v.Cx, v.Cy, v.Hh);
        }

        // Exposure from a 320-wide render with the path's own transient/plotted (normalised per mean point
        // per pixel, so it carries over to any output size and point budget) - in the auto frame, or in the
        // final view when a camera track moves away from it (zooming in spreads the points thinner).
        int ew = 320, eh = Math.Max(16, (int)Math.Round(ew / aspect));
        var exposure = new double?[n];
        using (var r = new OrbitDensityRenderer(ew, eh))
        {
            var s = new OrbitSampling { Seeds = 20_000, Transient = os.Transient, Plotted = os.Plotted, RngSeed = os.RngSeed };
            for (int i = 0; i < n; i++)
            {
                r.Accumulate(OrbitOutput.Map(coeffs[i]), camera == null ? frames[i]!.Value : views[i], s);
                double e = r.MeasureExposure();
                exposure[i] = double.IsNaN(e) ? null : e;
            }
        }
        FillGaps(exposure, loop);
        double[] le = Smooth(exposure.Select(e => Math.Log(e!.Value)).ToArray(), sigma, loop);

        var result = new List<PathFrame>(n);
        for (int i = 0; i < n; i++)
            result.Add(new PathFrame
            {
                U = i,
                Coeffs = coeffs[i].Select(v => (float)v).ToArray(),
                View = new[] { (float)views[i].Cx, (float)views[i].Cy, (float)views[i].HalfHeight },
                Exposure = (float)Math.Exp(le[i]),
                Lyapunov = double.IsFinite(stats[i].Lyapunov) ? (float)stats[i].Lyapunov : null,
                Fill = (float)stats[i].Fill,
                Score = rule.Accepts(stats[i]) ? 1f : 0f,
            });
        return result;
    }

    /// <summary>Frames without a value (escaped orbits) borrow the nearest frame's.</summary>
    public static void FillGaps<T>(T?[] v, bool loop) where T : struct
    {
        int n = v.Length;
        if (v.All(x => x is null))
            throw new CliException("No frame of this path has a bounded orbit.");
        var src = (T?[])v.Clone();
        for (int i = 0; i < n; i++)
        {
            if (src[i] != null)
                continue;
            for (int k = 1; k < n; k++)
            {
                int a = loop ? Mod(i - k, n) : i - k, b = loop ? Mod(i + k, n) : i + k;
                if (a >= 0 && a < n && src[a] != null) { v[i] = src[a]; break; }
                if (b >= 0 && b < n && src[b] != null) { v[i] = src[b]; break; }
            }
        }
    }

    /// <summary>Median filter (radius sigma, removes outliers) followed by a Gaussian (sigma), wrapping for loops.</summary>
    public static double[] Smooth(double[] x, double sigma, bool wrap)
    {
        int n = x.Length;
        if (sigma < 0.5 || n < 3)
            return (double[])x.Clone();
        int mr = (int)Math.Ceiling(sigma), r = (int)Math.Ceiling(3 * sigma);
        int At(int i) => wrap ? Mod(i, n) : Math.Clamp(i, 0, n - 1);
        var med = new double[n];
        var w = new double[2 * mr + 1];
        for (int i = 0; i < n; i++)
        {
            for (int k = -mr; k <= mr; k++)
                w[k + mr] = x[At(i + k)];
            Array.Sort(w);
            med[i] = w[mr];
        }
        var y = new double[n];
        for (int i = 0; i < n; i++)
        {
            double s = 0, ws = 0;
            for (int k = -r; k <= r; k++)
            {
                double g = Math.Exp(-k * k / (2 * sigma * sigma));
                s += g * med[At(i + k)];
                ws += g;
            }
            y[i] = s / ws;
        }
        return y;
    }

    private static double[] Add(double[] x, double[] y, double k)
    {
        var r = new double[x.Length];
        for (int i = 0; i < x.Length; i++)
            r[i] = x[i] + k * y[i];
        return r;
    }

    private static double[] Normalize(double[] v)
    {
        double n = Math.Sqrt(v.Sum(t => t * t));
        return v.Select(t => t / n).ToArray();
    }

    private static int Mod(int x, int n) => ((x % n) + n) % n;
}
