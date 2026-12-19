using System.Diagnostics;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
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
        string aspectArg = a.Str("aspect", "16:9");
        a.Aspect("aspect", 16f / 9f);
        var render = new RenderSettings
        {
            MaxIterations = a.Int("maxiter", 5000),
            ColorMap = a.ColorMap("colormap", 3),
            ColorScale = a.Float("color-scale", Renderer.DefaultColorScale),
        };
        string outPath = a.Str("out", "path.json");
        string? saveRecipe = a.Str("save-recipe");
        string? family = a.Str("family");
        a.EnsureAllUsed();

        if (o.Frames < 2)
            throw new CliException("A path needs at least 2 frames.");
        if (o.Fps <= 0)
            throw new CliException("--fps must be positive.");
        if ((keysArg != null ? 1 : 0) + (keyfile != null ? 1 : 0) + (auto ? 1 : 0) != 1)
            throw new CliException("Give exactly one keyframe source: --keys (with --candidates), --keyfile, or --auto (with --candidates).");

        var sw = Stopwatch.StartNew();
        List<(string id, PolyMap map)> keys;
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

        // The command is a front end for a recipe: build it, bake it like 'tfractal bake' would.
        var recipe = new TakeRecipe
        {
            Mode = "escape",
            Family = family,
            Duration = o.Frames / o.Fps,
            Fps = o.Fps,
            Aspect = aspectArg,
            Seed = o.Seed,
            Motion = new MotionSpec
            {
                Type = "keyframes",
                Keys = keys.Select(k => new KeySpec { Id = k.id, Coeffs = k.map.ToArray().Select(TakeResolver.ToDouble).ToArray() }).ToList(),
                Closed = o.Loop ? true : null,
                Pace = TakeResolver.ToDouble(o.Pace),
                Dead = TakeResolver.ToDouble(o.Dead),
                RepairPasses = o.RepairPasses,
                ScoreMaxIter = evalMaxIter,
            },
            Camera = new CameraSpec { Smooth = TakeResolver.ToDouble(o.CameraSmoothSeconds) },
            Look = new LookSpec { Palette = PaletteSpec.Of(Palettes.NameOf(render.ColorMap)), ColorScale = TakeResolver.ToDouble(render.ColorScale) },
            Render = new RenderSpec { MaxIter = render.MaxIterations },
        };
        return BakeAndSave(recipe, outPath, saveRecipe, sw);
    }

    /// <summary>Shared tail of the path commands: bake the recipe, write the path (+ strip), optionally save the recipe.</summary>
    public static int BakeAndSave(TakeRecipe recipe, string outPath, string? saveRecipe, Stopwatch sw, Action<PathFile>? adjust = null)
    {
        BakeSpec spec = TakeResolver.Resolve(recipe, Directory.GetCurrentDirectory());
        BakeResult b = Baker.Bake(spec, recipe, Console.WriteLine);
        adjust?.Invoke(b.Path);
        if (saveRecipe != null)
        {
            RecipeFile.Save(recipe, saveRecipe);
            b.Path.Source = Baker.Source(Path.GetFileName(saveRecipe), spec);
        }
        Baker.Save(b, outPath, Console.WriteLine);
        if (saveRecipe != null)
            Console.WriteLine($"wrote recipe {saveRecipe} (re-create this path with: tfractal bake {saveRecipe} --out {outPath})");
        Console.WriteLine($"done in {sw.Elapsed.TotalSeconds:F1}s");
        return 0;
    }

    private static List<(string, PolyMap)> Lookup(Dictionary<string, Candidate> cands, string keys)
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
    private static List<(string, PolyMap)> AutoChain(Dictionary<string, Candidate> cands, int k, float minScore, float minHop, int seed)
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
}
