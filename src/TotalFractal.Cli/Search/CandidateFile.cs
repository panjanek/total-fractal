using System.Globalization;
using OpenTK.Mathematics;
using TotalFractal.Model;

namespace TotalFractal.Cli.Search;

/// <summary>One search result row: an ID to refer to it by, its coefficients, score and framing.</summary>
public sealed record Candidate(string Id, PolyMap Map, Metrics Metrics, Vector2 Center, float HalfHeight);

/// <summary>
/// candidates.csv - written by "search", read by "path". Columns:
/// id, score, family, fin, edge, dim, speckle, levels, contour, cx, cy, hh, a1..aN (N = 12 or 20, one map family per file).
/// </summary>
public static class CandidateFile
{
    private static string Header(int count) => "id," + Metrics.CsvHeader + ",cx,cy,hh," + Coeffs.CsvColumns(count);

    public static void Write(string path, IEnumerable<Candidate> rows)
    {
        var list = rows.ToList();
        using var w = new StreamWriter(path);
        w.WriteLine(Header(Coeffs.SameCount(list.Select(c => c.Map.Count), path)));
        foreach (Candidate c in list)
            w.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:G6},{3:G6},{4:G6},{5}",
                c.Id, c.Metrics.ToCsv(), c.Center.X, c.Center.Y, c.HalfHeight, Coeffs.Format(c.Map)));
    }

    /// <summary>Read one or more candidate files into an ID -> row map (later files win on duplicate IDs).</summary>
    public static Dictionary<string, Candidate> Read(IEnumerable<string> paths)
    {
        var result = new Dictionary<string, Candidate>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            if (!File.Exists(path))
                throw new CliException($"Candidates file not found: {path}");
            string[] header = File.ReadLines(path).First().Split(',');
            int Col(string name) => Array.IndexOf(header, name) is int i and >= 0
                ? i : throw new CliException($"{path}: missing column '{name}'.");
            int id = Col("id"), score = Col("score"), cx = Col("cx"), cy = Col("cy"), hh = Col("hh"), a1 = Col("a1");
            int count = Coeffs.CsvCount(header, a1, path);
            foreach (string line in File.ReadLines(path).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                string[] c = line.Split(',');
                float F(int k) => float.Parse(c[k], CultureInfo.InvariantCulture);
                var map = PolyMap.FromArray(Enumerable.Range(a1, count).Select(F).ToArray());
                // Only the score survives the round trip; the path builder re-scores what it needs.
                var m = new Metrics(0, 0, 0, 0, 0, 0, F(score), 0);
                result[c[id]] = new Candidate(c[id], map, m, new Vector2(F(cx), F(cy)), F(hh));
            }
        }
        return result;
    }
}
