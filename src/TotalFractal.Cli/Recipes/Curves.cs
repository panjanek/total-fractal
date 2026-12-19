using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Recipes;

/// <summary>
/// A number that may change over the take: a plain constant, or keys [[t, value], ...] in seconds with an
/// ease between them - "smooth" (eased in and out at every key; the default), "linear", "spline" (monotone
/// cubic through the keys: no stop at keys, no overshoot) or "step". Before the first key the value is the
/// first key's, after the last the last key's.
/// </summary>
[JsonConverter(typeof(ValueCurveConverter))]
public sealed class ValueCurve
{
    public static readonly string[] Eases = { "smooth", "linear", "spline", "step" };

    public double[] T { get; init; } = Array.Empty<double>();
    public double[] V { get; init; } = Array.Empty<double>();
    public string Ease { get; init; } = "smooth";

    /// <summary>True when written as a plain number.</summary>
    public bool IsConstant => T.Length == 0;

    private double[]? _m; // spline tangents

    public static ValueCurve Constant(double v) => new() { V = new[] { v } };

    public static implicit operator ValueCurve(double v) => Constant(v);

    public double Min => V.Min();
    public double Max => V.Max();

    public double At(double t)
    {
        if (IsConstant)
            return V[0];
        int n = T.Length;
        if (n == 1 || t <= T[0])
            return V[0];
        if (t >= T[n - 1])
            return V[n - 1];
        int k = 0;
        while (T[k + 1] < t)
            k++;
        double h = T[k + 1] - T[k], u = (t - T[k]) / h;
        switch (Ease)
        {
            case "step":
                return V[k];
            case "linear":
                return V[k] + (V[k + 1] - V[k]) * u;
            case "spline":
                _m ??= MonotoneTangents();
                double u2 = u * u, u3 = u2 * u;
                return (2 * u3 - 3 * u2 + 1) * V[k] + (u3 - 2 * u2 + u) * h * _m[k] + (-2 * u3 + 3 * u2) * V[k + 1] + (u3 - u2) * h * _m[k + 1];
            default:
                return V[k] + (V[k + 1] - V[k]) * u * u * (3 - 2 * u);
        }
    }

    /// <summary>Fritsch-Carlson tangents: the interpolant is monotone wherever the keys are.</summary>
    private double[] MonotoneTangents()
    {
        int n = T.Length;
        var d = new double[n - 1];
        for (int k = 0; k < n - 1; k++)
            d[k] = (V[k + 1] - V[k]) / (T[k + 1] - T[k]);
        var m = new double[n];
        m[0] = d[0];
        m[n - 1] = d[n - 2];
        for (int k = 1; k < n - 1; k++)
            m[k] = d[k - 1] * d[k] <= 0 ? 0 : (d[k - 1] + d[k]) / 2;
        for (int k = 0; k < n - 1; k++)
        {
            if (d[k] == 0)
            {
                m[k] = m[k + 1] = 0;
                continue;
            }
            double a = m[k] / d[k], b = m[k + 1] / d[k], s = a * a + b * b;
            if (s > 9)
            {
                double tau = 3 / Math.Sqrt(s);
                m[k] = tau * a * d[k];
                m[k + 1] = tau * b * d[k];
            }
        }
        return m;
    }

    /// <summary>Checks key order and that every key value lies in [min, max] (the eases never leave the key range).</summary>
    public void Validate(string what, double min, double max, bool minExclusive = false)
    {
        for (int k = 1; k < T.Length; k++)
            if (T[k] <= T[k - 1])
                throw new CliException($"{what}: key times must increase ({T[k - 1]} then {T[k]}).");
        if (T.Length > 0 && T[0] < 0)
            throw new CliException($"{what}: key times must be >= 0.");
        if (!Eases.Contains(Ease))
            throw new CliException($"{what}: ease must be one of {string.Join(", ", Eases)} (got '{Ease}').");
        foreach (double v in V)
            if (!double.IsFinite(v) || v > max || (minExclusive ? v <= min : v < min))
                throw new CliException($"{what}: {v} is out of range ({(minExclusive ? ">" : ">=")} {min}{(max < double.MaxValue ? $", <= {max}" : "")}).");
    }

    public override string ToString()
        => IsConstant ? V[0].ToString("0.###", CultureInfo.InvariantCulture)
            : string.Join(" -> ", T.Zip(V, (t, v) => $"{v.ToString("0.###", CultureInfo.InvariantCulture)} @ {t.ToString("0.##", CultureInfo.InvariantCulture)}s")) + $" ({Ease})";
}

/// <summary>A number, or {"keys": [[t, v], ...], "ease": ...}.</summary>
public sealed class ValueCurveConverter : JsonConverter<ValueCurve>
{
    public override ValueCurve Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
            return ValueCurve.Constant(reader.GetDouble());
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("expected a number or {\"keys\": [[t, value], ...], \"ease\": \"smooth\"}");
        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        var t = new List<double>();
        var v = new List<double>();
        string ease = "smooth";
        foreach (JsonProperty p in doc.RootElement.EnumerateObject())
            KeySpecConverter.Field(p, "curve", () =>
            {
                switch (p.Name)
                {
                    case "keys":
                        foreach (JsonElement k in p.Value.EnumerateArray())
                        {
                            if (k.ValueKind != JsonValueKind.Array || k.GetArrayLength() != 2)
                                throw new JsonException("curve keys are [t, value] pairs");
                            t.Add(k[0].GetDouble());
                            v.Add(k[1].GetDouble());
                        }
                        break;
                    case "ease":
                        ease = p.Value.GetString() ?? "smooth";
                        break;
                    default:
                        throw new JsonException($"unknown curve property '{p.Name}' (a curve object has keys, ease)");
                }
            });
        if (t.Count == 0)
            throw new JsonException("a curve needs at least one key [t, value]");
        return new ValueCurve { T = t.ToArray(), V = v.ToArray(), Ease = ease };
    }

    public override void Write(Utf8JsonWriter writer, ValueCurve value, JsonSerializerOptions options)
    {
        if (value.IsConstant)
        {
            writer.WriteNumberValue(value.V[0]);
            return;
        }
        writer.WriteStartObject();
        writer.WriteStartArray("keys");
        for (int k = 0; k < value.T.Length; k++)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.T[k]);
            writer.WriteNumberValue(value.V[k]);
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
        writer.WriteString("ease", value.Ease);
        writer.WriteEndObject();
    }
}

