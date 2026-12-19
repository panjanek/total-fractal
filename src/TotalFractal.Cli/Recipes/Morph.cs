using System.Numerics;

namespace TotalFractal.Cli.Recipes;

/// <summary>
/// A degree morph: f_b(z) = (1 - b) z^2 + b z^3 + c, the blend b going from z^2 + c (b = 0) to z^3 + c (b = 1).
/// A straight line between the two maps keeps c fixed, and the Julia set usually breaks into dust half way,
/// because c leaves the blended family's connectedness locus. Here c is chosen every frame so that f_b has a
/// fixed point z* with the multiplier f_b'(z*) = lambda = radius e^(i angle): with |lambda| &lt; 1 the fixed
/// point attracts a critical orbit, and the set keeps its shape (a connected set around the basin, with the
/// arms that lambda's angle gives) through the whole morph. At b = 0, c runs along the Mandelbrot set's main
/// cardioid as lambda turns.
/// </summary>
/// <remarks>
/// f_b'(z) = lambda has two roots, z = lambda / (p +- sqrt(p^2 + 3 b lambda)) with p = 1 - b; the morph follows
/// one from frame to frame (the root nearer the previous frame's), starting from the one that is lambda / 2
/// at b = 0. Then c = z* - p z*^2 - b z*^3.
/// </remarks>
public sealed record ResolvedMorph(ValueCurve Blend, ValueCurve Radius, ValueCurve Angle)
{
    /// <summary>The coefficients of every frame (t = frame / fps), with the fixed point followed from frame 0.</summary>
    public List<double[]> Coeffs(int frames, double fps)
    {
        var list = new List<double[]>(frames);
        Complex? z = null;
        for (int f = 0; f < frames; f++)
        {
            double t = f / fps, b = Blend.At(t);
            z = FixedPoint(b, Multiplier(t), z);
            list.Add(Map(b, z.Value));
        }
        return list;
    }

    public Complex Multiplier(double t) => Complex.FromPolarCoordinates(Radius.At(t), Angle.At(t) * Math.PI / 180);

    /// <summary>The point where f_b' = <paramref name="lambda"/> nearest to <paramref name="previous"/> (none: the principal root).</summary>
    public static Complex FixedPoint(double b, Complex lambda, Complex? previous)
    {
        double p = 1 - b;
        Complex s = Complex.Sqrt(p * p + 3 * b * lambda);
        Complex near = p + s == Complex.Zero ? Complex.Zero : lambda / (p + s); // lambda / 2 at b = 0
        if (previous is not { } prev || b < 1e-12)
            return near;
        Complex other = (-p - s) / (3 * b);
        return Complex.Abs(other - prev) < Complex.Abs(near - prev) ? other : near;
    }

    /// <summary>The 20 coefficients of f_b with the fixed point <paramref name="z"/> (c = z - p z^2 - b z^3).</summary>
    public static double[] Map(double b, Complex z)
    {
        double p = 1 - b;
        Complex c = z - p * z * z - b * z * z * z;
        var a = new double[20];
        a[0] = c.Real;
        a[6] = c.Imaginary;
        a[3] = p;           // p (x^2 - y^2)
        a[5] = -p;
        a[10] = 2 * p;      // p 2xy
        a[12] = b;          // b (x^3 - 3 x y^2)
        a[14] = -3 * b;
        a[17] = 3 * b;      // b (3 x^2 y - y^3)
        a[19] = -b;
        return a;
    }

    public string Describe() => $"degree blend {Blend} (0 = z^2 + c, 1 = z^3 + c), fixed point multiplier {Radius} at {Angle} deg";
}
