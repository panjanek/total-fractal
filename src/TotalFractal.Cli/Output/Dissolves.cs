using OpenTK.Mathematics;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Output;

/// <summary>One output frame: path state <see cref="A"/> blended towards state <see cref="B"/> by <see cref="W"/> (0 = plain A).</summary>
public readonly record struct FrameMix(int A, int B, float W);

/// <summary>
/// Cross-dissolves over bifurcation "flashes". When the path crosses a bifurcation the picture changes
/// discontinuously - e.g. an attracting cycle vanishes and a black set turns into a glowing slow-escape
/// blob from one frame to the next. No pacing can smooth a true discontinuity, so those frame steps are
/// found and replaced by a short dissolve between the states on either side of the jump.
///
/// Detection: every frame is evaluated at low resolution (raw escape counts on the GPU); a step that is
/// much larger than its neighbourhood is a candidate. Moderate candidates are bisected between the two
/// frames: a jump keeps most of its difference down to 1/8 of a frame step, while fast but continuous
/// motion splits evenly and fades away. Very large steps dissolve either way.
/// </summary>
public static class Dissolves
{
    private const int DetectWidth = 256;       // evaluated with one sample per pixel...
    private const int Pool = 4;                // ...then box-averaged 4x4: fine filaments alias and flicker,
                                               // flips change large areas, so compare coarse images
    private const float SpikeFactor = 3f;      // step vs. the local median step
    private const float MinStep = 0.03f;       // mean ramp difference; typical steps are ~0.01
    private const int BaselineRadius = 45;     // frames each side for the local median
    private const int BisectLevels = 3;        // 1/8 of a frame step
    private const float JumpRatio = 0.35f;     // share of the step still present after bisection
    private const float SureFactor = 5f;       // steps this far above the median dissolve even when continuous:
                                               // a crisis can be steep-but-smooth within one frame, still a flash

    public sealed record Jump(int Frame, float Step, float Baseline, float Kept);

    /// <summary>Find discontinuous steps between frame j and j+1 (and last -> first for loops).</summary>
    public static List<Jump> Detect(PathFile path, int maxIterations, out int candidates)
    {
        int n = path.Frames.Count;
        int h = Math.Max(4, (int)MathF.Round(DetectWidth / path.Aspect / Pool)) * Pool;
        using var ev = new EscapeBatchEvaluator(DetectWidth, h, maxIterations);

        var states = path.Frames.Select(f => State(f.Coeffs, f.View, path.Aspect)).ToList();
        float[][] img = Ramp(EvaluateChunked(ev, states));

        int steps = path.Loop ? n : n - 1;
        var step = new float[Math.Max(steps, 0)];
        for (int j = 0; j < steps; j++)
            step[j] = Diff(img[j], img[(j + 1) % n]);

        string? dump = Environment.GetEnvironmentVariable("TFRACTAL_DISSOLVE_CSV"); // tuning aid
        if (dump != null)
            File.WriteAllLines(dump, new[] { "frame,step,baseline" }.Concat(Enumerable.Range(0, steps).Select(j =>
                FormattableString.Invariant($"{j},{step[j]:F5},{LocalMedian(step, j, path.Loop):F5}"))));

        var cand = new List<(int j, float baseline)>();
        for (int j = 0; j < steps; j++)
        {
            float baseline = LocalMedian(step, j, path.Loop);
            if (step[j] > MinStep && step[j] > SpikeFactor * baseline)
                cand.Add((j, baseline));
        }
        candidates = cand.Count;
        if (cand.Count == 0)
            return new List<Jump>();

        // Level-synchronous bisection: one GPU batch per level for all candidates.
        var lo = new float[cand.Count];
        var hi = Enumerable.Repeat(1f, cand.Count).ToArray();
        var imgLo = cand.Select(c => img[c.j]).ToArray();
        var imgHi = cand.Select(c => img[(c.j + 1) % n]).ToArray();
        for (int level = 0; level < BisectLevels; level++)
        {
            var mids = new List<(QuadraticMap, Vector4)>(cand.Count);
            for (int i = 0; i < cand.Count; i++)
            {
                PathFrame a = path.Frames[cand[i].j], b = path.Frames[(cand[i].j + 1) % n];
                float t = 0.5f * (lo[i] + hi[i]);
                mids.Add(State(Lerp(a.Coeffs, b.Coeffs, t), Lerp(a.View, b.View, t), path.Aspect));
            }
            float[][] mid = Ramp(EvaluateChunked(ev, mids));
            for (int i = 0; i < cand.Count; i++)
            {
                float m = 0.5f * (lo[i] + hi[i]);
                if (Diff(imgLo[i], mid[i]) >= Diff(mid[i], imgHi[i]))
                {
                    hi[i] = m;
                    imgHi[i] = mid[i];
                }
                else
                {
                    lo[i] = m;
                    imgLo[i] = mid[i];
                }
            }
        }

        var jumps = new List<Jump>();
        for (int i = 0; i < cand.Count; i++)
        {
            float kept = Diff(imgLo[i], imgHi[i]) / step[cand[i].j];
            if (kept >= JumpRatio || step[cand[i].j] >= SureFactor * cand[i].baseline)
                jumps.Add(new Jump(cand[i].j, step[cand[i].j], cand[i].baseline, kept));
        }
        return jumps;
    }

