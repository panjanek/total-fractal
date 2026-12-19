using System.Diagnostics;
using TotalFractal.Cli.Search;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal search: sample the coefficient space of quadratic (12-D) or cubic (20-D) maps, auto-frame and score
/// every sample on the GPU, write all of them to candidates.csv (best first) and the best ones to a contact
/// sheet with IDs.
/// </summary>
public static class SearchCommand
{
    public static int Run(CliArgs a)
    {
        string mode = a.Str("mode", "escape").ToLowerInvariant();
        if (mode == "attractor")
            return AttractorSearchCommand.Run(a);
        if (mode != "escape")
            throw new CliException("--mode must be escape (default) or attractor.");
        MapFamily? family = Family(a);
        string[] priors = a.Str("prior", Priors.Default(family ?? MapFamily.Quadratic))
                           .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (string p in priors)
            Priors.Validate(p);
        family ??= Priors.FamilyOf(priors[0]);
        if (priors.FirstOrDefault(p => Priors.FamilyOf(p) != family) is { } other)
            throw new CliException($"--prior {other} samples {Priors.FamilyOf(other).Name} maps; a search writes maps of one family ({family.Name}).");
        int n = a.Int("n", 5000);
        int seed = a.Int("seed", 1);
        int maxIter = a.Int("maxiter", 2000);
        float aspect = a.Aspect("aspect", 16f / 9f);
        int sheetCount = a.Int("sheet", 64);
        int thumbW = a.Int("thumb", 256);
        string outDir = a.Required("out");
        a.EnsureAllUsed();
        if (n < 1)
            throw new CliException("--n must be positive.");

        Directory.CreateDirectory(outDir);
        var sw = Stopwatch.StartNew();
        var rnd = new Random(seed);
        var ids = new string[n];
        var maps = new PolyMap[n];
        for (int i = 0; i < n; i++)
        {
            string prior = priors[i % priors.Length];
            ids[i] = $"{prior}-{seed}-{i}";
            maps[i] = Priors.Sample(prior, rnd);
        }

        using var scorer = new Scorer(aspect, maxIterations: maxIter);
        var results = new ScoredView[n];
        const int chunk = 2048;
        for (int start = 0; start < n; start += chunk)
        {
            int len = Math.Min(chunk, n - start);
            ScoredView[] part = scorer.Evaluate(new ArraySegment<PolyMap>(maps, start, len));
            Array.Copy(part, 0, results, start, len);
            Console.Write($"\rscored {start + len}/{n}  ({sw.Elapsed.TotalSeconds:F0}s)");
        }
        Console.WriteLine();

        var order = Enumerable.Range(0, n).OrderByDescending(i => results[i].Score).ToList();
        string csv = Path.Combine(outDir, "candidates.csv");
        CandidateFile.Write(csv, order.Select(i => new Candidate(ids[i], maps[i], results[i].Metrics, results[i].Center, results[i].HalfHeight)));

        int good = results.Count(r => r.Score > 0.3f);
        int julia = results.Count(r => r.Score > 0.3f && r.Metrics.Family == "julia");
        Console.WriteLine($"{n} {(family == MapFamily.Quadratic ? "" : family.Name + " ")}samples ({string.Join("+", priors)}), {good} scored > 0.3 ({100.0 * good / n:F1}%: " +
                          $"{julia} julia, {good - julia} halo) in {sw.Elapsed.TotalSeconds:F1}s");
        Console.WriteLine($"wrote {csv}");

        if (sheetCount > 0)
        {
            // Alternate the two families (each best-first) so neither crowds the other off the sheet - many
            // halo maps tie at the halo score's 0.9 cap. Then re-evaluate at thumbnail size in their
            // framed views for a legible sheet.
            var top = Interleave(
                    order.Where(i => results[i].Score > 0 && results[i].Metrics.Family == "julia").ToList(),
                    order.Where(i => results[i].Score > 0 && results[i].Metrics.Family == "halo").ToList())
                .Take(sheetCount).ToList();
            int thumbH = Math.Max(16, (int)Math.Round(thumbW / aspect));
            using var thumbs = new EscapeBatchEvaluator(thumbW, thumbH, maxIter);
            float[][] imgs = thumbs.Evaluate(top.Select(i => (maps[i], Scorer.ViewRect(results[i].Center, results[i].HalfHeight, aspect))).ToList());
            string sheet = Path.Combine(outDir, "sheet.png");
            ContactSheet.Save(sheet, imgs, top.Select(i => $"{ids[i]}  {results[i].Score:F2} {results[i].Metrics.Family}").ToList(), thumbW, thumbH);
            Console.WriteLine($"wrote {sheet} (top {top.Count}; pick IDs for 'tfractal path --keys ...')");
        }
        return 0;
    }

    /// <summary>--family quadratic|cubic, or null when not given.</summary>
    public static MapFamily? Family(CliArgs a)
    {
        string? s = a.Str("family");
        return s is null ? null : MapFamily.TryByName(s) ?? throw new CliException($"--family must be one of: {MapFamily.NamesText}.");
    }

    private static IEnumerable<int> Interleave(List<int> a, List<int> b)
    {
        for (int k = 0; k < Math.Max(a.Count, b.Count); k++)
        {
            if (k < a.Count) yield return a[k];
            if (k < b.Count) yield return b[k];
        }
    }
}
