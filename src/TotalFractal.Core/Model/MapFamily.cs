using System.Runtime.CompilerServices;

namespace TotalFractal.Model;

/// <summary>
/// A family of polynomial maps of the plane, (x, y) -> (x', y'), by degree. The coefficients come in
/// blocks of rising degree, so a map of one family is a map of every higher family with the higher blocks
/// zero, and a1..a12 mean the same in every family:
/// <code>
///   quadratic (degree 2, 12 coefficients, Sprott form):
///     x' = a1 + a2 x + a3 y + a4 x^2 + a5 x y + a6 y^2
///     y' = a7 + a8 x + a9 y + a10 x^2 + a11 x y + a12 y^2
///   cubic (degree 3, 20 coefficients) adds
///     x' += a13 x^3 + a14 x^2 y + a15 x y^2 + a16 y^3
///     y' += a17 x^3 + a18 x^2 y + a19 x y^2 + a20 y^3
/// </code>
/// A coefficient vector's length names its family (<see cref="ForCount"/>). The step and its Jacobian are
/// written twice, in the same term order: here (CPU, double) and in map.glsl (GPU, float), which a shader
/// includes and the loader configures for the family a program is built for (<see cref="GlslDefines"/>).
/// </summary>
public sealed class MapFamily
{
    public static readonly MapFamily Quadratic = new("quadratic", 2);
    public static readonly MapFamily Cubic = new("cubic", 3);

    public static IReadOnlyList<MapFamily> All { get; } = new[] { Quadratic, Cubic };

    /// <summary>The most coefficients a map of any family has.</summary>
    public static int MaxCount => All.Max(f => f.Count);

    public string Name { get; }
    public int Degree { get; }

    /// <summary>Coefficients: (degree + 1)(degree + 2), all monomials up to the degree in x' and in y'.</summary>
    public int Count { get; }

    private MapFamily(string name, int degree)
    {
        Name = name;
        Degree = degree;
        Count = (degree + 1) * (degree + 2);
    }

    /// <summary>The family whose maps have <paramref name="count"/> coefficients, or null.</summary>
    public static MapFamily? TryForCount(int count) => All.FirstOrDefault(f => f.Count == count);

    /// <summary>The family whose maps have <paramref name="count"/> coefficients.</summary>
    public static MapFamily ForCount(int count)
        => TryForCount(count) ?? throw new ArgumentException($"A map has {CountsText}, not {count}.", nameof(count));

    /// <summary>The family of a coefficient vector.</summary>
    public static MapFamily Of(IReadOnlyCollection<double> a) => ForCount(a.Count);

    /// <summary>The family named <paramref name="name"/> ("quadratic", "cubic"; case ignored), or null.</summary>
    public static MapFamily? TryByName(string? name)
        => All.FirstOrDefault(f => string.Equals(f.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>"quadratic, cubic", for messages.</summary>
    public static string NamesText => string.Join(", ", All.Select(f => f.Name));

    /// <summary>
    /// <paramref name="a"/> as a map of this family: the same map, with zeros for the higher-degree terms it
    /// lacks. A map of a higher family than this one cannot be lowered (ArgumentException).
    /// </summary>
    public double[] Lift(IReadOnlyList<double> a)
    {
        if (a.Count > Count)
            throw new ArgumentException($"A {ForCount(a.Count).Name} map is not a {Name} map.", nameof(a));
        var r = new double[Count];
        for (int i = 0; i < a.Count; i++)
            r[i] = a[i];
        return r;
    }

    /// <summary>"12 (quadratic) or 20 (cubic) coefficients", for messages.</summary>
    public static string CountsText => string.Join(" or ", All.Select(f => $"{f.Count} ({f.Name})")) + " coefficients";

    /// <summary>The lines that configure map.glsl for this family.</summary>
    public string GlslDefines => $"#define MAP_N {Count}\n#define MAP_DEGREE {Degree}\n#define MAP_DEGREE_F {Degree}.0\n";

    public override string ToString() => Name;

    /// <summary>One step of map <paramref name="a"/> (its length picks the family) from (x, y), in double precision.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Step(double[] a, ref double x, ref double y)
    {
        double nx = a[0] + a[1] * x + a[2] * y + a[3] * x * x + a[4] * x * y + a[5] * y * y;
        double ny = a[6] + a[7] * x + a[8] * y + a[9] * x * x + a[10] * x * y + a[11] * y * y;
        if (a.Length > 12)
        {
            nx += a[12] * x * x * x + a[13] * x * x * y + a[14] * x * y * y + a[15] * y * y * y;
            ny += a[16] * x * x * x + a[17] * x * x * y + a[18] * x * y * y + a[19] * y * y * y;
        }
        x = nx;
        y = ny;
    }

    /// <summary>The Jacobian of map <paramref name="a"/> at (x, y): j11 = dx'/dx, j12 = dx'/dy, j21 = dy'/dx, j22 = dy'/dy.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Jacobian(double[] a, double x, double y, out double j11, out double j12, out double j21, out double j22)
    {
        j11 = a[1] + 2 * a[3] * x + a[4] * y;
        j12 = a[2] + a[4] * x + 2 * a[5] * y;
        j21 = a[7] + 2 * a[9] * x + a[10] * y;
        j22 = a[8] + a[10] * x + 2 * a[11] * y;
        if (a.Length > 12)
        {
            j11 += 3 * a[12] * x * x + 2 * a[13] * x * y + a[14] * y * y;
            j12 += a[13] * x * x + 2 * a[14] * x * y + 3 * a[15] * y * y;
            j21 += 3 * a[16] * x * x + 2 * a[17] * x * y + a[18] * y * y;
            j22 += a[17] * x * x + 2 * a[18] * x * y + 3 * a[19] * y * y;
        }
    }

    /// <summary>J v for the Jacobian of map <paramref name="a"/> at (x, y).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (double x, double y) JacobianTimes(double[] a, double x, double y, double vx, double vy)
    {
        Jacobian(a, x, y, out double j11, out double j12, out double j21, out double j22);
        return (j11 * vx + j12 * vy, j21 * vx + j22 * vy);
    }
}
