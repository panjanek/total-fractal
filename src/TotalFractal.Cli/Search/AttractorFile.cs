using System.Globalization;
using TotalFractal.Model;

namespace TotalFractal.Cli.Search;

/// <summary>One strange attractor found by "search --mode attractor".</summary>
/// <param name="Robust">Share of random nearby coefficient sets (at a fixed distance) that are still usable
/// attractors: high values move far without collapsing. NaN when not measured.</param>
public sealed record AttractorCandidate(string Id, double[] Coeffs, double Score, double Lyapunov, double Dimension,
                                        double Fill, double Robust, OrbitView Frame);

/// <summary>
/// attractors.csv - written by "search --mode attractor", read by "path --mode walk|loop|tour". Columns:
/// id, score, lyap, dim, fill, robust, cx, cy, hh, a1..aN (hh = half-height of the auto-framed view at 16:9; N = 12
/// or 20, one map family per file).
/// </summary>
public static class AttractorFile
{
    private static string Header(int count) => "id,score,lyap,dim,fill,robust,cx,cy,hh," + Coeffs.CsvColumns(count);

    public static void Write(string path, IEnumerable<AttractorCandidate> rows)
    {
        var list = rows.ToList();
        using var w = new StreamWriter(path);
        w.WriteLine(Header(Coeffs.SameCount(list.Select(c => c.Coeffs.Length), path)));
        foreach (AttractorCandidate c in list)
            w.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1:F4},{2:F4},{3:F3},{4:F3},{5},{6:G7},{7:G7},{8:G7},{9}",
                c.Id, c.Score, c.Lyapunov, c.Dimension, c.Fill,
                double.IsNaN(c.Robust) ? "" : c.Robust.ToString("F3", CultureInfo.InvariantCulture),
                c.Frame.Cx, c.Frame.Cy, c.Frame.HalfHeight,
                string.Join(",", c.Coeffs.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))));
    }

    /// <summary>Read one or more attractor files into an ID -> row map (later files win on duplicate IDs).</summary>
    public static Dictionary<string, AttractorCandidate> Read(IEnumerable<string> paths)
    {
        var result = new Dictionary<string, AttractorCandidate>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            if (!File.Exists(path))
                throw new CliException($"Attractor file not found: {path}");
            string[] header = File.ReadLines(path).First().Split(',');
            int Col(string name) => Array.IndexOf(header, name) is int i and >= 0
                ? i : throw new CliException($"{path}: missing column '{name}' - is this an attractors.csv from 'search --mode attractor'?");
            int id = Col("id"), score = Col("score"), lyap = Col("lyap"), dim = Col("dim"), fill = Col("fill"),
                robust = Col("robust"), cx = Col("cx"), cy = Col("cy"), hh = Col("hh"), a1 = Col("a1");
            int count = Coeffs.CsvCount(header, a1, path);
            foreach (string line in File.ReadLines(path).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                string[] c = line.Split(',');
                double D(int k) => c[k].Length == 0 ? double.NaN : double.Parse(c[k], CultureInfo.InvariantCulture);
                result[c[id]] = new AttractorCandidate(c[id], Enumerable.Range(a1, count).Select(D).ToArray(), D(score), D(lyap),
                    D(dim), D(fill), D(robust), new OrbitView(D(cx), D(cy), D(hh)));
            }
        }
        return result;
    }
}
