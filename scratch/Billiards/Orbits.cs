using static System.Math;

internal static class Orbits
{
    private const int n = 4096;

    // Use identical wall launches for the fixed experiments and the rounding sweep.
    // Every limit is a multiple of eight, so its growth includes the last renormalisation.
    private static (int[] first, double[][] rates) Analyze(Arena g, int[] limits)
    {
        var exponents = limits.Select(_ => new double[n]).ToArray();
        int[] first = new int[n];
        Parallel.For(0, n, i =>
        {
            double s = (i * .7548776662466927 + .181) % 1, p = 2 * ((i * .5698402909980532 + .813) % 1) - 1;
            var q = g.Sample(s, p);
            double w = 0, v = 1, log = 0;
            first[i] = limits[^1] + 1;
            for (int j = 1, l = 0; j <= limits[^1]; j++)
            {
                g.Hit(ref q);
                if (q.k != 0 && first[i] > j) first[i] = j;
                w += q.L * v;
                v -= 2 * q.k * w / q.speedIn;
                if (j % 8 == 0)
                {
                    double length = Sqrt(w * w + v * v);
                    log += Log(length);
                    w /= length;
                    v /= length;
                }
                if (j == limits[l]) exponents[l++][i] = log / j;
            }
        });
        foreach (var rates in exponents) Array.Sort(rates);
        return (first, exponents);
    }

    public static void Measure(string[] tables)
    {
        if (tables.Length == 0) throw new ArgumentException("Supply at least one table name.");
        double[] fractions = [0, .001, .005, .01, .025, .05, .1, .2, .3, .4, .5, .56,
            .6, .65, .7, .75, .8, .85, .9, .95, .98, .995, 1];
        Console.WriteLine("table,fraction,miss16,miss128,miss1024,low128,low1024,med128,med1024,high1024");
        foreach (string type in tables)
        foreach (double f in fractions)
        {
            var (first, rates) = Analyze(Lab.Table(type, f), [128, 1024]);
            double Miss(int stop) => first.Count(k => k > stop) / (double)n;
            double Low(double[] xs) => xs.Count(z => z < .02) / (double)n;
            Console.WriteLine($"{type},{f},{Miss(16):F4},{Miss(128):F4},{Miss(1024):F4}," +
                $"{Low(rates[0]):F4},{Low(rates[1]):F4},{rates[0][n / 2]:F5},{rates[1][n / 2]:F5},{rates[1][(int)(n * .9)]:F5}");
        }
    }

    // Compare the transported angle derivative to two nearby real trajectories.
    public static void Validate()
    {
        foreach (var test in new (string id, double f)[] { ("square", .01), ("square", .6), ("inside", .01), ("tilt", .56), ("oval", .9), ("wide", .02) })
        {
            var g = Lab.Table(test.id, test.f);
            double worst = 0;
            for (int i = 1; i <= 128; i++)
            {
                double s = (i * .7548776662466927 + .181) % 1, p = 2 * ((i * .5698402909980532 + .813) % 1) - 1;
                var q = g.Sample(s, p);
                double w = 0, u = 1;
                double eps = 1e-7;
                var left = g.Sample(s, Sin(Asin(p) - eps));
                var right = g.Sample(s, Sin(Asin(p) + eps));
                for (int j = 0; j < 3; j++)
                {
                    g.Hit(ref q);
                    g.Hit(ref left);
                    g.Hit(ref right);
                    w += q.L * u;
                    u -= 2 * q.k * w / q.speedIn;
                }
                double d = (right.v - left.v) * q.u - (right.u - left.u) * q.v;
                worst = Max(worst, Abs(u - d / (2 * eps)) / Max(1, Abs(u)));
            }
            if (!(worst < 1e-5)) throw new InvalidOperationException($"Angle derivative mismatch on {test.id} at {test.f}");
            Console.Error.WriteLine($"{test.id} {test.f} derivative check {worst:g3}");
        }
        Console.WriteLine("table,fraction,limit,avoided_curves,rate_below_0.02,samples,median_log_growth");
        foreach (var test in new (string id, double f)[] { ("square", .01), ("wide", .01), ("inside", .01), ("square", .6), ("oval", .9), ("oval", .98) })
        {
            int[] limits = [16, 128, 1024, 8192];
            var (first, exponents) = Analyze(Lab.Table(test.id, test.f), limits);
            for (int l = 0; l < limits.Length; l++)
            {
                Console.WriteLine($"{test.id},{test.f},{limits[l]},{first.Count(k => k > limits[l])},{exponents[l].Count(z => z < .02)},{n},{exponents[l][n / 2]:f6}");
            }
        }
    }
}
