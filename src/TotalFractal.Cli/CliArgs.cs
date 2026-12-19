using System.Globalization;

namespace TotalFractal.Cli;

/// <summary>A user-facing command-line error: printed without a stack trace, exit code 2.</summary>
public sealed class CliException(string message) : Exception(message);

/// <summary>
/// Minimal parser for "tfractal &lt;command&gt; --name value --flag ...". Values may also be written as
/// --name=value. Every option a command reads is marked as used; <see cref="EnsureAllUsed"/> then
/// rejects anything left over, so a typo fails immediately instead of being silently ignored.
/// </summary>
public sealed class CliArgs
{
    private readonly Dictionary<string, string?> _options = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _used = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _positionals = new();
    private int _positionalsUsed;

    public string Command { get; }

    private CliArgs(string command) => Command = command;

    public static CliArgs Parse(string[] argv)
    {
        var a = new CliArgs(argv[0].ToLowerInvariant());
        int first = 1;
        // Positional arguments (a subcommand, a recipe file) come before the first option.
        while (first < argv.Length && !argv[first].StartsWith("--", StringComparison.Ordinal))
            a._positionals.Add(argv[first++]);
        for (int i = first; i < argv.Length; i++)
        {
            string tok = argv[i];
            if (!tok.StartsWith("--", StringComparison.Ordinal) || tok.Length < 3)
                throw new CliException($"Unexpected argument '{tok}'. Options look like --name value.");

            string name = tok[2..];
            string? value = null;
            int eq = name.IndexOf('=');
            if (eq >= 0)
            {
                value = name[(eq + 1)..];
                name = name[..eq];
            }
            else if (i + 1 < argv.Length && !argv[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                value = argv[++i];
            }

            if (a._options.ContainsKey(name))
                throw new CliException($"Option --{name} given more than once.");
            a._options[name] = value;
        }
        return a;
    }

    /// <summary>The next positional argument (before any option), or null if there is none.</summary>
    public string? Positional()
        => _positionalsUsed < _positionals.Count ? _positionals[_positionalsUsed++] : null;

    public string RequiredPositional(string what)
        => Positional() ?? throw new CliException($"Missing {what}.");

    public bool Has(string name)
    {
        _used.Add(name);
        return _options.ContainsKey(name);
    }

    public bool Flag(string name)
    {
        if (!Has(name))
            return false;
        string? v = _options[name];
        return v is null || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
    }

    public string? Str(string name)
    {
        if (!Has(name))
            return null;
        return _options[name] ?? throw new CliException($"Option --{name} needs a value.");
    }

    public string Str(string name, string fallback) => Str(name) ?? fallback;

    public string Required(string name) => Str(name) ?? throw new CliException($"Missing required option --{name}.");

    public int Int(string name, int fallback)
    {
        string? s = Str(name);
        if (s is null)
            return fallback;
        return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? v
            : throw new CliException($"--{name} expects an integer, got '{s}'.");
    }

    public float Float(string name, float fallback)
    {
        string? s = Str(name);
        if (s is null)
            return fallback;
        return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
            ? v
            : throw new CliException($"--{name} expects a number, got '{s}'.");
    }

    public double Double(string name, double fallback)
    {
        string? s = Str(name);
        if (s is null)
            return fallback;
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? v
            : throw new CliException($"--{name} expects a number, got '{s}'.");
    }

    /// <summary>Colour map as a name (magma, ice, ...) or a numeric id; see <see cref="TotalFractal.Rendering.Palettes"/>.</summary>
    public int ColorMap(string name, int fallback)
    {
        string? s = Str(name);
        if (s is null)
            return fallback;
        return TotalFractal.Rendering.Palettes.TryParse(s, out int id)
            ? id
            : throw new CliException($"Unknown --{name} '{s}'. Choose from: " +
                string.Join(", ", TotalFractal.Rendering.Palettes.All.Select(p => p.Name)) + $" (or 0-{TotalFractal.Rendering.Palettes.All.Count - 1}).");
    }

    /// <summary>Aspect ratio as "16:9" or a number such as 1.7778.</summary>
    public float Aspect(string name, float fallback)
    {
        string? s = Str(name);
        if (s is null)
            return fallback;
        string[] p = s.Split(':');
        if (p.Length == 2 &&
            float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float w) &&
            float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float h) && w > 0 && h > 0)
            return w / h;
        if (p.Length == 1 && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float r) && r > 0)
            return r;
        throw new CliException($"--{name} expects an aspect ratio like 16:9, got '{s}'.");
    }

    /// <summary>Comma-separated list of floats, e.g. --view 0,0,2.5.</summary>
    public float[]? Floats(string name, int expectedCount)
    {
        string? s = Str(name);
        if (s is null)
            return null;
        float[] v = ParseFloats(s, $"--{name}");
        if (v.Length != expectedCount)
            throw new CliException($"--{name} expects {expectedCount} comma-separated numbers, got {v.Length}.");
        return v;
    }

    public static float[] ParseFloats(string s, string what)
    {
        string[] parts = s.Split(',', StringSplitOptions.TrimEntries);
        var v = new float[parts.Length];
        for (int k = 0; k < parts.Length; k++)
            if (!float.TryParse(parts[k], NumberStyles.Float, CultureInfo.InvariantCulture, out v[k]))
                throw new CliException($"{what}: '{parts[k]}' is not a number.");
        return v;
    }

    /// <summary>Throw if the user passed an option this command never read (typo or wrong command).</summary>
    public void EnsureAllUsed()
    {
        if (_positionalsUsed < _positionals.Count)
            throw new CliException($"Unexpected argument '{_positionals[_positionalsUsed]}'. Options look like --name value.");
        var unknown = _options.Keys.Where(k => !_used.Contains(k)).ToList();
        if (unknown.Count > 0)
            throw new CliException($"Unknown option(s) for '{Command}': " + string.Join(", ", unknown.Select(k => "--" + k)));
    }
}
