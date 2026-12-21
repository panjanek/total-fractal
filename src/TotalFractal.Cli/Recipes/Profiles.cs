using System.ComponentModel;
using System.Text.Json;

namespace TotalFractal.Cli.Recipes;

/// <summary>
/// Render quality, kept out of recipes so one take renders the same picture at any quality. Height may be
/// left out: it then follows the take's aspect ratio (rounded to even, as video encoders need).
/// </summary>
public sealed class RenderProfile
{
    [Description("Output width in pixels.")]
    public int Width { get; set; } = 1920;

    [Description("Output height; default width / take aspect.")]
    public int? Height { get; set; }

    [Description("escape, slice, lyapunov, basins: supersampling per axis (1..8); the cost grows with its square.")]
    public int Ss { get; set; } = 2;

    [Description("orbits, ghost: plotted points per output pixel (grain falls as 1/sqrt(ppp)).")]
    public float Ppp { get; set; } = 64;

    [Description("Video encoder: libx264 or libx265.")]
    public string Codec { get; set; } = "libx264";

    [Description("Video quality (lower = better, larger).")]
    public int Crf { get; set; } = 18;

    [Description("Render every Nth frame (the video keeps the take's duration).")]
    public int Every { get; set; } = 1;

    [Description("escape, slice, lyapunov, basins, ghost: multiplies the take's iteration limit (render.maxIter or the mode's default), for quick drafts. Below 1 escape bands and slice and Lyapunov edges get grainier. Default 1.")]
    public double MaxIterScale { get; set; } = 1;

    [Description("Frame rate of the video; default the take's (or the reel's) own. Times, speeds and curves are in seconds and walks are laid out on a fixed time grid, so a take shows the same motion at any rate. The bake is kept apart per rate.")]
    public double? Fps { get; set; }

    public (int w, int h) Size(float aspect)
    {
        int h = Height ?? Math.Max(16, 2 * (int)Math.Round(Width / aspect / 2));
        return (Width, h);
    }

    public RenderProfile Clone() => (RenderProfile)MemberwiseClone();
}

/// <summary>Built-in profiles, plus a profiles.json (next to the recipe, or --profiles) that adds or overrides them.</summary>
public static class Profiles
{
    public const string Default = "preview";

    public static Dictionary<string, RenderProfile> BuiltIn() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["draft"] = new() { Width = 640, Ss = 1, Ppp = 8, Crf = 26 },
        ["preview"] = new() { Width = 1280, Ss = 1, Ppp = 24, Crf = 22 },
        ["final"] = new() { Width = 1920, Ss = 3, Ppp = 64, Crf = 18 },
        ["4k"] = new() { Width = 3840, Ss = 3, Ppp = 64, Crf = 18 },
    };

    /// <summary>
    /// Profiles from <paramref name="file"/> (or profiles.json in <paramref name="recipeDir"/> if present)
    /// over the built-ins. A profile in the file that shares a built-in's name starts from that built-in.
    /// </summary>
    public static (Dictionary<string, RenderProfile> profiles, string? source) Load(string? file, string recipeDir)
    {
        var all = BuiltIn();
        string? path = file ?? Path.Combine(recipeDir, "profiles.json");
        if (file is null && !File.Exists(path))
            return (all, null);
        if (!File.Exists(path))
            throw new CliException($"Profiles file not found: {path}");
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            foreach (JsonProperty p in doc.RootElement.EnumerateObject())
            {
                if (p.Name.StartsWith('$'))
                    continue;
                RenderProfile basis = all.TryGetValue(p.Name, out var b) ? b.Clone() : new RenderProfile();
                var merged = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(basis, RecipeFile.Json), RecipeFile.Json)!;
                foreach (JsonProperty f in p.Value.EnumerateObject())
                    merged[f.Name] = f.Value.Clone();
                all[p.Name] = JsonSerializer.Deserialize<RenderProfile>(JsonSerializer.Serialize(merged), RecipeFile.Json)!;
            }
        }
        catch (JsonException e)
        {
            throw new CliException($"{path}: {RecipeFile.Explain(e)}");
        }
        catch (InvalidOperationException e)
        {
            throw new CliException($"{path}: {e.Message}");
        }
        return (all, path);
    }

    public static RenderProfile Get(Dictionary<string, RenderProfile> all, string name)
        => all.TryGetValue(name, out var p) ? p.Clone()
            : throw new CliException($"Unknown profile '{name}'. Available: {string.Join(", ", all.Keys)}.");
}
