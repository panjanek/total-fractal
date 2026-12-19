using System.Globalization;
using OpenTK.Mathematics;

namespace TotalFractal.Cli.Search;

/// <summary>
/// "Interestingness" features of one low-resolution escape-count image (E &lt; 0 = bounded pixel).
/// Two visual families are recognised:
///   Julia - a bounded (black) set with a fractal boundary;
///   Halo  - no (or a tiny) bounded set, but slow-escaping bands with fractal structure (chaotic
///           saddles, island chains of near-conservative maps).
/// </summary>
public readonly record struct Metrics(
    float Fin,       // fraction of bounded pixels
    float Edge,      // fraction of pixels on the bounded/escaping boundary
    float Dim,       // box-counting dimension of that boundary (1 = smooth curve, ->2 = area-filling noise)
    float Speckle,   // fraction of pixels disagreeing with >= 3 of 4 neighbours (salt & pepper -> shimmer)
    float Levels,    // populated integer escape bands among escaping pixels (gradient richness)
    float Contour,   // box-dimension of log-spaced escape contours in the slow-escape halo
    float JuliaScore,
    float HaloScore)
{
    public float Score => Math.Max(JuliaScore, HaloScore);
    public string Family => Score <= 0f ? "none" : JuliaScore >= HaloScore ? "julia" : "halo";

    public const string CsvHeader = "score,family,fin,edge,dim,speckle,levels,contour";

    public string ToCsv() => string.Format(CultureInfo.InvariantCulture,
        "{0:F4},{1},{2:F4},{3:F4},{4:F3},{5:F4},{6:F0},{7:F3}", Score, Family, Fin, Edge, Dim, Speckle, Levels, Contour);

    public override string ToString() => string.Format(CultureInfo.InvariantCulture,
        "score {0:F2} ({1}) | bounded {2:P1} boundary-dim {3:F2} speckle {4:P1} bands {5:F0} halo-dim {6:F2}",
        Score, Family, Fin, Dim, Speckle, Levels, Contour);
}

public static class MetricCalc
{
    /// <summary>Escape count above which a pixel counts as "slow" (part of the halo / structure).</summary>
    public const float SlowThreshold = 6f;

    private static float Smooth(float e0, float e1, float x)
    {
        float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public static Metrics Compute(float[] e, int w, int h)
    {
        int n = w * h;
        var inside = new bool[n];
        int insideCount = 0;
        for (int i = 0; i < n; i++)
            if (e[i] < 0f) { inside[i] = true; insideCount++; }
        float fin = insideCount / (float)n;

        // Bounded/escaping boundary and speckle.
        var boundary = new bool[n];
        int edge = 0, speckle = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                int diff = 0, nb = 0;
                if (x > 0) { nb++; if (inside[i - 1] != inside[i]) diff++; }
                if (x < w - 1) { nb++; if (inside[i + 1] != inside[i]) diff++; }
                if (y > 0) { nb++; if (inside[i - w] != inside[i]) diff++; }
                if (y < h - 1) { nb++; if (inside[i + w] != inside[i]) diff++; }
                if (diff > 0) { boundary[i] = true; edge++; }
                if (nb == 4 && diff >= 3) speckle++;
            }
        float dim = BoxDimension(boundary, w, h);

        // Escape-band richness: integer bands holding >= 0.2% of the escaping pixels.
        var hist = new Dictionary<int, int>();
        int escaping = n - insideCount;
        for (int i = 0; i < n; i++)
            if (e[i] >= 0f)
            {
                int b = Math.Min((int)e[i], 1 << 16);
                hist[b] = hist.TryGetValue(b, out int c) ? c + 1 : 1;
            }
        int levels = escaping == 0 ? 0 : hist.Values.Count(c => c >= 0.002f * escaping);

        // Halo structure: contours between LOG-spaced escape bands (4 per doubling of the count), only
        // among slow escapers. Log spacing keeps a smooth glowing blob (a steep but regular escape
        // gradient) to a handful of smooth contours, while a fractal halo still yields wiggly,
        // space-filling ones. Integer bands made smooth blobs look fractal.
        var contour = new bool[n];
        for (int y = 0; y < h - 1; y++)
            for (int x = 0; x < w - 1; x++)
            {
                int i = y * w + x;
                if (e[i] < SlowThreshold)
                    continue;
                int b0 = LogBand(e[i]);
                float r = e[i + 1], d = e[i + w];
                if ((r >= 0f && LogBand(r) != b0) || (d >= 0f && LogBand(d) != b0))
                    contour[i] = true;
            }
        float contourDim = BoxDimension(contour, w, h);

        float sFin = Smooth(0.003f, 0.03f, fin) * (1f - Smooth(0.55f, 0.85f, fin));
        float sDim = Smooth(1.05f, 1.45f, Math.Max(dim, 0f));
        float sEdge = Smooth(0.004f, 0.02f, edge / (float)n);
        float sNoise = 1f - Smooth(0.005f, 0.04f, speckle / (float)n);
        float sRich = Smooth(4f, 16f, levels);
        float julia = sFin * sDim * sEdge * sNoise * (0.5f + 0.5f * sRich);
        // Calibrated on hand-labelled samples: island-chain / chaotic-band halos measure ~1.83-1.87,
        // smooth glowing blobs ~1.54-1.59, the halos around Julia-like sets ~1.35-1.57.
        float halo = 0.9f * Smooth(1.62f, 1.80f, contourDim) * Smooth(12f, 30f, levels) * sNoise;

        return new Metrics(fin, edge / (float)n, dim, speckle / (float)n, levels, contourDim, julia, halo);
    }

