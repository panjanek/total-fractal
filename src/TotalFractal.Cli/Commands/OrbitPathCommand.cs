using System.Diagnostics;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
using TotalFractal.Rendering;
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
        string aspectArg = a.Str("aspect", "16:9");
        a.Aspect("aspect", 16f / 9f);
        int colorMap = a.ColorMap("colormap", 6);
        OrbitSettings os = OrbitOutput.ReadOverrides(a, new OrbitSettings());
        string outPath = a.Str("out", "path.json");
        string? saveRecipe = a.Str("save-recipe");
        string? family = a.Str("family");
        a.EnsureAllUsed();

        if (frames < 2)
            throw new CliException("A path needs at least 2 frames.");
        if (fps <= 0 || step <= 0 || jitter < 0)
            throw new CliException("--fps and --step must be positive, --jitter >= 0.");

        var sw = Stopwatch.StartNew();
        List<(string id, double[] coeffs)> keys = Keys(mode, key, keysArg, keyfile, coeffsArg, candidatesArg);
        var keySpecs = keys.Select(k => new KeySpec { Id = k.id, Coeffs = k.coeffs }).ToList();
        bool walking = mode is "walk" or "tour";
        var recipe = new TakeRecipe
        {
            Mode = "orbits",
            Family = family,
            Duration = frames / fps,
            Fps = fps,
            Aspect = aspectArg,
            Seed = seed,
            Motion = new MotionSpec
            {
                Type = mode,
                Keys = mode == "tour" ? keySpecs : null,
                Start = mode == "tour" ? null : keySpecs[0],
                Speed = walking ? step * fps : null,
                Jitter = walking ? jitter : null,
                MinFill = minFillArg,
                MinLyapunov = minLyapArg,
                Planes = mode == "loop" ? planes : null,
                Scale = mode == "loop" ? scale : null,
                Xfade = mode == "tour" ? xfade : null,
            },
            Camera = new CameraSpec { Smooth = camSmooth },
            Look = new LookSpec
            {
                Palette = PaletteSpec.Of(Palettes.NameOf(colorMap)),
                Gamma = os.Gamma != 1f ? TakeResolver.ToDouble(os.Gamma) : null,
                Knee = os.Knee != OrbitDensityRenderer.DefaultKnee ? TakeResolver.ToDouble(os.Knee) : null,
            },
            Render = new RenderSpec
            {
                Transient = os.Transient,
                Plotted = os.Plotted,
                RngSeed = os.RngSeed,
                Cycles = os.HideCycles ? null : "show",
            },
        };
        // Points per pixel is quality (a take gets it from its profile); keep the path file's as given here.
        return PathCommand.BakeAndSave(recipe, outPath, saveRecipe, sw, p => p.Orbits!.PointsPerPixel = os.PointsPerPixel);
    }

    private static List<(string, double[])> Keys(string mode, string? key, string? keys, string? keyfile, string? coeffs, string? candidates)
    {
        if (mode == "tour")
        {
            if ((keys != null ? 1 : 0) + (keyfile != null ? 1 : 0) != 1 || key != null || coeffs != null)
                throw new CliException("--mode tour needs --keys ID,ID,... (with --candidates) or --keyfile FILE.");
            var list = keyfile != null
                ? Coeffs.ReadFile(keyfile).Select(k => (k.id, k.map.ToArray().Select(TakeResolver.ToDouble).ToArray())).ToList()
                : Lookup(keys!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), candidates);
            if (list.Count < 2)
                throw new CliException("A tour needs at least 2 keyframe attractors.");
            return list;
        }
        if ((key != null ? 1 : 0) + (coeffs != null ? 1 : 0) != 1 || keys != null || keyfile != null)
            throw new CliException($"--mode {mode} needs one start: --key ID (with --candidates) or --coeffs LIST.");
        return coeffs != null
            ? new List<(string, double[])> { ("coeffs", Coeffs.Parse(coeffs).ToArray().Select(TakeResolver.ToDouble).ToArray()) }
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
}
