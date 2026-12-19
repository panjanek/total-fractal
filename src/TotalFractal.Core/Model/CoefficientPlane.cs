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
    /// Centre of the critical conic det J = 0 of map <paramref name="a"/>: the start point of every pixel's
    /// orbit (critical.glsl does the same per pixel on the GPU). (0, 0) for z^2 + c. Maps of higher degree use
    /// the conic of their quadratic part, as critical.glsl does.
    /// </summary>
    public static (double x, double y) CriticalPoint(IReadOnlyList<double> a)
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
