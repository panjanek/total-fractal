using System.Globalization;
using TotalFractal.Model;

namespace TotalFractal.Cli;

/// <summary>Parsing and formatting of the 12 coefficients a1..a12 on the command line and in files.</summary>
public static class Coeffs
{
    /// <summary>
    /// "a1,...,a12" (invariant-culture floats) or a preset name: "z2" (z^2 + c, c = 0 - the GUI
    /// default) or "identity".
    /// </summary>
    public static QuadraticMap Parse(string s, string what = "--coeffs")
    {
        switch (s.Trim().ToLowerInvariant())
        {
            case "z2":
            case "example":
                return QuadraticMap.Example;
            case "identity":
                return QuadraticMap.Identity;
        }
        float[] v = CliArgs.ParseFloats(s, what);
        if (v.Length != 12)
            throw new CliException($"{what} expects 12 comma-separated coefficients (a1..a12), got {v.Length}.");
        return QuadraticMap.FromArray(v);
    }

    public static string Format(QuadraticMap map) => Format(map.ToArray());

    public static string Format(IEnumerable<float> a)
        => string.Join(",", a.Select(v => v.ToString("G7", CultureInfo.InvariantCulture)));

    /// <summary>
    /// Read coefficient sets from a text file: one set per line, 12 comma-separated numbers, optionally
    /// preceded by a label and whitespace ("mykey 0.1,0.2,..."). Blank lines and '#' comments are skipped.
    /// </summary>
    public static List<(string id, QuadraticMap map)> ReadFile(string path)
    {
        if (!File.Exists(path))
            throw new CliException($"File not found: {path}");
        var result = new List<(string, QuadraticMap)>();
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
