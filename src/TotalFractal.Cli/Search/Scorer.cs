using OpenTK.Mathematics;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Search;

/// <summary>A scored map: its metrics and the auto-framed escape-panel view (center + half-height).</summary>
public sealed record ScoredView(Metrics Metrics, Vector2 Center, float HalfHeight, float[]? Image)
{
    public float Score => Metrics.Score;
}

/// <summary>
/// Auto-frames and scores coefficient sets on the GPU. Framing is two-stage: a wide view locates the
/// structure (bounded set plus slow-escape halo), a second pass refines its bounding box, and the final
/// pass is scored. Many "boring" maps are only boring in a fixed view - their structure is off-screen,
/// tiny or huge - so every score is taken in the map's own framed view.
/// </summary>
public sealed class Scorer : IDisposable
{
    public const float WideHalfHeight = 8f;
    public const float MinHalfHeight = 0.02f;

    private readonly EscapeBatchEvaluator _eval;

    public int Width => _eval.Width;
    public int Height => _eval.Height;
    public float Aspect { get; }

    public Scorer(float aspect = 16f / 9f, int height = 90, int maxIterations = 2000)
    {
        Aspect = aspect;
        _eval = new EscapeBatchEvaluator(Math.Max(16, (int)Math.Round(height * aspect)), height, maxIterations);
    }

    public static Vector4 ViewRect(Vector2 c, float halfHeight, float aspect)
        => new(c.X - halfHeight * aspect, c.Y - halfHeight, c.X + halfHeight * aspect, c.Y + halfHeight);

    public Vector4 ViewRect(Vector2 c, float halfHeight) => ViewRect(c, halfHeight, Aspect);

    /// <summary>Auto-frame and score every map. With keepImages the final escape images are returned too.</summary>
    public ScoredView[] Evaluate(IReadOnlyList<QuadraticMap> maps, bool keepImages = false)
    {
        int n = maps.Count;
        Vector4 wide = ViewRect(Vector2.Zero, WideHalfHeight);
        float[][] e1 = _eval.Evaluate(maps.Select(m => (m, wide)).ToList());

        var v2 = new Vector4[n];
        for (int i = 0; i < n; i++)
        {
            var (c, h) = Frame(e1[i], wide, margin: 1.6f);
            v2[i] = ViewRect(c, h);
        }
        float[][] e2 = _eval.Evaluate(maps.Select((m, i) => (m, v2[i])).ToList());

        var framed = new (Vector2 c, float h)[n];
        for (int i = 0; i < n; i++)
            framed[i] = Frame(e2[i], v2[i], margin: 1.15f);
        float[][] e3 = _eval.Evaluate(maps.Select((m, i) => (m, ViewRect(framed[i].c, framed[i].h))).ToList());

        var result = new ScoredView[n];
        Parallel.For(0, n, i =>
        {
            Metrics m = MetricCalc.Compute(e3[i], Width, Height);
            result[i] = new ScoredView(m, framed[i].c, framed[i].h, keepImages ? e3[i] : null);
        });
        return result;
    }

    /// <summary>Score maps in given (not auto-framed) views - e.g. the smoothed camera of a path.</summary>
    public (Metrics metrics, float[] image)[] EvaluateInViews(IReadOnlyList<QuadraticMap> maps, IReadOnlyList<(Vector2 c, float h)> views)
    {
        float[][] imgs = _eval.Evaluate(maps.Select((m, i) => (m, ViewRect(views[i].c, views[i].h))).ToList());
        var result = new (Metrics, float[])[maps.Count];
        Parallel.For(0, maps.Count, i => result[i] = (MetricCalc.Compute(imgs[i], Width, Height), imgs[i]));
        return result;
    }

    /// <summary>Structure bbox of an image taken in <paramref name="view"/> -> framed center/half-height.</summary>
    private (Vector2 c, float h) Frame(float[] img, Vector4 view, float margin)
    {
        Vector4? box = MetricCalc.StructureBox(img, Width, Height);
        if (box is null)
            return (new Vector2((view.X + view.Z) / 2, (view.Y + view.W) / 2), (view.W - view.Y) / 2);

        Vector4 b = box.Value;
        float x0 = view.X + b.X * (view.Z - view.X), x1 = view.X + b.Z * (view.Z - view.X);
        float y0 = view.Y + b.Y * (view.W - view.Y), y1 = view.Y + b.W * (view.W - view.Y);
        var c = new Vector2((x0 + x1) / 2, (y0 + y1) / 2);
        float h = Math.Max((y1 - y0) / 2, (x1 - x0) / 2 / Aspect) * margin;
        return (c, Math.Clamp(h, MinHalfHeight, WideHalfHeight));
    }

    public void Dispose() => _eval.Dispose();
}
