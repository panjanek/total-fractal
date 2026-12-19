using System.Collections.Concurrent;
using System.Diagnostics;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Model;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal search --mode attractor: random coefficient sets, each followed for one long orbit on the CPU (all
/// cores). Priors: sprott (quadratic, [-range, range]^12), sprott3 (cubic: the same, cubic terms in
/// [-cubic-range, cubic-range], default range/2 - the best measured rate, ~1.6% chaotic), odd3 (cubic, linear and
/// cubic terms only: mirror-image attractor pairs, ~6% of maps with two or more attractors - for basins) and lift
/// (cubic: the attractors of a quadratic --library with small random cubic terms, default +-0.2). Keeps the chaotic ones (bounded, positive Lyapunov exponent), scores
/// them by correlation dimension and frame fill, optionally measures how robust each is to moving through
/// coefficient space, and writes attractors.csv plus a contact sheet of orbit-view thumbnails.
/// </summary>
public static class AttractorSearchCommand
{
    public static int Run(CliArgs a)
    {
        int n = a.Int("n", 300_000);
        int seed = a.Int("seed", 1);
        double range = a.Double("range", 1.2);
        MapFamily? familyArg = SearchCommand.Family(a);
        string prior = a.Str("prior", familyArg == MapFamily.Cubic ? "sprott3" : "sprott").Trim().ToLowerInvariant();
        MapFamily family = prior switch
        {
            "sprott" => MapFamily.Quadratic,
            "sprott3" or "odd3" or "lift" => MapFamily.Cubic,
            _ => throw new CliException("--prior for --mode attractor: sprott (quadratic), sprott3, odd3 or lift (cubic)."),
        };
        if (familyArg != null && familyArg != family)
            throw new CliException($"--prior {prior} samples {family.Name} maps, not {familyArg.Name}.");
        double cubicRange = a.Double("cubic-range", prior == "lift" ? 0.2 : range / 2);
        string? library = a.Str("library");
        int libraryTop = a.Int("library-top", 500);
        double aspect = a.Aspect("aspect", 16f / 9f);
        double dmin = a.Double("dmin", 0), dmax = a.Double("dmax", 3), fmin = a.Double("fmin", 0.05);
        int robustTop = a.Int("robust-top", 500);
        double robustRadius = a.Double("robust-radius", 0.15);
        int robustSamples = a.Int("robust-samples", 48);
        string rank = a.Str("rank", "score").ToLowerInvariant();
        int sheetCount = a.Int("sheet", 48);
        int thumbW = a.Int("thumb", 320);
        int colorMap = a.ColorMap("colormap", 6);
        string outDir = a.Required("out");
        a.EnsureAllUsed();
        if (n < 1 || range <= 0)
            throw new CliException("--n and --range must be positive.");
        if (rank is not ("score" or "robust"))
            throw new CliException("--rank must be score or robust.");
        if (rank == "robust" && robustTop < 1)
            throw new CliException("--rank robust needs --robust-top > 0.");
        if ((prior == "lift") != (library != null))
            throw new CliException("--prior lift and --library FILE (a quadratic attractors.csv) go together.");
        double[][] lib = library is null ? Array.Empty<double[]>() : Library(library, libraryTop);

        Directory.CreateDirectory(outDir);
        var sw = Stopwatch.StartNew();
        int escaped = 0, settled = 0;
        var found = new ConcurrentBag<AttractorCandidate>();
        Parallel.For(0, n, i =>
        {
            var rnd = new Random(seed * 1_000_003 + i); // per-sample stream: an ID always reproduces its coefficients
            double[] c = Sample(prior, rnd, i, range, cubicRange, lib);
            AttractorStats s = AttractorAnalysis.Analyze(c, aspect);
            if (!s.Bounded)
                Interlocked.Increment(ref escaped);
            else if (!s.Chaotic)
                Interlocked.Increment(ref settled);
            else
                found.Add(new AttractorCandidate($"{(prior == "sprott" ? "att" : prior)}-{seed}-{i}", c, s.Score, s.Lyapunov, s.Dimension, s.Fill, double.NaN, s.Frame));
        });
        var all = found.OrderByDescending(c => c.Score).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        string what = prior switch
        {
            "sprott" => $"random sets in [-{range}, {range}]^12",
            "sprott3" => $"random cubic sets in [-{range}, {range}]^12 x [-{cubicRange}, {cubicRange}]^8",
            "odd3" => $"random odd cubic sets (linear and cubic terms in [-{range}, {range}])",
            _ => $"lifted attractors ({lib.Length} from {library}, cubic terms in [-{cubicRange}, {cubicRange}])",
        };
        Console.WriteLine($"{n} {what} ({sw.Elapsed.TotalSeconds:F1}s): escape {100.0 * escaped / n:F1}%, " +
                          $"point/cycle {100.0 * settled / n:F1}%, chaotic {100.0 * all.Count / n:F2}% ({all.Count})");

        bool Pass(AttractorCandidate c) => c.Dimension >= dmin && c.Dimension <= dmax && c.Fill >= fmin;
        var picked = all.Where(Pass).ToList();
        Console.WriteLine($"{picked.Count} with dimension {dmin}..{dmax} and fill >= {fmin}");

        if (robustTop > 0 && picked.Count > 0)
        {
            var rsw = Stopwatch.StartNew();
            int m = Math.Min(robustTop, picked.Count);
            var robust = new double[m];
            Parallel.For(0, m, i => robust[i] = Robustness(picked[i].Coeffs, picked[i].Fill, aspect, robustRadius, robustSamples, i));
            for (int i = 0; i < m; i++)
                picked[i] = picked[i] with { Robust = robust[i] };
            Console.WriteLine($"robustness of the top {m} (share of {robustSamples} neighbours at distance {robustRadius} still usable, " +
                              $"{rsw.Elapsed.TotalSeconds:F1}s): median {Median(robust):F2}, >= 0.9: {robust.Count(r => r >= 0.9)}");
            if (rank == "robust")
                picked = picked.Take(m).OrderByDescending(c => c.Robust).ThenByDescending(c => c.Score).Concat(picked.Skip(m)).ToList();
        }

        string csv = Path.Combine(outDir, "attractors.csv");
        var pickedIds = picked.Select(c => c.Id).ToHashSet();
        AttractorFile.Write(csv, picked.Concat(all.Where(c => !pickedIds.Contains(c.Id))));
        Console.WriteLine($"wrote {csv} (filtered and ranked by {rank} first, then the other chaotic sets)");

        if (sheetCount > 0 && picked.Count > 0)
        {
            // lift: many of the best are variants of the same few library attractors; show the best of each.
            var top = (prior == "lift" ? picked.DistinctBy(c => int.Parse(c.Id[(c.Id.LastIndexOf('-') + 1)..]) % lib.Length) : picked)
                      .Take(sheetCount).ToList();
            int thumbH = Math.Max(16, (int)Math.Round(thumbW / aspect));
            var imgs = OrbitOutput.Thumbnails(top.Select(c => (OrbitOutput.Map(c.Coeffs), c.Frame, double.NaN)).ToList(), thumbW, thumbH, colorMap);
            string sheet = Path.Combine(outDir, "sheet.png");
            ContactSheet.SaveBgra(sheet, imgs, top.Select(Label).ToList(), thumbW, thumbH);
            Console.WriteLine($"wrote {sheet} (top {top.Count}; pick IDs for 'tfractal path --mode walk --key ...')");
        }
        return 0;
    }

    /// <summary>Sample <paramref name="i"/> of a prior, from its own random stream.</summary>
    private static double[] Sample(string prior, Random rnd, int i, double range, double cubicRange, double[][] lib)
    {
        double U(double r) => (rnd.NextDouble() * 2 - 1) * r;
        double[] c;
        switch (prior)
        {
            case "sprott":
                c = new double[MapFamily.Quadratic.Count];
                for (int k = 0; k < c.Length; k++)
                    c[k] = U(range);
                return c;
            case "sprott3":
                c = new double[MapFamily.Cubic.Count];
                for (int k = 0; k < c.Length; k++)
                    c[k] = U(k < MapFamily.Quadratic.Count ? range : cubicRange);
                return c;
            case "odd3":
                c = new double[MapFamily.Cubic.Count];
                foreach (int k in new[] { 1, 2, 7, 8 })
                    c[k] = U(range);
                for (int k = MapFamily.Quadratic.Count; k < c.Length; k++)
                    c[k] = U(range);
                return c;
            default: // lift
                c = MapFamily.Cubic.Lift(lib[i % lib.Length]);
                for (int k = MapFamily.Quadratic.Count; k < c.Length; k++)
                    c[k] = U(cubicRange);
                return c;
        }
    }

    /// <summary>The first <paramref name="top"/> quadratic attractors of an attractors.csv, in file order (best first).</summary>
    private static double[][] Library(string path, int top)
    {
        double[][] lib = AttractorFile.Read(new[] { path }).Values.Select(c => c.Coeffs).Take(Math.Max(1, top)).ToArray();
        if (lib.Length == 0)
            throw new CliException($"--library {path}: no attractors.");
        if (lib[0].Length != MapFamily.Quadratic.Count)
            throw new CliException($"--library {path}: lift takes quadratic attractors (12 coefficients), not {lib[0].Length}.");
        return lib;
    }

    private static string Label(AttractorCandidate c)
        => $"{c.Id}  D {c.Dimension:F2} F {c.Fill:F2} L {c.Lyapunov:F2}" + (double.IsNaN(c.Robust) ? "" : $" R {c.Robust:F2}");

    /// <summary>
    /// Share of random points at <paramref name="radius"/> (coefficient units) around <paramref name="c"/>
    /// that are still usable attractors. Robust attractors allow long walks and large loops.
    /// </summary>
    public static double Robustness(double[] c, double fill, double aspect, double radius, int samples, int seed)
    {
        var rnd = new Random(seed * 7919 + 17);
        var rule = OrbitPaths.DefaultRule(new AttractorStats(true, double.PositiveInfinity, 0, default, fill), minLyapunov: AttractorAnalysis.MinLyapunov);
        int ok = 0;
        for (int s = 0; s < samples; s++)
        {
            double[] d = OrbitPaths.RandomDirection(c.Length, rnd);
            var x = new double[c.Length];
            for (int k = 0; k < x.Length; k++)
                x[k] = c[k] + radius * d[k];
            if (rule.Accepts(AttractorAnalysis.Quick(x, aspect)))
                ok++;
        }
        return (double)ok / samples;
    }

    private static double Median(double[] v)
    {
        if (v.Length == 0)
            return double.NaN;
        var s = v.OrderBy(x => x).ToArray();
        return s[s.Length / 2];
    }
}
