using TotalFractal.Model;

namespace TotalFractal.Cli.Search;

/// <summary>
/// Sampling distributions over the 12 coefficients of the quadratic map. Measured hit rates (fraction of
/// samples scoring &gt; 0.3, 2000 samples each): wide 0%, sprott ~8%, nearz2 ~9%, norm ~4%. The GUI slider
/// range ("wide") is kept only for comparison - practically every sample escapes everywhere.
/// </summary>
public static class Priors
{
    public static readonly string[] Names = { "sprott", "nearz2", "norm", "wide" };

    // a1=0 cx, a2=1 x, a3=2 y, a4=3 x^2, a5=4 xy, a6=5 y^2 | a7=6 cy, a8=7 x, a9=8 y, a10=9 x^2, a11=10 xy, a12=11 y^2
    private static readonly int[] ConstIdx = { 0, 6 };
    private static readonly int[] LinIdx = { 1, 2, 7, 8 };
    private static readonly int[] QuadIdx = { 3, 4, 5, 9, 10, 11 };

    public static void Validate(string name)
    {
        if (!Names.Contains(name))
            throw new CliException($"Unknown prior '{name}'. Choose from: {string.Join(", ", Names)}.");
    }

    public static PolyMap Sample(string prior, Random r)
    {
        float U(float lo, float hi) => lo + (hi - lo) * (float)r.NextDouble();
        float N() => (float)(Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()));
        var a = new float[12];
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
            default:
                Validate(prior);
                break;
        }
        return PolyMap.FromArray(a);
    }
}
