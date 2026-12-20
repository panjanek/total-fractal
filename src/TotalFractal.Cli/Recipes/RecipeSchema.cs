using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace TotalFractal.Cli.Recipes;

/// <summary>
/// JSON Schema (draft-07) of take recipes and profile files, generated from the C# types and their
/// [Description]/[SchemaEnum] attributes, so it cannot drift from what the loader accepts. Editors such as
/// VS Code use it for completion, hover help and validation when a recipe has "$schema" pointing at it.
/// </summary>
public static class RecipeSchema
{
    public static JsonObject Take()
    {
        JsonObject s = ObjectSchema(typeof(TakeRecipe));
        s["$schema"] = "http://json-schema.org/draft-07/schema#";
        s["title"] = "tfractal take recipe";
        s["required"] = new JsonArray("mode", "motion");
        ((JsonObject)s["properties"]!["motion"]!)["required"] = new JsonArray("type");
        return s;
    }

    public static JsonObject Reel()
    {
        JsonObject s = ObjectSchema(typeof(ReelRecipe));
        s["$schema"] = "http://json-schema.org/draft-07/schema#";
        s["title"] = "tfractal reel";
        s["required"] = new JsonArray("takes");
        return s;
    }

    public static JsonObject ProfileFile()
    {
        return new JsonObject
        {
            ["$schema"] = "http://json-schema.org/draft-07/schema#",
            ["title"] = "tfractal render profiles",
            ["description"] = "Profile name -> settings. Built-ins (draft, preview, final, 4k) can be overridden field by field.",
            ["type"] = "object",
            ["properties"] = new JsonObject { ["$schema"] = new JsonObject { ["type"] = "string" } },
            ["additionalProperties"] = ObjectSchema(typeof(RenderProfile)),
        };
    }

    public static string ToJson(JsonObject o) => RecipeFile.CompactNumberArrays(o.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

    private static JsonObject ObjectSchema(Type t)
    {
        var props = new JsonObject();
        object? defaults = t.GetConstructor(Type.EmptyTypes) != null ? Activator.CreateInstance(t) : null;
        foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (p.GetCustomAttribute<JsonIgnoreAttribute>() != null || !p.CanWrite)
                continue;
            string name = p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(p.Name);
            JsonObject ps = PropertySchema(p);
            if (p.GetCustomAttribute<DescriptionAttribute>()?.Description is { } d)
                ps["description"] = d;
            object? dv = defaults != null ? p.GetValue(defaults) : null;
            JsonNode? def = dv switch
            {
                string str when str.Length > 0 => JsonValue.Create(str),
                int i => JsonValue.Create(i),
                uint u => JsonValue.Create(u),
                double x => JsonValue.Create(x),
                float f => JsonValue.Create(f),
                bool b => JsonValue.Create(b),
                ValueCurve c when c.IsConstant => JsonValue.Create(c.V[0]),
                _ => null,
            };
            if (def != null)
                ps["default"] = def;
            props[name] = ps;
        }
        var o = new JsonObject { ["type"] = "object", ["properties"] = props, ["additionalProperties"] = false };
        if (t.GetCustomAttribute<DescriptionAttribute>()?.Description is { } td)
            o["description"] = td;
        return o;
    }

    private static JsonObject PropertySchema(PropertyInfo p)
    {
        if (p.GetCustomAttribute<SchemaEnumAttribute>() is { } e)
        {
            JsonObject en = new() { ["type"] = "string", ["enum"] = new JsonArray(e.Values.Select(v => (JsonNode)v!).ToArray()) };
            if (p.PropertyType == typeof(PaletteSpec))
                return PaletteSchema(en);
            if (p.PropertyType != typeof(string))
                return new JsonObject { ["type"] = "array", ["items"] = en, ["uniqueItems"] = true };
            return en;
        }
        if (p.GetCustomAttribute<SchemaPatternAttribute>() is { } pat)
            return new JsonObject { ["type"] = "string", ["pattern"] = pat.Pattern };
        if (p.GetCustomAttribute<JsonConverterAttribute>()?.ConverterType == typeof(StringOrListConverter))
            return new JsonObject
            {
                ["anyOf"] = new JsonArray(
                    new JsonObject { ["const"] = "random" },
                    new JsonObject
                    {
                        ["type"] = "array", ["minItems"] = 2, ["maxItems"] = 2,
                        ["items"] = new JsonObject { ["type"] = "string", ["pattern"] = "^a([1-9]|1[0-2])$" },
                    }),
            };
        if (p.GetCustomAttribute<JsonConverterAttribute>()?.ConverterType == typeof(NumberOrStringConverter))
            return new JsonObject { ["type"] = new JsonArray("string", "number"), ["examples"] = new JsonArray("16:9", "4:3", "1:1", "21:9") };
        return TypeSchema(p.PropertyType);
    }

