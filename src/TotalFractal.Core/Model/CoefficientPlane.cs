using System.Numerics;
namespace TotalFractal.Model;

/// <summary>
/// A plane through the coefficient space (12-D for quadratic maps), for parameter-plane views. Pixel (u, v)
/// of the picture is the map base + u e1 + v e2, where e1, e2 are orthonormal and the base is the frame's coefficients
/// with their e1 and e2 components removed. So the plane passes through the frame's map, at (c . e1, c . e2),
/// and for a plane spanned by two coefficients (a1/a7, say) u and v are simply those coefficients' values:
/// the GUI's coefficients panel. The plane can turn from its axes towards a second pair of directions.
/// </summary>
public sealed class CoefficientPlane
{
    /// <summary>Coefficients of the maps in the plane: the directions' length.</summary>
    public int Dimension => U.Length;

    /// <summary>Directions of u and v at turn 0.</summary>
    public double[] U { get; }
    public double[] V { get; }

    /// <summary>Directions u and v reach at a turn of 90 degrees (null = no turning).</summary>
    public double[]? TowardU { get; }
    public double[]? TowardV { get; }

    public CoefficientPlane(double[] u, double[] v, double[]? towardU = null, double[]? towardV = null)
    {
        MapFamily.ForCount(u.Length);
        if (v.Length != u.Length || towardU is not null && towardU.Length != u.Length || towardV is not null && towardV.Length != u.Length)
            throw new ArgumentException("Plane directions need as many components as the map has coefficients.");
        if ((towardU is null) != (towardV is null))
            throw new ArgumentException("Give both toward directions or neither.");
        U = u;
        V = v;
        TowardU = towardU;
        TowardV = towardV;
    }

    /// <summary>
    /// The plane spanned by two coefficients (0-based indices) of maps with <paramref name="dims"/>
    /// coefficients, optionally turning towards two others.
    /// </summary>
    public static CoefficientPlane Axes(int dims, int i, int j, int? k = null, int? l = null)
        => new(Unit(dims, i), Unit(dims, j), k is { } kk ? Unit(dims, kk) : null, l is { } ll ? Unit(dims, ll) : null);

    /// <summary>
    /// The plane of coefficients <paramref name="i"/> and <paramref name="j"/>, turning towards a random plane
    /// at right angles to it (seeded, so a recipe always gets the same one).
    /// </summary>
    public static CoefficientPlane TowardRandom(int dims, int i, int j, int seed)
    {
        var rng = new Random(seed);
        double[] u = Unit(dims, i), v = Unit(dims, j);
        double[] Gauss()
        {
            var g = new double[dims];
            for (int k = 0; k < dims; k++)
                g[k] = Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
            return g;
        }
        double[] tu = Orthonormal(Gauss(), u, v);
        double[] tv = Orthonormal(Gauss(), u, v, tu);
        return new CoefficientPlane(u, v, tu, tv);
    }

    /// <summary>Orthonormal e1, e2 after turning <paramref name="degrees"/> towards the toward directions.</summary>
    public (double[] e1, double[] e2) Basis(double degrees)
    {
        double th = degrees * Math.PI / 180, c = Math.Cos(th), s = Math.Sin(th);
        var a = new double[Dimension];
        var b = new double[Dimension];
        for (int k = 0; k < Dimension; k++)
        {
            a[k] = TowardU is null ? U[k] : c * U[k] + s * TowardU[k];
            b[k] = TowardV is null ? V[k] : c * V[k] + s * TowardV[k];
        }
        double[] e1 = Orthonormal(a);
        return (e1, Orthonormal(b, e1));
    }

    /// <summary>Where the map <paramref name="c"/> sits in the plane: (c . e1, c . e2).</summary>
    public static (double u, double v) Project(IReadOnlyList<double> c, double[] e1, double[] e2) => (Dot(c, e1), Dot(c, e2));

    /// <summary>The map at plane coordinates (0, 0): <paramref name="c"/> without its e1 and e2 components.</summary>
    public static double[] Base(IReadOnlyList<double> c, double[] e1, double[] e2)
    {
        double pu = Dot(c, e1), pv = Dot(c, e2);
        var b = new double[c.Count];
        for (int k = 0; k < b.Length; k++)
            b[k] = c[k] - pu * e1[k] - pv * e2[k];
        return b;
    }

