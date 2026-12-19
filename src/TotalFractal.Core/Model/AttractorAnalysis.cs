namespace TotalFractal.Model;

/// <summary>A camera for the orbit (point-cloud) view: centre and half-height in map coordinates.</summary>
public readonly record struct OrbitView(double Cx, double Cy, double HalfHeight)
{
    /// <summary>xmin, ymin, xmax, ymax for a viewport of the given aspect ratio (width / height).</summary>
    public (double x0, double y0, double x1, double y1) Rect(double aspect)
        => (Cx - HalfHeight * aspect, Cy - HalfHeight, Cx + HalfHeight * aspect, Cy + HalfHeight);
}

/// <summary>
/// What one long orbit of the map does: stays bounded or not, how chaotic it is (largest Lyapunov
/// exponent, natural log per step), its correlation dimension, a camera that frames it and how much of
/// that frame it covers (share of a 32x18 grid it touches).
/// </summary>
public sealed record AttractorStats(bool Bounded, double Lyapunov, double Dimension, OrbitView Frame, double Fill)
{
    /// <summary>A strange attractor: bounded, sensitive to initial conditions, not collapsed to a point.</summary>
    public bool Chaotic => Bounded && Lyapunov > AttractorAnalysis.MinLyapunov && Frame.HalfHeight > 1e-4;

    /// <summary>Search score: dimension (capped) plus a bonus for filling the frame; 0 for thin curves.</summary>
    public double Score => !Chaotic || Fill < 0.05 ? 0 : Math.Min(Dimension, 1.9) + 0.5 * Math.Min(Fill, 0.4);
}

/// <summary>
/// CPU (double precision) diagnostics for the orbit view, the measuring instrument of the attractor
/// search and path builders. Chaotic orbits of this map are rare (~2% of random coefficient sets in
/// [-1.2, 1.2]^12) and sit next to escape and periodic windows, so every candidate and every path frame is
/// checked with one long orbit from a fixed start point.
/// </summary>
public static class AttractorAnalysis
{
    public const double MinLyapunov = 0.005;
    public const double EscapeRadius2 = 1e8;
    public const double StartX = 0.05, StartY = 0.05;

    public static void Step(double[] a, ref double x, ref double y)
    {
        double nx = a[0] + a[1] * x + a[2] * y + a[3] * x * x + a[4] * x * y + a[5] * y * y;
        double ny = a[6] + a[7] * x + a[8] * y + a[9] * x * x + a[10] * x * y + a[11] * y * y;
        x = nx;
        y = ny;
    }

    private static bool Escaped(double x, double y) => !(x * x + y * y < EscapeRadius2);

    /// <summary>
    /// Iterate <paramref name="transient"/> steps, then measure <paramref name="measure"/> steps: the
    /// Lyapunov exponent from a renormalised neighbour orbit, the framing (0.3-99.7 percentile box) and fill
    /// from <paramref name="keep"/> evenly spaced points, and optionally the correlation dimension (all
    /// pairs of the kept points, so O(keep^2)).
    /// </summary>
    public static AttractorStats Analyze(double[] a, double aspect, int transient = 1000, int measure = 4000,
                                         bool dimension = true, int keep = 1500)
    {
        double x = StartX, y = StartY;
        for (int i = 0; i < transient; i++)
        {
            Step(a, ref x, ref y);
            if (Escaped(x, y))
                return new AttractorStats(false, double.NegativeInfinity, 0, default, 0);
        }

        const double d0 = 1e-8;
        double xe = x + d0, ye = y, lsum = 0;
        keep = Math.Max(16, Math.Min(keep, measure));
        var px = new double[keep];
        var py = new double[keep];
        int stride = Math.Max(1, measure / keep), k = 0;
        for (int i = 0; i < measure; i++)
        {
            Step(a, ref x, ref y);
            Step(a, ref xe, ref ye);
            if (Escaped(x, y))
                return new AttractorStats(false, double.NegativeInfinity, 0, default, 0);
            double dx = xe - x, dy = ye - y, d = Math.Sqrt(dx * dx + dy * dy);
            if (d > 0 && double.IsFinite(d))
            {
                lsum += Math.Log(d / d0);
                xe = x + d0 * dx / d;
                ye = y + d0 * dy / d;
            }
            else
            {
                xe = x + d0;
                ye = y;
            }
            if (i % stride == 0 && k < keep)
            {
                px[k] = x;
                py[k] = y;
                k++;
            }
        }
        double lyap = lsum / measure;
        OrbitView frame = Frame(px.AsSpan(0, k), py.AsSpan(0, k), aspect);
        double dim = dimension && lyap > MinLyapunov && frame.HalfHeight > 1e-4 ? CorrelationDimension(px, py, k, frame) : 0;
        double fill = Fill(px.AsSpan(0, k), py.AsSpan(0, k), frame, aspect);
        return new AttractorStats(true, lyap, dim, frame, fill);
    }

