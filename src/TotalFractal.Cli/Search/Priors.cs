using TotalFractal.Model;

namespace TotalFractal.Cli.Search;

/// <summary>
/// Sampling distributions over map coefficients, by family. Measured hit rates (fraction of samples scoring
/// &gt; 0.3, 2000 samples each).
/// <list type="bullet">
/// <item>Quadratic: wide 0%, sprott ~8-12%, nearz2 ~9-12%, norm ~4%. The GUI slider range ("wide") is kept
/// only for comparison: practically every sample escapes everywhere.</item>
/// <item>Cubic: nearz3, sprott3 and odd3 all ~10-11%, with the scorer unchanged (its picks look as good as
/// for quadratic maps). nearz3 gives dendritic, three-armed Julia-like sets; sprott3 the quadratic library's
/// shapes with extra folds; odd3 point-symmetric sets.</item>
/// </list>
/// </summary>
public static class Priors
{
    private static readonly (string Name, MapFamily Family)[] All =
    {
        ("sprott", MapFamily.Quadratic), ("nearz2", MapFamily.Quadratic), ("norm", MapFamily.Quadratic), ("wide", MapFamily.Quadratic),
        ("nearz3", MapFamily.Cubic), ("sprott3", MapFamily.Cubic), ("odd3", MapFamily.Cubic),
    };

    public static IEnumerable<string> Names => All.Select(p => p.Name);

    /// <summary>The priors a search of <paramref name="family"/> mixes when none is given.</summary>
    public static string Default(MapFamily family) => family == MapFamily.Cubic ? "nearz3,sprott3,odd3" : "sprott";

    // a1=0 cx, a2=1 x, a3=2 y, a4=3 x^2, a5=4 xy, a6=5 y^2 | a7=6 cy, a8=7 x, a9=8 y, a10=9 x^2, a11=10 xy, a12=11 y^2
    // cubic: a13..a16 = 12..15 (x^3, x^2 y, x y^2, y^3 in x') | a17..a20 = 16..19 (the same in y')
    private static readonly int[] ConstIdx = { 0, 6 };
    private static readonly int[] LinIdx = { 1, 2, 7, 8 };
    private static readonly int[] QuadIdx = { 3, 4, 5, 9, 10, 11 };
    private static readonly int[] CubicIdx = { 12, 13, 14, 15, 16, 17, 18, 19 };

    /// <summary>The family a prior samples.</summary>
    public static MapFamily FamilyOf(string name)
    {
        foreach (var p in All)
            if (p.Name == name)
                return p.Family;
        throw new CliException($"Unknown prior '{name}'. Choose from: {string.Join(", ", All.Select(p => $"{p.Name} ({p.Family.Name})"))}.");
    }

    public static void Validate(string name) => FamilyOf(name);

    public static PolyMap Sample(string prior, Random r)
    {
        float U(float lo, float hi) => lo + (hi - lo) * (float)r.NextDouble();
        float N() => (float)(Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()));
        var a = new float[FamilyOf(prior).Count];
        switch (prior)
        {
            case "sprott": // Sprott's strange-attractor search range: diverse, Julia-like and halo families
                for (int i = 0; i < 12; i++) a[i] = U(-1.2f, 1.2f);
                break;
            case "nearz2": // z^2 + c with non-conformal perturbations: classic Julia-like filigree
            {
                float[] z2 = PolyMap.Example.ToArray();
                Array.Copy(z2, a, 12);
                foreach (int i in QuadIdx) a[i] += 0.5f * N();
                foreach (int i in LinIdx) a[i] += 0.35f * N();
                foreach (int i in ConstIdx) a[i] = U(-1.5f, 1.5f);
                break;
            }
            case "norm": // scale gauge fixed: |quadratic part| = sqrt(6) like z^2+c
            {
                double s = 0;
                foreach (int i in QuadIdx) { a[i] = N(); s += a[i] * a[i]; }
                float k = (float)(Math.Sqrt(6) / Math.Sqrt(s));
                foreach (int i in QuadIdx) a[i] *= k;
                foreach (int i in LinIdx) a[i] = U(-1f, 1f);
                foreach (int i in ConstIdx) a[i] = U(-1.5f, 1.5f);
                break;
            }
            case "wide": // the GUI slider range [-10, 10]
                for (int i = 0; i < 12; i++) a[i] = U(-10, 10);
                break;
            case "nearz3": // z^3 + c, its cubic terms perturbed, plus small quadratic and linear terms
            {
                Array.Copy(PolyMap.Z3.ToArray(), a, 20);
                foreach (int i in CubicIdx) a[i] += 0.5f * N();
                foreach (int i in QuadIdx) a[i] = 0.4f * N();
                foreach (int i in LinIdx) a[i] = 0.35f * N();
                foreach (int i in ConstIdx) a[i] = U(-1.2f, 1.2f);
                break;
            }
            case "sprott3": // sprott's range, the cubic terms in half of it (the best measured attractor rate)
                for (int i = 0; i < 12; i++) a[i] = U(-1.2f, 1.2f);
                foreach (int i in CubicIdx) a[i] = U(-0.6f, 0.6f);
                break;
            case "odd3": // linear and cubic terms only: f(-z) = -f(z), point-symmetric pictures
                foreach (int i in LinIdx) a[i] = U(-1.2f, 1.2f);
                foreach (int i in CubicIdx) a[i] = U(-1.2f, 1.2f);
                break;
        }
        return PolyMap.FromArray(a);
    }
}