    public const int RenderedDetectWidth = 192;

    public static int RenderedDetectHeight(float aspect) => Math.Max(4, (int)MathF.Round(RenderedDetectWidth / aspect / Pool)) * Pool;

    /// <summary>
    /// Flashes found in small renders made by the mode itself (gather modes without a cheaper test):
    /// every frame (blended with its mix) as pooled luminance, steps far above the local median.
    /// <paramref name="render"/> returns bottom-up BGRA of <paramref name="w"/> x <paramref name="h"/>.
    /// </summary>
    public static List<Jump> DetectRendered(PathFile path, int w, int h, Func<Modes.FrameState, byte[]> render, out int candidates)
    {
        int n = path.Frames.Count, pw = w / Pool, ph = h / Pool;
        float[] Pooled(Modes.FrameState s)
        {
            byte[] px = render(s);
            var pooled = new float[pw * ph];
            for (int y = 0; y < ph * Pool; y++)
                for (int x = 0; x < pw * Pool; x++)
                {
                    int i = (y * w + x) * 4;
                    pooled[(y / Pool) * pw + x / Pool] += (0.114f * px[i] + 0.587f * px[i + 1] + 0.299f * px[i + 2]) / 255f;
                }
            for (int i = 0; i < pooled.Length; i++)
                pooled[i] /= Pool * Pool;
            return pooled;
        }
        var img = new float[n][];
        for (int i = 0; i < n; i++)
        {
            PathFrame f = path.Frames[i];
            img[i] = Pooled(new Modes.FrameState(f.Coeffs, f.View, f.Exposure, f.Turn ?? 0f));
            if (f.Mix is { W: > 0f } m)
            {
                float[] b = Pooled(new Modes.FrameState(m.Coeffs, m.View, m.Exposure, f.Turn ?? 0f));
                for (int k = 0; k < b.Length; k++)
                    img[i][k] += m.W * (b[k] - img[i][k]);
            }
        }
        var jumps = Spikes(img, path.Loop, OrbitMinStep, OrbitSpikeFactor);
        candidates = jumps.Count;
        return jumps;
    }

    /// <summary>Steps between consecutive images far above their local median.</summary>
    private static List<Jump> Spikes(float[][] img, bool loop, float minStep, float factor)
    {
        int n = img.Length, steps = loop ? n : n - 1;
        var step = new float[Math.Max(steps, 0)];
        for (int j = 0; j < steps; j++)
            step[j] = Diff(img[j], img[(j + 1) % n]);
        string? dump = Environment.GetEnvironmentVariable("TFRACTAL_DISSOLVE_CSV");
        if (dump != null)
            File.WriteAllLines(dump, new[] { "frame,step,baseline" }.Concat(Enumerable.Range(0, steps).Select(j =>
                FormattableString.Invariant($"{j},{step[j]:F5},{LocalMedian(step, j, loop):F5}"))));
        var jumps = new List<Jump>();
        for (int j = 0; j < steps; j++)
        {
            float baseline = LocalMedian(step, j, loop);
            if (step[j] > minStep && step[j] > factor * baseline)
                jumps.Add(new Jump(j, step[j], baseline, 1f));
        }
        return jumps;
    }