/// <summary>
/// A colour map, or keys [[t, "name"], ...]: between two keys with different maps the picture
/// cross-fades from one to the other over the whole interval (add a key with the same map to shorten
/// it), eased by "smooth" (default) or "linear".
/// </summary>
[JsonConverter(typeof(PaletteSpecConverter))]
public sealed class PaletteSpec
{
    public double[] T { get; init; } = Array.Empty<double>();
    public string[] Names { get; init; } = Array.Empty<string>();
    public string Ease { get; init; } = "smooth";

    public bool IsConstant => T.Length == 0;

    public static PaletteSpec Of(string name) => new() { Names = new[] { name } };

    public int[] Ids()
        => Names.Select(n => Palettes.TryParse(n, out int id) ? id
            : throw new CliException($"look.palette: unknown colour map '{n}' ({string.Join(", ", Palettes.All.Select(p => p.Name))}).")).ToArray();

    /// <summary>The two maps at time t and the weight of the second.</summary>
    public (int a, int b, float w) At(double t, int[] ids)
    {
        if (IsConstant || T.Length == 1 || t <= T[0])
            return (ids[0], ids[0], 0f);
        int n = T.Length;
        if (t >= T[n - 1])
            return (ids[n - 1], ids[n - 1], 0f);
        int k = 0;
        while (T[k + 1] < t)
            k++;
        if (ids[k] == ids[k + 1])
            return (ids[k], ids[k], 0f);
        double u = (t - T[k]) / (T[k + 1] - T[k]);
        if (Ease != "linear")
            u = u * u * (3 - 2 * u);
        return (ids[k], ids[k + 1], (float)u);
    }

    public void Validate()
    {
        for (int k = 1; k < T.Length; k++)
            if (T[k] <= T[k - 1])
                throw new CliException($"look.palette: key times must increase ({T[k - 1]} then {T[k]}).");
        if (Ease is not ("smooth" or "linear"))
            throw new CliException($"look.palette: ease must be smooth or linear (got '{Ease}').");
        Ids();
    }

    public override string ToString()
        => IsConstant ? Names[0] : string.Join(" -> ", T.Zip(Names, (t, n) => $"{n} @ {t.ToString("0.##", CultureInfo.InvariantCulture)}s"));
}

/// <summary>A palette name, or {"keys": [[t, "name"], ...], "ease": ...}.</summary>
public sealed class PaletteSpecConverter : JsonConverter<PaletteSpec>
{
    public override PaletteSpec Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return PaletteSpec.Of(reader.GetString()!);
        if (reader.TokenType == JsonTokenType.Number)
            return PaletteSpec.Of(reader.GetInt32().ToString(CultureInfo.InvariantCulture));
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("expected a colour map name or {\"keys\": [[t, \"name\"], ...]}");
        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        var t = new List<double>();
        var names = new List<string>();
        string ease = "smooth";
        foreach (JsonProperty p in doc.RootElement.EnumerateObject())
            KeySpecConverter.Field(p, "palette", () =>
            {
                switch (p.Name)
                {
                    case "keys":
                        foreach (JsonElement k in p.Value.EnumerateArray())
                        {
                            if (k.ValueKind != JsonValueKind.Array || k.GetArrayLength() != 2)
                                throw new JsonException("palette keys are [t, \"name\"] pairs");
                            t.Add(k[0].GetDouble());
                            names.Add(k[1].ValueKind == JsonValueKind.Number ? k[1].GetInt32().ToString(CultureInfo.InvariantCulture) : k[1].GetString()!);
                        }
                        break;
                    case "ease":
                        ease = p.Value.GetString() ?? "smooth";
                        break;
                    default:
                        throw new JsonException($"unknown palette property '{p.Name}' (a palette object has keys, ease)");
                }
            });
        if (t.Count == 0)
            throw new JsonException("a palette object needs at least one key [t, \"name\"]");
        return new PaletteSpec { T = t.ToArray(), Names = names.ToArray(), Ease = ease };
    }

    public override void Write(Utf8JsonWriter writer, PaletteSpec value, JsonSerializerOptions options)
    {
        if (value.IsConstant)
        {
            writer.WriteStringValue(value.Names[0]);
            return;
        }
        writer.WriteStartObject();
        writer.WriteStartArray("keys");
        for (int k = 0; k < value.T.Length; k++)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.T[k]);
            writer.WriteStringValue(value.Names[k]);
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
        writer.WriteString("ease", value.Ease);
        writer.WriteEndObject();
    }
}
