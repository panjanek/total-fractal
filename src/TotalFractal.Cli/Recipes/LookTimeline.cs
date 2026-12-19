using TotalFractal.Cli.Commands;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Recipes;

/// <summary>
/// The look of every frame of a take, from the recipe as it is now (look and fades never re-bake):
/// colour map(s) and their cross-fade weight, escape colour scale and iteration limit, orbit tone map
/// and exposure scale, and the fade factor.
/// </summary>
public static class LookTimeline
{
    /// <summary>Per-frame look, or null when nothing in the look changes over the take (plain rendering).</summary>
    public static Func<int, FrameLook>? For(TakeRecipe r, int frames)
    {
        LookSpec l = r.Look;
        PostSpec post = r.Post;
        bool animated = l.Palette is { IsConstant: false } || Animated(l.ColorScale) || Animated(l.Gamma) || Animated(l.Knee) ||
                        Animated(l.ExposureScale) || Animated(r.Render.MaxIter) || post.FadeIn > 0 || post.FadeOut > 0;
        if (!animated)
            return null;

        double fps = r.Fps, end = (frames - 1) / fps;
        Modes.ViewMode mode = Modes.ViewModes.Get(r.Mode);
        int[] ids = l.Palette?.Ids() ?? new[] { TakeResolver.DefaultPalette(r) };
        PaletteSpec palette = l.Palette ?? PaletteSpec.Of(Palettes.NameOf(ids[0]));
        return f =>
        {
            double t = f / fps;
            var (a, b, w) = palette.At(t, ids);
            double fade = 1;
            if (post.FadeIn > 0 && t < post.FadeIn)
                fade *= Smooth(t / post.FadeIn);
            if (post.FadeOut > 0 && end - t < post.FadeOut)
                fade *= Smooth((end - t) / post.FadeOut);
            return new FrameLook(
                a, b, w,
                (float)(l.ColorScale?.At(t) ?? mode.DefaultColorScale),
                (int)Math.Round(r.Render.MaxIter?.At(t) ?? mode.DefaultMaxIter),
                (float)(l.Gamma?.At(t) ?? 1),
                (float)(l.Knee?.At(t) ?? OrbitDensityRenderer.DefaultKnee),
                (float)(l.ExposureScale?.At(t) ?? 1),
                (float)fade);
        };
    }

    private static bool Animated(ValueCurve? c) => c is { IsConstant: false };

    private static double Smooth(double u)
    {
        u = Math.Clamp(u, 0, 1);
        return u * u * (3 - 2 * u);
    }
}