    private const int OrbitDetectWidth = 192;
    private const float OrbitSpikeFactor = 4f;   // no bisection for orbit frames, so a stricter factor
    private const float OrbitMinStep = 0.02f;    // mean tone difference (0..1) of pooled density images

    /// <summary>
    /// Flashes in an orbit-view path: frames whose small density render (tone-mapped with the path's
    /// exposure, pooled 4x4) differs from the next far more than the local median step - an orbit that
    /// escapes for a frame, or a periodic window that collapses the cloud. Frames with a mix are compared
    /// as blended, so planned cross-dissolves are not flagged.
    /// </summary>
    public static List<Jump> DetectOrbits(PathFile path, OrbitSettings os, out int candidates)
    {
        int n = path.Frames.Count, w = OrbitDetectWidth;
        int h = Math.Max(4, (int)MathF.Round(w / path.Aspect / Pool)) * Pool;
        using var r = new OrbitDensityRenderer(w, h);
        var s = new OrbitSampling
        {
            Seeds = 40_000, Transient = os.Transient, Plotted = os.Plotted, RngSeed = os.RngSeed, HideCycles = os.HideCycles,
        };

        float[] Tone(float[] coeffs, float[] view, float? exposure)
        {
            r.Accumulate(QuadraticMap.FromArray(coeffs), OrbitOutput.View(view), s);
            uint[] c = r.ReadDensity();
            double q = exposure ?? OrbitDensityRenderer.Exposure(c, r.PlottedTotal);
            if (double.IsNaN(q))
                q = 20;
            double invMean = c.Length / (r.PlottedTotal * (double)OrbitDensityRenderer.SplatScale), k = os.Knee;
            double norm = 1.0 / Math.Log(1 + q / k);
            int pw = w / Pool, ph = h / Pool;
            var pooled = new float[pw * ph];
            for (int y = 0; y < ph * Pool; y++)
                for (int x = 0; x < pw * Pool; x++)
                {
                    double v = Math.Min(1.0, Math.Log(1 + c[y * w + x] * invMean / k) * norm);
                    pooled[(y / Pool) * pw + x / Pool] += (float)v;
                }
            for (int i = 0; i < pooled.Length; i++)
                pooled[i] /= Pool * Pool;
            return pooled;
        }

        var img = new float[n][];
        for (int i = 0; i < n; i++)
        {
            PathFrame f = path.Frames[i];
            img[i] = Tone(f.Coeffs, f.View, f.Exposure);
            if (f.Mix is { W: > 0f } m)
            {
                float[] b = Tone(m.Coeffs, m.View, m.Exposure);
                for (int k = 0; k < b.Length; k++)
                    img[i][k] += m.W * (b[k] - img[i][k]);
            }
        }

        var jumps = Spikes(img, path.Loop, OrbitMinStep, OrbitSpikeFactor);
        candidates = jumps.Count;
        return jumps;
    }

    /// <summary>
    /// Per-frame blend plan. Each jump (or cluster of jumps closer than one window) gets a window of
    /// 2 x <paramref name="half"/> frames centred on it. Inside it, stream A continues up to the last
    /// frame before the jump and then holds; stream B holds on the first frame after the jump until the
    /// path reaches it; the output fades from A to B with a smoothstep.
    /// </summary>
    public static FrameMix[] Plan(int n, bool loop, IEnumerable<int> jumpFrames, int half)
    {
        var plan = new FrameMix[n];
        for (int k = 0; k < n; k++)
            plan[k] = new FrameMix(k, k, 0f);
        var js = jumpFrames.Distinct().OrderBy(j => j).ToList();
        if (half < 1 || js.Count == 0)
            return plan;

        var groups = new List<(int j1, int j2)>();
        foreach (int j in js)
        {
            if (groups.Count > 0 && j - groups[^1].j2 < 2 * half)
                groups[^1] = (groups[^1].j1, j);
            else
                groups.Add((j, j));
        }
        if (loop && groups.Count > 1 && groups[0].j1 + n - groups[^1].j2 < 2 * half)
        {
            groups[^1] = (groups[^1].j1, groups[0].j2 + n); // cluster straddles the loop seam
            groups.RemoveAt(0);
        }

        foreach ((int j1, int j2) in groups)
        {
            int s = j1 - half + 1, e = j2 + half, len = e - s + 1;
            for (int t = s; t <= e; t++)
            {
                if (!loop && (t < 0 || t >= n))
                    continue;
                int a = t <= j1 ? t : j1;
                int b = t >= j2 + 1 ? t : j2 + 1;
                if (!loop)
                    b = Math.Min(b, n - 1);
                float x = (t - s + 0.5f) / len;
                plan[Mod(t, n)] = new FrameMix(Mod(a, n), Mod(b, n), x * x * (3f - 2f * x));
            }
        }
        return plan;
    }

