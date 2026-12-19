using System.Globalization;

namespace TotalFractal.Rendering;

/// <summary>
/// The colour maps implemented in Shaders/palette.glsl. <see cref="Palette.Id"/> is the value passed to
/// the shaders (config flags.y); the name is what the CLI accepts (<c>--colormap ice</c>).
/// </summary>
public static class Palettes
{
    public sealed record Palette(int Id, string Name, string Label, string Description);

    public static readonly IReadOnlyList<Palette> All = new[]
    {
        new Palette(0, "gradient",   "Gradient",   "indigo to gold"),
        new Palette(1, "monochrome", "Monochrome", "black to amber"),
        new Palette(2, "viridis",    "Viridis",    "purple, teal, yellow"),
        new Palette(3, "magma",      "Magma",      "black, purple, salmon, cream"),
        new Palette(4, "classic",    "Classic",    "cycling rainbow bands"),
        new Palette(5, "inferno",    "Inferno",    "black, crimson, orange, yellow"),
        new Palette(6, "ice",        "Ice",        "navy, blue, cyan, white"),
        new Palette(7, "ember",      "Ember",      "black, copper, gold, cream"),
        new Palette(8, "neon",       "Neon",       "midnight, violet, pink, cyan"),
        new Palette(9, "ink",        "Ink",        "dark sepia set on paper"),
        new Palette(10, "spectral",  "Spectral",   "blue, cyan, gold, red (no dark end)"),
    };

    /// <summary>Accepts a palette name (case-insensitive) or its numeric id.</summary>
    public static bool TryParse(string text, out int id)
    {
        foreach (Palette p in All)
        {
            if (string.Equals(p.Name, text, StringComparison.OrdinalIgnoreCase))
            {
                id = p.Id;
                return true;
            }
        }
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && All.Any(p => p.Id == n))
        {
            id = n;
            return true;
        }
        id = 0;
        return false;
    }

    public static string NameOf(int id) => All.FirstOrDefault(p => p.Id == id)?.Name ?? id.ToString(CultureInfo.InvariantCulture);
}