    /// <summary>The map at plane coordinates (u, v).</summary>
    public static double[] At(double[] baseCoeffs, double[] e1, double[] e2, double u, double v)
    {
        var a = new double[baseCoeffs.Length];
        for (int k = 0; k < a.Length; k++)
            a[k] = baseCoeffs[k] + u * e1[k] + v * e2[k];
        return a;
    }

    /// <summary>
    /// Centre of the critical curve det J = 0 of map <paramref name="a"/>, where grad det J = 0: the start point
    /// of every pixel's orbit (critical.glsl does the same per pixel on the GPU). (0, 0) for z^2 + c and z^3 + c.
    /// For a quadratic map the closed-form centre of the conic. For a cubic map the first of
    /// <see cref="CriticalPoints"/>.
    /// </summary>
    public static (double x, double y) CriticalPoint(IReadOnlyList<double> a) => CriticalPoints(a).c1;

    private static readonly (double x, double y)[] Ring = Enumerable.Range(0, 8)
        .Select(k => (0.5 * Math.Cos(k * Math.PI / 4), 0.5 * Math.Sin(k * Math.PI / 4))).ToArray();

    /// <summary>
    /// The two critical points of map <paramref name="a"/> (critical.glsl's criticalPoints, in double). A quadratic
    /// map has one: the centre of its conic, twice. For a cubic map, Newton's method on grad det J = 0 from the
    /// centre of the quadratic part's conic, the origin, a ring of eight points of radius 0.5 and the two roots
    /// of f' of the nearest complex cubic (<see cref="DerivativeRoots"/>). c1 is the most critical end inside
    /// |z| = 10 (smallest |det J|): the origin beats the conic centre if strictly more critical, a later end beats
    /// both only if clearly so (below half, and by 1e-5), so ties keep the earlier start. c2 is the most critical
    /// end inside |z| = 1000 at least 0.05 from c1; failing that, (-1000, 0) when the complex cubic's second
    /// root is beyond |z| = 1000 (its orbit escapes at once), else c1.
    /// </summary>
    public static ((double x, double y) c1, (double x, double y) c2) CriticalPoints(IReadOnlyList<double> a)
    {
        (double x0, double y0) = ConicCentre(a);
        if (a.Count <= MapFamily.Quadratic.Count)
            return ((x0, y0), (x0, y0));
        bool far = DerivativeRoots(a, out Complex r1, out Complex r2);
        var starts = new List<(double x, double y)> { (x0, y0), (0, 0) };
        starts.AddRange(Ring);
        starts.Add((r2.Real, r2.Imaginary));
        (double x, double y) last = far ? (1e4, 1e4) : StationaryPoint(a, r1.Real, r1.Imaginary);
        var ends = starts.Select(s => StationaryPoint(a, s.x, s.y)).Append(last).ToArray();
        double R(int k) => ends[k].x * ends[k].x + ends[k].y * ends[k].y;
        var dets = ends.Select((e, k) => R(k) < 1e6 ? AbsDetJacobian(a, e) : -1).ToArray(); // -1: no end (also NaN)
        var near = dets.Select((d, k) => R(k) < 100 ? d : -1).ToArray();
        static bool More(double d, double b) => d < 0.5 * b - 1e-5;
        int best = near[0] >= 0 ? 0 : -1;
        if (near[1] >= 0 && (best < 0 || near[1] < near[0]))
            best = 1;
        for (int k = 2; k < ends.Length; k++)
            if (near[k] >= 0 && (best < 0 || More(near[k], near[best])))
                best = k;
        (double x, double y) c1 = best < 0 ? (x0, y0) : ends[best];
        int second = -1;
        for (int k = 0; k < ends.Length; k++)
        {
            double dx = ends[k].x - c1.x, dy = ends[k].y - c1.y;
            if (dets[k] >= 0 && dx * dx + dy * dy > 0.05 * 0.05 && (second < 0 || More(dets[k], dets[second])))
                second = k;
        }
        return (c1, second >= 0 ? ends[second] : far ? (-1000, 0) : c1);
    }