    private static JsonObject TypeSchema(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        if (t == typeof(string))
            return new JsonObject { ["type"] = "string" };
        if (t == typeof(bool))
            return new JsonObject { ["type"] = "boolean" };
        if (t == typeof(int))
            return new JsonObject { ["type"] = "integer" };
        if (t == typeof(uint))
            return new JsonObject { ["type"] = "integer", ["minimum"] = 0 };
        if (t == typeof(double) || t == typeof(float))
            return new JsonObject { ["type"] = "number" };
        if (t == typeof(KeySpec))
            return KeySchema();
        if (t == typeof(ViewSpec))
            return ViewSchema();
        if (t == typeof(ValueCurve))
            return CurveSchema();
        if (t == typeof(Dictionary<string, double>))
            return new JsonObject
            {
                ["type"] = "object",
                ["patternProperties"] = new JsonObject { ["^a([1-9]|1[0-2])$"] = new JsonObject { ["type"] = "number" } },
                ["additionalProperties"] = false,
            };
        if (t.IsArray || (t.IsGenericType && typeof(IEnumerable).IsAssignableFrom(t)))
        {
            Type item = t.IsArray ? t.GetElementType()! : t.GetGenericArguments()[0];
            return new JsonObject { ["type"] = "array", ["items"] = TypeSchema(item) };
        }
        return ObjectSchema(t);
    }

    private static JsonObject KeySchema()
    {
        JsonObject obj = ObjectSchema(typeof(KeySpec));
        return new JsonObject
        {
            ["description"] = "A key: \"file.csv#id\", a bare id (with motion.candidates), a preset (\"z2\"), 12 or 20 comma-separated numbers, or an object.",
            ["anyOf"] = new JsonArray(new JsonObject { ["type"] = "string" }, obj),
        };
    }

    private static JsonObject CurveSchema() => new()
    {
        ["anyOf"] = new JsonArray(
            new JsonObject { ["type"] = "number" },
            new JsonObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["required"] = new JsonArray("keys"),
                ["properties"] = new JsonObject
                {
                    ["keys"] = new JsonObject
                    {
                        ["type"] = "array", ["minItems"] = 1,
                        ["items"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 2, ["maxItems"] = 2 },
                        ["description"] = "[t (seconds), value] pairs, t increasing.",
                    },
                    ["ease"] = new JsonObject
                    {
                        ["type"] = "string", ["enum"] = new JsonArray(ValueCurve.Eases.Select(v => (JsonNode)v!).ToArray()),
                        ["description"] = "smooth: eased in and out at every key (default); linear; spline: monotone cubic through the keys (no stop at keys, no overshoot); step: jumps at keys.",
                    },
                },
            }),
    };

    private static JsonObject PaletteSchema(JsonObject names) => new()
    {
        ["anyOf"] = new JsonArray(
            names,
            new JsonObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["required"] = new JsonArray("keys"),
                ["properties"] = new JsonObject
                {
                    ["keys"] = new JsonObject
                    {
                        ["type"] = "array", ["minItems"] = 1,
                        ["items"] = new JsonObject { ["type"] = "array", ["items"] = new JsonArray(new JsonObject { ["type"] = "number" }, names.DeepClone()), ["minItems"] = 2, ["maxItems"] = 2 },
                        ["description"] = "[t (seconds), \"name\"] pairs: the picture cross-fades between consecutive keys with different maps.",
                    },
                    ["ease"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("smooth", "linear") },
                },
            }),
    };

    private static JsonObject ViewSchema() => new()
    {
        ["description"] = "\"auto\" (follow the auto camera), [cx, cy, halfHeight], {cx, cy, hh} or {rect: [x0, y0, x1, y1], fit: contain|cover}.",
        ["anyOf"] = new JsonArray(
            new JsonObject { ["const"] = "auto" },
            new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 3, ["maxItems"] = 3 },
            new JsonObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = new JsonObject
                {
                    ["cx"] = new JsonObject { ["type"] = "number", ["description"] = "Centre x." },
                    ["cy"] = new JsonObject { ["type"] = "number", ["description"] = "Centre y." },
                    ["hh"] = new JsonObject { ["type"] = "number", ["exclusiveMinimum"] = 0, ["description"] = "Half-height in world units." },
                    ["rect"] = new JsonObject
                    {
                        ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 4, ["maxItems"] = 4,
                        ["description"] = "[x0, y0, x1, y1] to show; the aspect ratio is kept with fit.",
                    },
                    ["fit"] = new JsonObject
                    {
                        ["type"] = "string", ["enum"] = new JsonArray("contain", "cover"),
                        ["description"] = "contain: the whole rect is visible (default); cover: the rect fills the frame.",
                    },
                },
            }),
    };
}
