using TotalFractal.Cli.Output;
using TotalFractal.Cli.Search;
using TotalFractal.Model;

namespace TotalFractal.Cli.Paths;

/// <summary>Contact sheets of evenly spaced frames of a path, in their path camera (and exposure).</summary>
public static class PathStrips
{
    private static List<int> Pick(int n, int count)
    {
        int m = Math.Min(count, n);
        return Enumerable.Range(0, m).Select(i => (int)Math.Round(i * (n - 1) / (double)Math.Max(1, m - 1))).ToList();
    }

    /// <summary>Escape view: small escape-count images, labelled with the score in the frame's view.</summary>
    public static void Escape(Scorer scorer, PathFile path, string file, int count = 48)
    {
        var idx = Pick(path.Frames.Count, count);
        var maps = idx.Select(i => QuadraticMap.FromArray(path.Frames[i].Coeffs)).ToList();
        var views = idx.Select(i => (new OpenTK.Mathematics.Vector2(path.Frames[i].View[0], path.Frames[i].View[1]), path.Frames[i].View[2])).ToList();
        var res = scorer.EvaluateInViews(maps, views);
        ContactSheet.Save(file, res.Select(r => r.image).ToList(),
            idx.Select((f, i) => $"f{f} {res[i].metrics.Score:F2}").ToList(), scorer.Width, scorer.Height, 8, path.Render.ColorScale);
    }

    /// <summary>Plane views: small renders of the plane in each frame's camera (the mix state once it dominates).</summary>
    public static void Plane(PathFile path, string file, int maxIter, int count = 48)
    {
        int w = 240, h = Math.Max(16, (int)Math.Round(w / path.Aspect));
        var mode = (Modes.PlaneMode)path.Mode;
        using var r = new Modes.PlaneMode.Renderer(mode, path, w, h, 1, Math.Min(path.Render.MaxIterations, maxIter));
        Rendered(path, file, r, w, h, count: count);
    }

    /// <summary>
    /// Small renders of evenly spaced frames by a mode's own renderer (the mix state once it dominates).
    /// <paramref name="label"/> gives a format string per frame ({0} = the frame number); default "f{0}".
    /// </summary>
    public static void Rendered(PathFile path, string file, Modes.IModeRenderer r, int w, int h,
                                Func<PathFrame, string>? label = null, int count = 48)
    {
        var idx = Pick(path.Frames.Count, count);
        var imgs = idx.Select(i =>
        {
            PathFrame f = path.Frames[i];
            var s = f.Mix is { W: >= 0.5f } ? Modes.FrameState.MixOf(f) : Modes.FrameState.Of(f);
            var buf = new byte[w * h * 4];
            r.Render(s, null, buf);
            return buf;
        }).ToList();
        ContactSheet.SaveBgra(file, imgs, idx.Select(i => string.Format(label?.Invoke(path.Frames[i]) ?? "f{0}", i)).ToList(), w, h);
    }

    /// <summary>Orbit view: small density renders at the path exposure (the mix state once it dominates), labelled with the Lyapunov exponent.</summary>
    public static void Orbits(PathFile path, string file, int count = 48)
    {
        var idx = Pick(path.Frames.Count, count);
        int w = 240, h = Math.Max(16, (int)Math.Round(w / path.Aspect));
        var items = idx.Select(i =>
        {
            PathFrame f = path.Frames[i];
            PathFrame shown = f.Mix is { W: >= 0.5f } ? new PathFrame { Coeffs = f.Mix.Coeffs, View = f.Mix.View, Exposure = f.Mix.Exposure } : f;
            return (QuadraticMap.FromArray(shown.Coeffs), OrbitOutput.View(shown.View), (double)(shown.Exposure ?? float.NaN));
        }).ToList();
        var imgs = OrbitOutput.Thumbnails(items, w, h, path.Render.ColorMap, path.Orbits!.Gamma);
        ContactSheet.SaveBgra(file, imgs, idx.Select(i => $"f{i} L {path.Frames[i].Lyapunov ?? 0:F2}").ToList(), w, h);
    }
}
