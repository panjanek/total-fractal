namespace TotalFractal.Model;

/// <summary>
/// A map's coefficients in single precision, as the GPU takes them: a1..aN in 0-based order, N = 12
/// (quadratic) or 20 (cubic), the family following from the count (see <see cref="MapFamily"/>).
/// Immutable.
/// </summary>
public sealed class PolyMap
{
    private readonly float[] _a;

    public MapFamily Family { get; }

    public int Count => _a.Length;

    private PolyMap(float[] a)
    {
        Family = MapFamily.ForCount(a.Length);
        _a = a;
    }

    /// <summary>x' = x, y' = y. Plumbing sanity check: the grid stays a straight grid.</summary>
    public static PolyMap Identity => FromArray(new float[] { 0, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0 });

    /// <summary>
    /// The complex squaring map z' = z^2 + c (z = x + iy, c = a1 + i*a7):
    ///   x' = x^2 - y^2 + a1,  y' = 2 x y + a7  -> a4 = 1, a6 = -1, a11 = 2, rest 0.
    /// Default map: the escape panel renders the exact Julia set for c = (a1, a7), and selecting
    /// the a1-a7 coefficient pair renders the exact classic Mandelbrot set (seed z0 = 0).
    /// </summary>
    public static PolyMap Example => FromArray(new float[] { 0, 0, 0, 1, 0, -1, 0, 0, 0, 0, 2, 0 });

    /// <summary>
    /// The complex cubing map z' = z^3 + c (c = a1 + i*a7), a cubic map:
    ///   x' = x^3 - 3 x y^2 + a1,  y' = 3 x^2 y - y^3 + a7  -> a13 = 1, a15 = -3, a18 = 3, a20 = -1, rest 0.
    /// Its a1-a7 plane is the cubic Multibrot set (two lobes), its Julia sets have three-fold symmetry.
    /// </summary>
    public static PolyMap Z3 => FromArray(new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, -3, 0, 0, 3, 0, -1 });

    /// <summary>This map as a map of <paramref name="family"/> (zeros for the terms it lacks).</summary>
    public PolyMap Lift(MapFamily family) => family == Family ? this : FromArray(family.Lift(ToDoubles()));

    /// <summary>A map from its coefficients a1..aN (0-based array order); the count picks the family.</summary>
    public static PolyMap FromArray(IReadOnlyList<float> a) => new(a.ToArray());

    /// <summary>A map from double-precision coefficients, rounded to float.</summary>
    public static PolyMap FromArray(IReadOnlyList<double> a) => new(a.Select(v => (float)v).ToArray());

    /// <summary>The coefficients a1..aN as a new array (0-based order).</summary>
    public float[] ToArray() => (float[])_a.Clone();

    /// <summary>The coefficients widened to double.</summary>
    public double[] ToDoubles() => _a.Select(v => (double)v).ToArray();

    /// <summary>Coefficient a(i+1) by 0-based index.</summary>
    public float this[int i] => _a[i];
}
