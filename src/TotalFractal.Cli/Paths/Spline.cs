namespace TotalFractal.Cli.Paths;

/// <summary>
/// Catmull-Rom spline through N-dimensional control points (here a map's coefficients), centripetal by
/// default (alpha 0.5): passes through every control point, C1-continuous, and - unlike uniform
/// Catmull-Rom (alpha 0) - never overshoots or loops between unevenly spaced points. Alpha 1 is chordal;
/// <c>linear</c> joins the points with straight segments instead. Parameter u runs over [0, SegmentCount];
/// segment s spans control points s .. s+1. A closed spline also joins the last point back to the first.
/// </summary>
public sealed class Spline
{
    private readonly IReadOnlyList<float[]> _p;
    private readonly double _alpha;
    private readonly bool _linear;

    public bool Closed { get; }
    public int SegmentCount => Closed ? _p.Count : _p.Count - 1;

    public Spline(IReadOnlyList<float[]> points, bool closed, double alpha = 0.5, bool linear = false)
    {
        if (points.Count < 2)
            throw new ArgumentException("A spline needs at least two control points.");
        _p = points;
        Closed = closed;
        _alpha = alpha;
        _linear = linear;
    }

    public float[] At(double u)
    {
        int segs = SegmentCount;
        int s = Math.Clamp((int)Math.Floor(u), 0, segs - 1);
        double t = Math.Clamp(u - s, 0.0, 1.0);

        float[] p1 = Point(s), p2 = Point(s + 1);
        if (_linear)
            return Lerp(p1, p2, (float)t);
        float[] p0 = Closed || s > 0 ? Point(s - 1) : Mirror(p1, p2);
        float[] p3 = Closed || s + 2 < _p.Count ? Point(s + 2) : Mirror(p2, p1);

        // Barry-Goldman pyramid with knot spacing |dP|^alpha.
        double t0 = 0;
        double t1 = t0 + Knot(p0, p1);
        double t2 = t1 + Knot(p1, p2);
        double t3 = t2 + Knot(p2, p3);
        double tt = t1 + t * (t2 - t1);

        var r = new float[p1.Length];
        for (int k = 0; k < r.Length; k++)
        {
            double a1 = ((t1 - tt) * p0[k] + (tt - t0) * p1[k]) / (t1 - t0);
            double a2 = ((t2 - tt) * p1[k] + (tt - t1) * p2[k]) / (t2 - t1);
            double a3 = ((t3 - tt) * p2[k] + (tt - t2) * p3[k]) / (t3 - t2);
            double b1 = ((t2 - tt) * a1 + (tt - t0) * a2) / (t2 - t0);
            double b2 = ((t3 - tt) * a2 + (tt - t1) * a3) / (t3 - t1);
            r[k] = (float)(((t2 - tt) * b1 + (tt - t1) * b2) / (t2 - t1));
        }
        return r;
    }

    private float[] Point(int i)
    {
        int n = _p.Count;
        return _p[Closed ? ((i % n) + n) % n : Math.Clamp(i, 0, n - 1)];
    }

    private double Knot(float[] a, float[] b)
        => (_alpha == 0.5 ? Math.Sqrt(Distance(a, b)) : Math.Pow(Distance(a, b), _alpha)) + 1e-6;

    private static float[] Mirror(float[] about, float[] other)
    {
        var r = new float[about.Length];
        for (int k = 0; k < r.Length; k++)
            r[k] = 2f * about[k] - other[k];
        return r;
    }

    public static float Distance(float[] a, float[] b)
    {
        double s = 0;
        for (int k = 0; k < a.Length; k++)
            s += (a[k] - b[k]) * (a[k] - b[k]);
        return (float)Math.Sqrt(s);
    }

    public static float[] Lerp(float[] a, float[] b, float t)
    {
        var r = new float[a.Length];
        for (int k = 0; k < r.Length; k++)
            r[k] = a[k] + (b[k] - a[k]) * t;
        return r;
    }
}
