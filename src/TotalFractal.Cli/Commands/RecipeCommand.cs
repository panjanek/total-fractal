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
        static string Speed(ValueCurve v) => v.IsConstant ? $"{v}/s" : $"{v} per s";

        Console.WriteLine($"{r.Name ?? Path.GetFileName(recipePath)}: {r.Mode} mode, {S(r.Duration)} s @ {S(r.Fps)} fps = {spec.Frames} frames, aspect {spec.Aspect:F3}, seed {r.Seed}");
        Console.WriteLine("motion: " + spec.Motion + spec.Motion switch
        {
            "keyframes" => $", {spec.Spline}{(spec.Spline == "catmull-rom" ? $" alpha {S(spec.Alpha)}" : "")}{(spec.Closed ? ", closed" : "")}, " +
                           $"pace {S(spec.Pace)}, repair {spec.RepairPasses} passes below {S(spec.Dead)}" +
                           (spec.EaseTime is { } et ? $", eases take {S(et)} s" : ""),
            "walk" => $", speed {Speed(spec.Speed)}, jitter {S(spec.Jitter)}",
            "tour" => $", speed {Speed(spec.Speed)}, jitter {S(spec.Jitter)}, {S(spec.Xfade)} s cross-dissolves",
            "loop" => $", best of {spec.Planes} planes x {S(spec.Scale)}",
            "curve" => $": {spec.Curve!.Describe(spec.CurveDims)}{(spec.Curve.Closed ? ", seamless loop" : "")}" +
                       (orbits ? "" : $", {spec.Curve.Samples} points per turn, pace {S(spec.Pace)}"),
            _ => "",
        } + (spec.Dims != null && spec.Motion != "curve" ? $"; moves only {string.Join(", ", spec.Dims.Select(d => $"a{d + 1}"))}" : ""));

        if (spec.Curve is { } curve)
        {
            // Rate the shape at 24 points the way the bake sees it.
            int n = 24;
            var pts = Enumerable.Range(0, n).Select(i => curve.Coeffs(spec.CurveDims, curve.Theta(i / (double)n))).ToList();
            if (orbits)
            {
                int chaotic = pts.Count(c => AttractorAnalysis.Quick(c, spec.Aspect).Chaotic);
                Console.WriteLine($"  shape: {chaotic} of {n} points along it are strange attractors" +
                                  (chaotic < n ? " (the rest render as dots or cycles; dissolves cover sudden pops)" : ""));
            }
            else
            {
                using var sc = new Scorer(spec.Aspect, maxIterations: spec.ScoreMaxIter);
                var ev = sc.Evaluate(pts.Select(c => QuadraticMap.FromArray(c.Select(v => (float)v).ToArray())).ToList());
                Console.WriteLine($"  shape: score min {ev.Min(e => e.Score):F2}, mean {ev.Average(e => e.Score):F2} at {n} points" +
                                  (ev.Count(e => e.Score < spec.Dead) is int dead and > 0 ? $" ({dead} below the dead threshold)" : ""));
            }
        }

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
            string timing = (k.Hold is { } hd ? $", hold {S(hd)} s" : "") + (k.Ease is { } ez ? $", ease {ez}" : "");
            Console.WriteLine($"  key {i + 1} {k.Id,-16} at {when}{timing}{view}: {verdicts[i]}");
            if (orbits && (spec.Motion != "static") && !verdicts[i].StartsWith("chaotic", StringComparison.Ordinal))
                problems++;
        }
        if (orbits && spec.Motion != "static" && problems > 0)
            Console.WriteLine($"  ! {problems} key(s) are not strange attractors: walks, loops and tours need chaotic keys (search --mode attractor).");

        CameraSpec c = r.Camera;
        string cam = $"camera: {c.Type}, smooth {S(spec.CamSmooth)} s" + (!(spec.Zoom.IsConstant && spec.Zoom.V[0] == 1) ? $", zoom {spec.Zoom}" : "");
        if (spec.CameraKeys.Count > 0)
            cam += $", {spec.CameraKeys.Count} key(s) at " + string.Join(", ", spec.CameraKeys.Select(k => $"{S(k.T)} s"));
        int keyViews = spec.Keys.Count(k => k.View != null);
        if (keyViews > 0)
            cam += $", {keyViews} view(s) on motion keys" + (spec.AutoKeysForViewless && keyViews < spec.Keys.Count ? " (the other keys follow the auto camera)" : "");
        if (spec.CameraKeys.Count + keyViews > 1)
            cam += $", {spec.Interp} between keys";
        Console.WriteLine(cam);

        static string V(ValueCurve? v, double def) => v?.ToString() ?? def.ToString("0.###", CultureInfo.InvariantCulture);
        Console.WriteLine($"look: {r.Look.Palette?.ToString() ?? Palettes.NameOf(TakeResolver.Palette(r))}" + (orbits
            ? $", gamma {V(r.Look.Gamma, 1)}, knee {V(r.Look.Knee, OrbitDensityRenderer.DefaultKnee)}, exposure x{V(r.Look.ExposureScale, 1)}"
            : $", colour scale {V(r.Look.ColorScale, Renderer.DefaultColorScale)}"));
        Console.WriteLine("render: " + (orbits
            ? $"transient {spec.Transient}, plotted {spec.Plotted}, rng {spec.RngSeed}, cycles {r.Render.Cycles ?? "hide"}"
            : $"maxiter {V(r.Render.MaxIter, 5000)}") + $"; post: dissolve {S(r.Post.Dissolve)} s" +
            (r.Post.FadeIn > 0 ? $", fade in {S(r.Post.FadeIn)} s" : "") + (r.Post.FadeOut > 0 ? $", fade out {S(r.Post.FadeOut)} s" : ""));

        string hash = spec.Hash();
        string status = !File.Exists(bakePath) ? "not baked yet"
            : PathFile.Load(bakePath).Source?.Hash == hash ? "up to date"
            : "stale (the recipe changed since)";
        Console.WriteLine($"bake: {bakePath} - {status} (recipe hash {hash})");
        return 0;
    }
}
