using System.Globalization;
using TotalFractal.Model;

namespace TotalFractal.Cli;

/// <summary>
/// Parsing and formatting of a map's coefficients a1..aN on the command line and in files: 12 for a
/// quadratic map, 20 for a cubic one (see <see cref="MapFamily"/>).
/// </summary>
public static class Coeffs
{
    /// <summary>Names <see cref="Parse"/> takes instead of numbers.</summary>
    public static readonly string[] Presets = { "z2", "z3", "identity" };

    public static bool IsPreset(string s) => s.Trim().ToLowerInvariant() is "z2" or "example" or "z3" or "identity";

    /// <summary>
    /// "a1,...,aN" (invariant-culture floats, N = 12 or 20) or a preset name: "z2" (z^2 + c, c = 0 - the
    /// GUI default), "z3" (z^3 + c, c = 0, cubic) or "identity".
    /// </summary>
    public static PolyMap Parse(string s, string what = "--coeffs")
    {
        switch (s.Trim().ToLowerInvariant())
        {
            case "z2":
            case "example":
                return PolyMap.Example;
            case "z3":
                return PolyMap.Z3;
            case "identity":
                return PolyMap.Identity;
        }
        float[] v = CliArgs.ParseFloats(s, what);
        if (MapFamily.TryForCount(v.Length) is null)
            throw new CliException($"{what} expects {MapFamily.CountsText} (a1..aN, comma-separated), got {v.Length}.");
        return PolyMap.FromArray(v);
    }

    public static string Format(PolyMap map) => Format(map.ToArray());

    /// <summary>CSV column names "a1,...,aN" for maps with <paramref name="count"/> coefficients.</summary>
    public static string CsvColumns(int count) => string.Join(",", Enumerable.Range(1, count).Select(i => "a" + i));

    /// <summary>
    /// The coefficient count of a CSV file whose columns a1, a2, ... start at <paramref name="a1"/>: the run of
    /// consecutive aK columns, which must be a map family's count.
    /// </summary>
    public static int CsvCount(string[] header, int a1, string path)
    {
        int n = 0;
        while (a1 + n < header.Length && header[a1 + n] == "a" + (n + 1))
            n++;
        return MapFamily.TryForCount(n)?.Count
               ?? throw new CliException($"{path}: columns a1..a{n}; a map has {MapFamily.CountsText}.");
    }

    /// <summary>The coefficient count shared by <paramref name="counts"/> (one map family per file or take).</summary>
    public static int SameCount(IEnumerable<int> counts, string what, int empty = 12)
    {
        int[] distinct = counts.Distinct().ToArray();
        if (distinct.Length > 1)
            throw new CliException($"{what}: maps of different families ({string.Join(" and ", distinct.Select(n => MapFamily.ForCount(n).Name))}) cannot be mixed.");
        return distinct.Length == 0 ? empty : distinct[0];
    }

    public static string Format(IEnumerable<float> a)
        => string.Join(",", a.Select(v => v.ToString("G7", CultureInfo.InvariantCulture)));

    /// <summary>
    /// Read coefficient sets from a text file: one set per line, 12 or 20 comma-separated numbers, optionally
    /// preceded by a label and whitespace ("mykey 0.1,0.2,..."). Blank lines and '#' comments are skipped.
    /// </summary>
    public static List<(string id, PolyMap map)> ReadFile(string path)
    {
        if (!File.Exists(path))
            throw new CliException($"File not found: {path}");
        var result = new List<(string, PolyMap)>();
        int lineNo = 0;
        foreach (string raw in File.ReadLines(path))
        {
            lineNo++;
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;
            string id = $"{Path.GetFileNameWithoutExtension(path)}:{lineNo}";
            int sp = line.IndexOfAny(new[] { ' ', '\t' });
            if (sp > 0)
            {
                id = line[..sp];
                line = line[sp..].Trim();
            }
            result.Add((id, Parse(line, $"{path}:{lineNo}")));
        }
        return result;
    }
}