    /// <summary>
    /// The roots of f' = A1 + 2 A2 z + 3 A3 z^2 for the complex cubic f = A0 + A1 z + A2 z^2 + A3 z^3 nearest to the
    /// cubic map <paramref name="a"/> (least squares over its coefficients): its critical points, exactly for
    /// complex maps. <paramref name="r1"/> is the root that runs off to infinity as A3 -> 0; returns true when it
    /// is beyond |z| = 1000 (r1 is then zero).
    /// </summary>
    public static bool DerivativeRoots(IReadOnlyList<double> a, out Complex r1, out Complex r2)
    {
        var a1 = new Complex(a[1] + a[8], a[7] - a[2]) / 2;
        var a2 = new Complex(a[3] - a[5] + 2 * a[10], a[9] - 2 * a[4] - a[11]) / 6;
        var a3 = new Complex(a[12] - 3 * a[14] + 3 * a[17] - a[19], a[15] + a[16] - 3 * a[13] - 3 * a[18]) / 20;
        Complex s = Complex.Sqrt(a2 * a2 - 3 * a3 * a1);
        if (a2.Real * s.Real + a2.Imaginary * s.Imaginary < 0)
            s = -s;
        Complex q = -(a2 + s); // the larger of -(A2 +- s): no cancellation
        double q2 = q.Real * q.Real + q.Imaginary * q.Imaginary, a32 = a3.Real * a3.Real + a3.Imaginary * a3.Imaginary;
        r2 = q2 > 1e-30 ? a1 / q : Complex.Zero;
        r1 = Complex.Zero;
        if (q2 >= 9e6 * a32)
            return true;
        r1 = q / (3 * a3);
        return false;
    }

    private static double AbsDetJacobian(IReadOnlyList<double> a, (double x, double y) z)
    {
        MapFamily.Jacobian(a as double[] ?? a.ToArray(), z.x, z.y, out double j11, out double j12, out double j21, out double j22);
        return Math.Abs(j11 * j22 - j12 * j21);
    }

    /// <summary>Newton's method for grad det J = 0 from (x, y): 12 steps, each at most 0.5 long.</summary>
    private static (double x, double y) StationaryPoint(IReadOnlyList<double> a, double x, double y)
    {
        for (int k = 0; k < 12; k++)
        {
            Jet j11 = Jet.Entry(a[1], 2 * a[3], a[4], 3 * a[12], 2 * a[13], a[14], x, y);
            Jet j12 = Jet.Entry(a[2], a[4], 2 * a[5], a[13], 2 * a[14], 3 * a[15], x, y);
            Jet j21 = Jet.Entry(a[7], 2 * a[9], a[10], 3 * a[16], 2 * a[17], a[18], x, y);
            Jet j22 = Jet.Entry(a[8], a[10], 2 * a[11], a[17], 2 * a[18], 3 * a[19], x, y);
            Jet d1 = j11 * j22, d2 = j12 * j21;
            double gx = d1.X - d2.X, gy = d1.Y - d2.Y;
            double hxx = d1.XX - d2.XX, hxy = d1.XY - d2.XY, hyy = d1.YY - d2.YY;
            double det = hxx * hyy - hxy * hxy;
            if (!(Math.Abs(det) > 1e-7 * (hxx * hxx + hxy * hxy + hyy * hyy)))
                break;
            double sx = (hyy * gx - hxy * gy) / det, sy = (hxx * gy - hxy * gx) / det;
            double l = Math.Sqrt(sx * sx + sy * sy), f = l > 0.5 ? 0.5 / l : 1;
            x -= f * sx;
            y -= f * sy;
        }
        return (x, y);
    }

    /// <summary>A polynomial's value at a point with its first and second derivatives (for Newton on grad det J).</summary>
    private readonly record struct Jet(double V, double X, double Y, double XX, double XY, double YY)
    {
        /// <summary>c + p x + q y + r x^2 + s x y + t y^2 at (x, y).</summary>
        public static Jet Entry(double c, double p, double q, double r, double s, double t, double x, double y)
            => new(c + p * x + q * y + r * x * x + s * x * y + t * y * y, p + 2 * r * x + s * y, q + s * x + 2 * t * y, 2 * r, s, 2 * t);

        public static Jet operator *(Jet f, Jet g)
            => new(f.V * g.V, f.X * g.V + f.V * g.X, f.Y * g.V + f.V * g.Y,
                   f.XX * g.V + 2 * f.X * g.X + f.V * g.XX,
                   f.XY * g.V + f.X * g.Y + f.Y * g.X + f.V * g.XY,
                   f.YY * g.V + 2 * f.Y * g.Y + f.V * g.YY);
    }