    /// <summary>Quick check used inside path builders: no dimension, shorter orbit.</summary>
    public static AttractorStats Quick(double[] a, double aspect) => Analyze(a, aspect, 500, 2000, dimension: false, keep: 1000);

    /// <summary>
    /// Usable as a video frame: chaotic and not collapsed into a few thin bands. Frames that a single orbit
    /// calls periodic often still render fine (the point cloud shows the long chaotic transient), but
    /// avoiding them keeps paths away from the windows where the picture does collapse.
    /// </summary>
    public static bool Usable(AttractorStats s, double minFill, double minLyapunov = MinLyapunov)
        => s.Chaotic && s.Fill >= minFill && s.Lyapunov >= minLyapunov;

    /// <summary>
    /// Camera for a point set: the 0.3-99.7 percentile box (attractor wings are faint but visible, a 1-99
    /// box cuts them off), times a margin, fitted to the aspect ratio.
    /// </summary>
    public static OrbitView Frame(ReadOnlySpan<double> px, ReadOnlySpan<double> py, double aspect,
                                  double lo = 0.003, double hi = 0.997, double margin = 1.12)
    {
        if (px.Length < 10)
            return default;
        double[] sx = px.ToArray(), sy = py.ToArray();
        Array.Sort(sx);
        Array.Sort(sy);
        int a = (int)(lo * (sx.Length - 1)), b = (int)(hi * (sx.Length - 1));
        double x0 = sx[a], x1 = sx[b], y0 = sy[a], y1 = sy[b];
        double h = Math.Max((y1 - y0) / 2, (x1 - x0) / 2 / aspect) * margin;
        return new OrbitView((x0 + x1) / 2, (y0 + y1) / 2, Math.Max(h, 1e-6));
    }

    // Grassberger-Procaccia: slope of the correlation sum between two radii (all pairs).
    private static double CorrelationDimension(double[] px, double[] py, int n, OrbitView f)
    {
        double r2 = 0.12 * f.HalfHeight, r1 = r2 / 8;
        double r1s = r1 * r1, r2s = r2 * r2;
        long c1 = 0, c2 = 0;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                double dx = px[i] - px[j], dy = py[i] - py[j], d = dx * dx + dy * dy;
                if (d < r2s)
                {
                    c2++;
                    if (d < r1s)
                        c1++;
                }
            }
        if (c1 < 5 || c2 < 5)
            return 0;
        return Math.Log((double)c2 / c1) / Math.Log(r2 / r1);
    }

    // Share of a 32x18 grid over the frame touched by the orbit: thin curves and points score low.
    private static double Fill(ReadOnlySpan<double> px, ReadOnlySpan<double> py, OrbitView f, double aspect)
    {
        if (f.HalfHeight <= 0)
            return 0;
        const int gw = 32, gh = 18;
        var occ = new bool[gw * gh];
        var (x0, y0, x1, y1) = f.Rect(aspect);
        int c = 0;
        for (int i = 0; i < px.Length; i++)
        {
            int gx = (int)((px[i] - x0) / (x1 - x0) * gw), gy = (int)((py[i] - y0) / (y1 - y0) * gh);
            if (gx < 0 || gy < 0 || gx >= gw || gy >= gh || occ[gy * gw + gx])
                continue;
            occ[gy * gw + gx] = true;
            c++;
        }
        return (double)c / (gw * gh);
    }
}