    /// <summary>In-place blend: <paramref name="dst"/> = (1 - w) dst + w src, per byte.</summary>
    public static void Blend(byte[] dst, byte[] src, int count, float w)
    {
        int wi = Math.Clamp((int)MathF.Round(w * 256f), 0, 256), wd = 256 - wi;
        Parallel.For(0, Environment.ProcessorCount, part =>
        {
            int chunk = (count + Environment.ProcessorCount - 1) / Environment.ProcessorCount;
            int from = part * chunk, to = Math.Min(count, from + chunk);
            for (int i = from; i < to; i++)
                dst[i] = (byte)((dst[i] * wd + src[i] * wi + 128) >> 8);
        });
    }

    // At render iteration limits (thousands) a full 64-map batch can run long enough to trip the Windows
    // GPU watchdog on slow-escape states, so dispatch at most 16 maps at a time.
    private static float[][] EvaluateChunked(EscapeBatchEvaluator ev, List<(QuadraticMap, Vector4)> items)
    {
        var result = new List<float[]>(items.Count);
        for (int i = 0; i < items.Count; i += 16)
            result.AddRange(ev.Evaluate(items.GetRange(i, Math.Min(16, items.Count - i))));
        return result.ToArray();
    }

    private static (QuadraticMap, Vector4) State(float[] coeffs, float[] view, float aspect)
        => (QuadraticMap.FromArray(coeffs), Scorer.ViewRect(new Vector2(view[0], view[1]), view[2], aspect));

    private static float[] Lerp(float[] a, float[] b, float t)
    {
        var r = new float[a.Length];
        for (int i = 0; i < a.Length; i++)
            r[i] = a[i] + (b[i] - a[i]) * t;
        return r;
    }

    // Same luminance proxy as the path builder's visual arc (bounded -> 0, slow escape -> 1), pooled.
    private static float[][] Ramp(float[][] raw)
    {
        int w = DetectWidth, h = raw.Length > 0 ? raw[0].Length / w : 0, pw = w / Pool, ph = h / Pool;
        var result = new float[raw.Length][];
        for (int n = 0; n < raw.Length; n++)
        {
            float[] img = raw[n], pooled = new float[pw * ph];
            for (int y = 0; y < ph * Pool; y++)
            for (int x = 0; x < pw * Pool; x++)
            {
                float e = img[y * w + x];
                pooled[(y / Pool) * pw + x / Pool] += e < 0f ? 0f : 1f - MathF.Exp(-0.12f * e);
            }
            for (int i = 0; i < pooled.Length; i++)
                pooled[i] /= Pool * Pool;
            result[n] = pooled;
        }
        return result;
    }

    private static float Diff(float[] a, float[] b)
    {
        double s = 0;
        for (int i = 0; i < a.Length; i++)
            s += Math.Abs(a[i] - b[i]);
        return (float)(s / a.Length);
    }

    private static float LocalMedian(float[] step, int j, bool loop)
    {
        var w = new List<float>(2 * BaselineRadius + 1);
        for (int k = j - BaselineRadius; k <= j + BaselineRadius; k++)
        {
            if (k == j)
                continue;
            if (loop)
                w.Add(step[Mod(k, step.Length)]);
            else if (k >= 0 && k < step.Length)
                w.Add(step[k]);
        }
        if (w.Count == 0)
            return 0f;
        w.Sort();
        return w[w.Count / 2];
    }

    private static int Mod(int x, int n) => ((x % n) + n) % n;
}
