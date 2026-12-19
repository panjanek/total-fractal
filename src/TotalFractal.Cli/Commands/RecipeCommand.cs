using System.Globalization;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
using TotalFractal.Cli.Search;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal recipe check FILE: validate a recipe, look up its keys, rate them, print the timeline and
/// whether the bake is current. tfractal recipe schema: write the JSON schemas for editors.
/// </summary>
public static class RecipeCommand
{
    public static int Run(CliArgs a)
    {
        string sub = a.RequiredPositional("subcommand: recipe check FILE | recipe schema").ToLowerInvariant();
        return sub switch
        {
            "check" => Check(a),
            "schema" => Schema(a),
            _ => throw new CliException($"Unknown 'recipe' subcommand '{sub}' (check, schema)."),
        };
    }

    private static int Schema(CliArgs a)
    {
        string dir = a.Str("out", ".");
        a.EnsureAllUsed();
        Directory.CreateDirectory(dir);
        string take = Path.Combine(dir, "tfractal.take.schema.json"), prof = Path.Combine(dir, "tfractal.profiles.schema.json");
        File.WriteAllText(take, RecipeSchema.ToJson(RecipeSchema.Take()) + Environment.NewLine);
        File.WriteAllText(prof, RecipeSchema.ToJson(RecipeSchema.ProfileFile()) + Environment.NewLine);
        Console.WriteLine($"wrote {take} and {prof}");
        Console.WriteLine("Point a recipe at it for completion and checks in your editor: \"$schema\": \"<relative path>/tfractal.take.schema.json\"");
        return 0;
    }

    private static int Check(CliArgs a)
    {
        string recipePath = a.RequiredPositional("recipe file (tfractal recipe check x.take.json)");
        string bakePath = a.Str("bake") ?? RecipeFile.DefaultBakePath(recipePath);
        a.EnsureAllUsed();

        TakeRecipe r = RecipeFile.Load(recipePath);
        string dir = Path.GetDirectoryName(Path.GetFullPath(recipePath)) ?? ".";
        BakeSpec spec = TakeResolver.Resolve(r, dir);
        bool orbits = spec.IsOrbits;
        static string S(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        Console.WriteLine($"{r.Name ?? Path.GetFileName(recipePath)}: {r.Mode} mode, {S(r.Duration)} s @ {S(r.Fps)} fps = {spec.Frames} frames, aspect {spec.Aspect:F3}, seed {r.Seed}");
        Console.WriteLine("motion: " + spec.Motion + spec.Motion switch
        {
            "keyframes" => $", {spec.Spline}{(spec.Spline == "catmull-rom" ? $" alpha {S(spec.Alpha)}" : "")}{(spec.Closed ? ", closed" : "")}, " +
                           $"pace {S(spec.Pace)}, repair {spec.RepairPasses} passes below {S(spec.Dead)}",
            "walk" => $", speed {S(spec.Speed)}/s, jitter {S(spec.Jitter)}",
            "tour" => $", speed {S(spec.Speed)}/s, jitter {S(spec.Jitter)}, {S(spec.Xfade)} s cross-dissolves",
            "loop" => $", best of {spec.Planes} planes x {S(spec.Scale)}",
            _ => "",
        });

        // Rate every key the way the bake will: escape score, or the attractor test.
        string[] verdicts;
        if (orbits)
            verdicts = spec.Keys.Select(k => OrbitOutput.Describe(AttractorAnalysis.Quick(k.Coeffs, spec.Aspect))).ToArray();
        else
        {
            using var scorer = new Scorer(spec.Aspect, maxIterations: spec.ScoreMaxIter);
            var ev = scorer.Evaluate(spec.Keys.Select(k => QuadraticMap.FromArray(k.Coeffs.Select(v => (float)v).ToArray())).ToList());
            verdicts = ev.Select(e => $"score {e.Score:F2} ({e.Metrics.Family}){(e.Score < spec.Dead ? " - below the dead threshold" : "")}").ToArray();
        }
        int problems = 0;
        for (int i = 0; i < spec.Keys.Count; i++)
        {
            ResolvedKey k = spec.Keys[i];
            string when = k.T is { } t ? $"{S(t)} s (frame {S(spec.FrameOf(t))})" : i == 0 ? "0 s" : spec.Motion == "keyframes" && !spec.Closed && i == spec.Keys.Count - 1 ? "end" : "paced";
            string view = k.View is null ? "" : k.View.Auto ? "  view auto" : $"  view [{S(k.View.Cx)}, {S(k.View.Cy)}, {S(k.View.Hh)}]";
            Console.WriteLine($"  key {i + 1} {k.Id,-16} at {when}{view}: {verdicts[i]}");
            if (orbits && (spec.Motion != "static") && !verdicts[i].StartsWith("chaotic", StringComparison.Ordinal))
                problems++;
        }
        if (orbits && spec.Motion != "static" && problems > 0)
            Console.WriteLine($"  ! {problems} key(s) are not strange attractors: walks, loops and tours need chaotic keys (search --mode attractor).");

        CameraSpec c = r.Camera;
        string cam = $"camera: {c.Type}, smooth {S(spec.CamSmooth)} s" + (spec.Zoom != 1 ? $", zoom {S(spec.Zoom)}" : "");
        if (spec.CameraKeys.Count > 0)
            cam += $", {spec.CameraKeys.Count} key(s) at " + string.Join(", ", spec.CameraKeys.Select(k => $"{S(k.T)} s"));
        int keyViews = spec.Keys.Count(k => k.View != null);
        if (keyViews > 0)
            cam += $", {keyViews} view(s) on motion keys" + (spec.AutoKeysForViewless && keyViews < spec.Keys.Count ? " (the other keys follow the auto camera)" : "");
        if (spec.CameraKeys.Count + keyViews > 1)
            cam += $", {spec.Interp} between keys";
        Console.WriteLine(cam);

        Console.WriteLine($"look: {Palettes.NameOf(TakeResolver.Palette(r))}" + (orbits
            ? $", gamma {S(r.Look.Gamma ?? 1)}, knee {S(r.Look.Knee ?? OrbitDensityRenderer.DefaultKnee)}, exposure x{S(r.Look.ExposureScale ?? 1)}"
            : $", colour scale {S(r.Look.ColorScale ?? Renderer.DefaultColorScale)}"));
        Console.WriteLine("render: " + (orbits
            ? $"transient {spec.Transient}, plotted {spec.Plotted}, rng {spec.RngSeed}, cycles {r.Render.Cycles ?? "hide"}"
            : $"maxiter {r.Render.MaxIter ?? 5000}") + $"; post: dissolve {S(r.Post.Dissolve)} s");

        string hash = spec.Hash();
        string status = !File.Exists(bakePath) ? "not baked yet"
            : PathFile.Load(bakePath).Source?.Hash == hash ? "up to date"
            : "stale (the recipe changed since)";
        Console.WriteLine($"bake: {bakePath} - {status} (recipe hash {hash})");
        return 0;
    }
}