    /// <summary>Centre of the conic det J = 0 of the map's quadratic part (closed form; the origin if it has none).</summary>
    private static (double x, double y) ConicCentre(IReadOnlyList<double> a)
    {
        double c11 = a[1], p11 = 2 * a[3], q11 = a[4];
        double c12 = a[2], p12 = a[4], q12 = 2 * a[5];
        double c21 = a[7], p21 = 2 * a[9], q21 = a[10];
        double c22 = a[8], p22 = a[10], q22 = 2 * a[11];
        double A = p11 * p22 - p12 * p21;
        double B = p11 * q22 + q11 * p22 - p12 * q21 - q12 * p21;
        double C = q11 * q22 - q12 * q21;
        double D = p11 * c22 + c11 * p22 - p12 * c21 - c12 * p21;
        double E = q11 * c22 + c11 * q22 - q12 * c21 - c12 * q21;
        double det = 4 * A * C - B * B, s = Math.Abs(A) + Math.Abs(B) + Math.Abs(C);
        if (!(Math.Abs(det) > 1e-6 * s * s))
            return (0, 0);
        double x = (B * E - 2 * C * D) / det, y = (B * D - 2 * A * E) / det;
        return x * x + y * y < 1e4 ? (x, y) : (0, 0);
    }

    private static double[] Unit(int dims, int i)
    {
        if (i < 0 || i >= dims)
            throw new ArgumentOutOfRangeException(nameof(i), $"Coefficient index must be 0..{dims - 1}.");
        var e = new double[dims];
        e[i] = 1;
        return e;
    }

    private static double Dot(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        if (a.Count != b.Count)
            throw new ArgumentException("Vectors of different lengths.");
        double s = 0;
        for (int k = 0; k < a.Count; k++)
            s += a[k] * b[k];
        return s;
    }

    /// <summary><paramref name="x"/> with its components along <paramref name="against"/> removed, normalised.</summary>
    private static double[] Orthonormal(double[] x, params double[][] against)
    {
        var r = (double[])x.Clone();
        foreach (double[] a in against)
        {
            double d = Dot(r, a);
            for (int k = 0; k < r.Length; k++)
                r[k] -= d * a[k];
        }
        double n = Math.Sqrt(Dot(r, r));
        if (n < 1e-9)
            throw new ArgumentException("Plane directions are parallel.");
        for (int k = 0; k < r.Length; k++)
            r[k] /= n;
        return r;
    }
}

/// <summary>What a parameter-plane picture shows: the share of its maps whose orbit escapes, settles, or is chaotic.</summary>
public readonly record struct PlaneShares(double Escape, double Stable, double Chaotic)
{
    public double Bounded => Stable + Chaotic;
}

/// <summary>
/// A coarse CPU look at a parameter plane (a grid of maps, each iterated from its critical point or a
/// fixed start, with the largest Lyapunov exponent along the way), for rating keys before a bake.
/// </summary>
public static class PlaneSampler
{
    public static PlaneShares Shares(double[] baseCoeffs, double[] e1, double[] e2, double u0, double v0, double u1, double v1,
                                     int nx = 48, int ny = 27, int maxIter = 400, (double x, double y)? start = null)
    {
        int escape = 0, stable = 0, chaotic = 0, skip = maxIter / 3;
        for (int iy = 0; iy < ny; iy++)
            for (int ix = 0; ix < nx; ix++)
            {
                double u = u0 + (u1 - u0) * (ix + 0.5) / nx, v = v0 + (v1 - v0) * (iy + 0.5) / ny;
                double[] a = CoefficientPlane.At(baseCoeffs, e1, e2, u, v);
                var (x, y) = start ?? CoefficientPlane.CriticalPoint(a);
                double tx = 1, ty = 0, sum = 0;
                int count = 0;
                bool escaped = false;
                for (int n = 0; n < maxIter; n++)
                {
                    var (jx, jy) = MapFamily.JacobianTimes(a, x, y, tx, ty);
                    double l = Math.Sqrt(jx * jx + jy * jy);
                    if (l > 1e-30)
                    {
                        if (n >= skip)
                        {
                            sum += Math.Log(l);
                            count++;
                        }
                        (tx, ty) = (jx / l, jy / l);
                    }
                    else
                        (tx, ty) = (0.6, 0.8);
                    MapFamily.Step(a, ref x, ref y);
                    if (!(x * x + y * y < 1e6))
                    {
                        escaped = true;
                        break;
                    }
                }
                if (escaped)
                    escape++;
                else if (count > 0 && sum / count > 0)
                    chaotic++;
                else
                    stable++;
            }
        double total = nx * ny;
        return new PlaneShares(escape / total, stable / total, chaotic / total);
    }
}
