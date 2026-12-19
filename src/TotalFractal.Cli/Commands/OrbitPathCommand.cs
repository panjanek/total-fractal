using System.Diagnostics;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Model;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal path --mode walk|loop|tour: trajectories for the orbit (point-cloud) view, written as a path.json
/// with panel "orbits" (per-frame coefficients, camera and exposure) plus a thumbnail strip.
/// </summary>
public static class OrbitPathCommand
{
    public static int Run(CliArgs a, string mode)
    {
        string? key = a.Str("key");
        string? keysArg = a.Str("keys");
        string? keyfile = a.Str("keyfile");
        string? coeffsArg = a.Str("coeffs");
        string? candidatesArg = a.Str("candidates");
        double fps = a.Double("fps", 30);
        int? framesArg = a.Has("frames") ? a.Int("frames", 0) : null;
        float duration = a.Float("duration", 30f);
        int frames = framesArg ?? (int)Math.Round(duration * fps);
        double step = a.Double("step", 0.005);
        double jitter = a.Double("jitter", 0.08);
        int seed = a.Int("seed", 1);
        double? minFillArg = a.Has("min-fill") ? a.Double("min-fill", 0.12) : null;
        double? minLyapArg = a.Has("min-lyap") ? a.Double("min-lyap", 0.05) : null;
        int planes = a.Int("planes", 12);
        double scale = a.Double("scale", 0.9);
        double xfade = a.Double("xfade", 1);
        double camSmooth = a.Double("cam-smooth", 0.5);
        double aspect = a.Aspect("aspect", 16f / 9f);
        int colorMap = a.ColorMap("colormap", 6);
        OrbitSettings os = OrbitOutput.ReadOverrides(a, new OrbitSettings());
        string outPath = a.Str("out", "path.json");
        a.EnsureAllUsed();

        if (frames < 2)
            throw new CliException("A path needs at least 2 frames.");
        if (fps <= 0 || step <= 0 || jitter < 0)
            throw new CliException("--fps and --step must be positive, --jitter >= 0.");

        var sw = Stopwatch.StartNew();
        List<(string id, double[] coeffs)> keys = Keys(mode, key, keysArg, keyfile, coeffsArg, candidatesArg);
        Console.WriteLine($"{mode}: " + string.Join(" ", keys.Select(k => k.id)));

        var path = new PathFile
        {
            Fps = fps,
            Aspect = (float)aspect,
            Panel = PathFile.PanelOrbits,
            Orbits = os,
            Render = new RenderSettings { ColorMap = colorMap },
            Keyframes = keys.Select(k => new PathKeyframe { Id = k.id, Coeffs = k.coeffs.Select(v => (float)v).ToArray() }).ToList(),
        };

        int unusable;
        switch (mode)
        {
            case "walk":
            {
                double[] c = keys[0].coeffs;
                var rule = OrbitPaths.DefaultRule(StartStats(c, aspect, keys[0].id), minFillArg, minLyapArg);
                var walk = OrbitPaths.Walk(c, frames, step, jitter, rule, aspect, new Random(seed));
                Console.WriteLine($"walk: {frames} frames, length {walk.Length:F2}, net displacement {walk.Displacement:F2} " +
                                  $"(coefficient units), {walk.Turns} turns away from the edge, {walk.DeadEnds} dead ends");
                path.Frames = OrbitPaths.Finish(walk.Frames, fps, false, aspect, camSmooth, rule, os, out unusable);
                break;
            }
            case "loop":
            {
                double[] c = keys[0].coeffs;
                var rule = OrbitPaths.DefaultRule(StartStats(c, aspect, keys[0].id), minFillArg, minLyapArg);
                var (r, u, v) = OrbitPaths.BestLoop(c, planes, rule, aspect, new Random(seed));
                r *= scale;
                while (r > 0.005 && !OrbitPaths.LoopUsable(c, u, v, r, 600, rule, aspect))
                    r *= 0.9;
                if (r <= 0.005)
                    throw new CliException("No usable loop around this attractor (it sits right next to a periodic window or escape); try --mode walk or another --seed.");
                Console.WriteLine($"loop: radius {r:F3} (coefficient units, best of {planes} planes, checked at 600 points)");
                var coeffs = Enumerable.Range(0, frames).Select(f => OrbitPaths.OnCircle(c, u, v, r, 2 * Math.PI * f / frames)).ToList();
                path.Loop = true;
                path.Frames = OrbitPaths.Finish(coeffs, fps, true, aspect, camSmooth, rule, os, out unusable);
                break;
            }
            default: // tour
                path.Frames = Tour(keys, frames, fps, xfade, step, jitter, seed, minFillArg, minLyapArg, aspect, camSmooth, os, out unusable);
                break;
        }
        Console.WriteLine(unusable == 0
            ? "every frame has a usable attractor"
            : $"{unusable} of {path.Frames.Count} frames are not usable by the orbit test (most still render fine; 'frames' dissolves over any that pop)");

        path.Save(outPath);
        string stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outPath)) ?? ".", Path.GetFileNameWithoutExtension(outPath));
        SaveStrip(path, stem + "_strip.png");
        Console.WriteLine($"wrote {outPath}, {stem}_strip.png ({sw.Elapsed.TotalSeconds:F1}s)");
        return 0;
    }

    private static AttractorStats StartStats(double[] c, double aspect, string id)
    {
        AttractorStats s = AttractorAnalysis.Quick(c, aspect);
        if (!s.Chaotic)
            throw new CliException($"{id}: {OrbitOutput.Describe(s)} - not a strange attractor to start from.");
        return s;
    }

    private static List<(string, double[])> Keys(string mode, string? key, string? keys, string? keyfile, string? coeffs, string? candidates)
    {
        if (mode == "tour")
        {
            if ((keys != null ? 1 : 0) + (keyfile != null ? 1 : 0) != 1 || key != null || coeffs != null)
                throw new CliException("--mode tour needs --keys ID,ID,... (with --candidates) or --keyfile FILE.");
            var list = keyfile != null
                ? Coeffs.ReadFile(keyfile).Select(k => (k.id, k.map.ToArray().Select(v => (double)v).ToArray())).ToList()
                : Lookup(keys!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), candidates);
            if (list.Count < 2)
                throw new CliException("A tour needs at least 2 keyframe attractors.");
            return list;
        }
        if ((key != null ? 1 : 0) + (coeffs != null ? 1 : 0) != 1 || keys != null || keyfile != null)
            throw new CliException($"--mode {mode} needs one start: --key ID (with --candidates) or --coeffs LIST.");
        return coeffs != null
            ? new List<(string, double[])> { ("coeffs", Coeffs.Parse(coeffs).ToArray().Select(v => (double)v).ToArray()) }
            : Lookup(new[] { key! }, candidates);
    }

    private static List<(string, double[])> Lookup(string[] ids, string? candidates)
    {
        if (candidates is null)
            throw new CliException("--key/--keys need --candidates FILE[,FILE...] (attractors.csv from 'search --mode attractor').");
        Dictionary<string, AttractorCandidate> cands = AttractorFile.Read(candidates.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        var missing = ids.Where(id => !cands.ContainsKey(id)).ToList();
        if (missing.Count > 0)
            throw new CliException("Unknown attractor ID(s): " + string.Join(", ", missing));
        return ids.Select(id => (cands[id].Id, cands[id].Coeffs)).ToList();
    }

    /// <summary>
    /// One walk per key, laid end to end. The first <c>xfade</c> seconds of each segment after the first
    /// cross-dissolve from the previous walk (which runs on for those frames) into the new one.
    /// </summary>
    private static List<PathFrame> Tour(List<(string id, double[] coeffs)> keys, int frames, double fps, double xfade, double step,
                                        double jitter, int seed, double? minFillArg, double? minLyapArg, double aspect, double camSmooth, OrbitSettings os,
                                        out int unusable)
    {
        int k = keys.Count, seg = frames / k;
        int x = Math.Clamp((int)Math.Round(xfade * fps), 0, seg / 2);
        if (seg < 4)
            throw new CliException($"{frames} frames are too few for {k} keys.");
        var lens = Enumerable.Range(0, k).Select(i => i == k - 1 ? frames - seg * (k - 1) : seg).ToArray();
        var walks = new List<List<PathFrame>>();
        unusable = 0;
        for (int i = 0; i < k; i++)
        {
            double[] c = keys[i].coeffs;
            var rule = OrbitPaths.DefaultRule(StartStats(c, aspect, keys[i].id), minFillArg, minLyapArg);
            int len = lens[i] + (i < k - 1 ? x : 0);
            var walk = OrbitPaths.Walk(c, len, step, jitter, rule, aspect, new Random(seed + 7919 * i));
            Console.WriteLine($"  {keys[i].id}: {len} frames, length {walk.Length:F2}, {walk.Turns} turns");
            walks.Add(OrbitPaths.Finish(walk.Frames, fps, false, aspect, camSmooth, rule, os, out int bad));
            unusable += bad;
        }

        var result = new List<PathFrame>(frames);
        for (int i = 0; i < k; i++)
            for (int j = 0; j < lens[i]; j++)
            {
                PathFrame f;
                if (i > 0 && j < x)
                {
                    f = walks[i - 1][lens[i - 1] + j];
                    PathFrame g = walks[i][j];
                    float t = (j + 0.5f) / x;
                    f.Mix = new PathMix { Coeffs = g.Coeffs, View = g.View, Exposure = g.Exposure, W = t * t * (3f - 2f * t) };
                }
                else
                    f = walks[i][j];
                f.U = i + (double)j / lens[i];
                result.Add(f);
            }
        Console.WriteLine($"tour: {k} segments of ~{seg / fps:F1}s with {x}-frame cross-dissolves");
        return result;
    }

    /// <summary>Thumbnails of evenly spaced frames at their path camera and exposure.</summary>
    private static void SaveStrip(PathFile path, string file, int count = 48)
    {
        int n = path.Frames.Count, m = Math.Min(count, n);
        var idx = Enumerable.Range(0, m).Select(i => (int)Math.Round(i * (n - 1) / (double)Math.Max(1, m - 1))).ToList();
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
