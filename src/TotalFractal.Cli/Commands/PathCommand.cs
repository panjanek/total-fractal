using System.Diagnostics;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal path: keyframes (picked IDs, a coefficient file, or an automatic chain) -> path.json with
/// per-frame coefficients and camera, plus a thumbnail strip and per-sample diagnostics.
/// </summary>
public static class PathCommand
{
    public static int Run(CliArgs a)
    {
        string mode = a.Str("mode", "escape").ToLowerInvariant();
        if (mode is "walk" or "loop" or "tour")
            return OrbitPathCommand.Run(a, mode);
        if (mode != "escape")
            throw new CliException("--mode must be escape (default), or walk, loop or tour for the orbit view.");
        string? keysArg = a.Str("keys");
        string? keyfile = a.Str("keyfile");
        bool auto = a.Flag("auto");
        string? candidatesArg = a.Str("candidates");
        int k = a.Int("k", 8);
        float minScore = a.Float("min-score", 0.6f);
        float minHop = a.Float("min-hop", 0.6f);

        var o = new PathOptions
        {
            Fps = a.Float("fps", 30f),
            Loop = a.Flag("loop"),
            Dead = a.Float("dead", 0.2f),
            RepairPasses = a.Int("repair-passes", 6),
            Pace = a.Float("pace", 0.75f),
            CameraSmoothSeconds = a.Float("cam-smooth", 0.5f),
            Seed = a.Int("seed", 1),
        };
        int? framesArg = a.Has("frames") ? a.Int("frames", 0) : null;
        float duration = a.Float("duration", 60f);
        o.Frames = framesArg ?? (int)Math.Round(duration * o.Fps);
        int evalMaxIter = a.Int("eval-maxiter", 2000);
        float aspect = a.Aspect("aspect", 16f / 9f);
        var render = new RenderSettings
        {
            MaxIterations = a.Int("maxiter", 5000),
            ColorMap = a.ColorMap("colormap", 3),
            ColorScale = a.Float("color-scale", Renderer.DefaultColorScale),
        };
        string outPath = a.Str("out", "path.json");
        a.EnsureAllUsed();

        if (o.Frames < 2)
            throw new CliException("A path needs at least 2 frames.");
        if (o.Fps <= 0)
            throw new CliException("--fps must be positive.");
        if ((keysArg != null ? 1 : 0) + (keyfile != null ? 1 : 0) + (auto ? 1 : 0) != 1)
            throw new CliException("Give exactly one keyframe source: --keys (with --candidates), --keyfile, or --auto (with --candidates).");

        var sw = Stopwatch.StartNew();
        List<(string id, QuadraticMap map)> keys;
        if (keyfile != null)
        {
            keys = Coeffs.ReadFile(keyfile);
        }
        else
        {
            if (candidatesArg is null)
                throw new CliException("--keys and --auto need --candidates FILE[,FILE...] from 'tfractal search'.");
            Dictionary<string, Candidate> cands = CandidateFile.Read(candidatesArg.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
            keys = auto ? AutoChain(cands, k, minScore, minHop, o.Seed) : Lookup(cands, keysArg!);
        }
        Console.WriteLine("keyframes: " + string.Join(" ", keys.Select(x => x.id)));

        using var scorer = new Scorer(aspect, maxIterations: evalMaxIter);
        var builder = new PathBuilder(scorer, o, Console.WriteLine);
        var (path, dense) = builder.Build(keys);
        path.Render = render;
        path.Save(outPath);

        string stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outPath)) ?? ".", Path.GetFileNameWithoutExtension(outPath));
        PathBuilder.WriteDenseCsv(stem + "_dense.csv", dense);
        SaveStrip(scorer, path, stem + "_strip.png");
        Console.WriteLine($"wrote {outPath}, {stem}_strip.png, {stem}_dense.csv ({sw.Elapsed.TotalSeconds:F1}s)");
        return 0;
    }

    private static List<(string, QuadraticMap)> Lookup(Dictionary<string, Candidate> cands, string keys)
    {
        var ids = keys.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var missing = ids.Where(id => !cands.ContainsKey(id)).ToList();
        if (missing.Count > 0)
            throw new CliException("Unknown candidate ID(s): " + string.Join(", ", missing));
        return ids.Select(id => (cands[id].Id, cands[id].Map)).ToList();
    }

    /// <summary>
    /// Greedy chain: start among the 20 best, then repeatedly hop to the nearest unused candidate at
    /// least minHop away (short hops keep transitions coherent; the minimum avoids near-duplicates).
    /// </summary>
    private static List<(string, QuadraticMap)> AutoChain(Dictionary<string, Candidate> cands, int k, float minScore, float minHop, int seed)
    {
        var pool = cands.Values.Where(c => c.Metrics.Score >= minScore).OrderByDescending(c => c.Metrics.Score).ToList();
        if (pool.Count < 2)
            throw new CliException($"Fewer than 2 candidates score >= {minScore}; lower --min-score or search more.");
        var rnd = new Random(seed);
        var chain = new List<Candidate> { pool[rnd.Next(Math.Min(20, pool.Count))] };
        var left = new HashSet<Candidate>(pool);
        left.Remove(chain[0]);
        while (chain.Count < k)
        {
            float[] last = chain[^1].Map.ToArray();
            Candidate? next = left
                .Select(c => (c, dist: Spline.Distance(c.Map.ToArray(), last)))
                .Where(t => t.dist >= minHop)
                .OrderBy(t => t.dist)
                .Select(t => t.c)
                .FirstOrDefault();
            if (next is null)
                break;
            chain.Add(next);
            left.Remove(next);
        }
        return chain.Select(c => (c.Id, c.Map)).ToList();
    }

    /// <summary>Thumbnails of evenly spaced frames in their actual camera views.</summary>
    private static void SaveStrip(Scorer scorer, PathFile path, string file, int count = 48)
    {
        int n = path.Frames.Count;
        var idx = Enumerable.Range(0, Math.Min(count, n)).Select(i => (int)Math.Round(i * (n - 1) / (double)Math.Max(1, Math.Min(count, n) - 1))).ToList();
        var maps = idx.Select(i => QuadraticMap.FromArray(path.Frames[i].Coeffs)).ToList();
        var views = idx.Select(i => (new OpenTK.Mathematics.Vector2(path.Frames[i].View[0], path.Frames[i].View[1]), path.Frames[i].View[2])).ToList();
        var res = scorer.EvaluateInViews(maps, views);
        ContactSheet.Save(file, res.Select(r => r.image).ToList(),
            idx.Select((f, i) => $"f{f} {res[i].metrics.Score:F2}").ToList(), scorer.Width, scorer.Height, 8, path.Render.ColorScale);
    }
}