    private static int LogBand(float e) => (int)(4f * MathF.Log2(1f + e));

    /// <summary>
    /// Structure bounding box (bounded or slow-escape pixels), 2nd..98th percentile per axis so a few
    /// outlying filaments don't zoom the camera out. UV in [0,1] (xmin, ymin, xmax, ymax); null if empty.
    /// </summary>
    public static Vector4? StructureBox(float[] e, int w, int h)
    {
        var xs = new List<int>();
        var ys = new List<int>();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = e[y * w + x];
                if (v < 0f || v >= SlowThreshold) { xs.Add(x); ys.Add(y); }
            }
        if (xs.Count < 6)
            return null;
        xs.Sort();
        ys.Sort();
        int lo = (int)(xs.Count * 0.02), hi = Math.Min(xs.Count - 1, (int)(xs.Count * 0.98));
        return new Vector4(xs[lo] / (float)w, ys[lo] / (float)h, (xs[hi] + 1) / (float)w, (ys[hi] + 1) / (float)h);
    }

    /// <summary>Box-counting dimension of a mask from box sizes 1, 2, 4, 8 (least-squares slope).</summary>
    public static float BoxDimension(bool[] mask, int w, int h)
    {
        Span<double> xs = stackalloc double[4];
        Span<double> ys = stackalloc double[4];
        int k = 0;
        for (int s = 1; s <= 8; s *= 2, k++)
        {
            int bw = (w + s - 1) / s, bh = (h + s - 1) / s;
            var hit = new bool[bw * bh];
            int count = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (mask[y * w + x])
                    {
                        int b = (y / s) * bw + x / s;
                        if (!hit[b]) { hit[b] = true; count++; }
                    }
            if (s == 1 && count < 20)
                return 0f;
            xs[k] = Math.Log(1.0 / s);
            ys[k] = Math.Log(Math.Max(count, 1));
        }
        double mx = 0, my = 0;
        for (int i = 0; i < 4; i++) { mx += xs[i] / 4; my += ys[i] / 4; }
        double num = 0, den = 0;
        for (int i = 0; i < 4; i++) { num += (xs[i] - mx) * (ys[i] - my); den += (xs[i] - mx) * (xs[i] - mx); }
        return (float)(num / den);
    }
}
