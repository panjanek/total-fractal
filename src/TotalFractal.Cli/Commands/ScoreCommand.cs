using System.Globalization;
using TotalFractal.Cli.Search;
using TotalFractal.Model;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal score: metrics and auto-framed view for coefficient sets you already have (e.g. found in
/// the GUI), so you can check how the search would rate them and get a --view for "render".
/// </summary>
public static class ScoreCommand
{
    public static int Run(CliArgs a)
    {
        string? coeffs = a.Str("coeffs");
        string? keyfile = a.Str("keyfile");
        int maxIter = a.Int("maxiter", 2000);
        float aspect = a.Aspect("aspect", 16f / 9f);
        string? sheet = a.Str("sheet");
        a.EnsureAllUsed();

        var items = new List<(string id, QuadraticMap map)>();
        if (coeffs != null)
            items.Add(("coeffs", Coeffs.Parse(coeffs)));
        if (keyfile != null)
            items.AddRange(Coeffs.ReadFile(keyfile));
        if (items.Count == 0)
            throw new CliException("Give --coeffs a1,...,a12 and/or --keyfile file.txt.");

        using var scorer = new Scorer(aspect, maxIterations: maxIter);
        ScoredView[] res = scorer.Evaluate(items.Select(i => i.map).ToList(), keepImages: sheet != null);
        for (int i = 0; i < items.Count; i++)
        {
            ScoredView r = res[i];
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0}: {1}\n    --view {2:G6},{3:G6},{4:G6}",
                items[i].id, r.Metrics, r.Center.X, r.Center.Y, r.HalfHeight));
        }

        if (sheet != null)
        {
            ContactSheet.Save(sheet, res.Select(r => r.Image!).ToList(),
                items.Select((it, i) => $"{it.id} {res[i].Score:F2}").ToList(), scorer.Width, scorer.Height);
            Console.WriteLine($"wrote {sheet}");
        }
        return 0;
    }
}
