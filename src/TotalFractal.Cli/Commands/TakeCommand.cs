using System.Globalization;
using System.Diagnostics;
using TotalFractal.Cli.Modes;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal bake RECIPE: recipe -> bake file (per-frame path) + strip, if it is missing or stale.
/// tfractal take RECIPE: the same, then render it with a quality profile.
/// A bake is current when its stored hash equals the hash of the recipe's resolved bake inputs, so
/// look changes (palette, exposure scale) and profile changes never re-bake.
/// </summary>
public static class TakeCommand
{
    public static int Bake(CliArgs a)
    {
        string recipePath = a.RequiredPositional("recipe file (tfractal bake x.take.json)");
        string bakePath = a.Str("out") ?? RecipeFile.DefaultBakePath(recipePath);
        bool force = a.Flag("force");
        a.EnsureAllUsed();
        TakeRecipe recipe = RecipeFile.Load(recipePath);
        EnsureBake(recipe, recipePath, bakePath, force, frozen: false);
        return 0;
    }

    public static int Take(CliArgs a)
    {
        string recipePath = a.RequiredPositional("recipe file (tfractal take x.take.json)");
        string profileName = a.Str("profile", Profiles.Default);
        string? profilesFile = a.Str("profiles");
        string bakePath = a.Str("bake") ?? RecipeFile.DefaultBakePath(recipePath);
        bool rebake = a.Flag("rebake"), frozen = a.Flag("frozen");
        string? video = a.Str("video");
        string? outDir = a.Str("out");

        TakeRecipe recipe = RecipeFile.Load(recipePath);
        string recipeDir = Path.GetDirectoryName(Path.GetFullPath(recipePath)) ?? ".";
        var (profiles, source) = Profiles.Load(profilesFile, recipeDir);
        RenderProfile p = Profiles.Get(profiles, profileName);
        p.Width = a.Int("width", p.Width);
        if (a.Has("height"))
            p.Height = a.Int("height", 0);
        p.Ss = a.Int("ss", p.Ss);
        p.Ppp = a.Float("ppp", p.Ppp);
        p.Codec = a.Str("codec", p.Codec);
        p.Crf = a.Int("crf", p.Crf);
        p.Every = a.Int("every", p.Every);
        p.MaxIterScale = a.Double("maxiter-scale", p.MaxIterScale);
        if (a.Has("fps"))
            p.Fps = a.Double("fps", recipe.Fps);
        int? seeds = OrbitOutput.SeedsOverride(a);
        int start = a.Int("start", 0);
        int? end = a.Has("end") ? a.Int("end", 0) : null;
        bool overwrite = a.Flag("overwrite");
        int? writers = a.Has("writers") ? a.Int("writers", 4) : null;
        string ffmpeg = a.Str("ffmpeg", "ffmpeg");
        a.EnsureAllUsed();
        if (rebake && frozen)
            throw new CliException("--rebake and --frozen contradict each other.");
        if (video is null && outDir is null)
            video = $"{RecipeFile.Stem(recipePath)}_{profileName}.mp4";

        if (p.Fps is double fps && fps != recipe.Fps)
        {
            if (!(fps > 0))
                throw new CliException("fps must be positive.");
            recipe.Fps = fps;
            if (a.Str("bake") is null) // a bake of its own per rate, so switching profiles does not re-bake every time
                bakePath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(bakePath)) ?? ".",
                    $"{RecipeFile.Stem(recipePath)}_{fps.ToString("0.###", CultureInfo.InvariantCulture)}fps.bake.json");
        }
        TakeResolver.Validate(recipe);
        PathFile path = EnsureBake(recipe, recipePath, bakePath, rebake, frozen);
        var job = new FrameJob
        {
            Seeds = seeds,
            OutDir = outDir,
            Video = video,
            Ffmpeg = ffmpeg,
            Start = start,
            End = end,
            Overwrite = overwrite,
        };
        if (writers is { } wr)
            job.Writers = wr;
        return Render(recipe, path, bakePath, p, $"{profileName}{(source != null ? $" ({source})" : "")}", job);
    }

    /// <summary>
    /// Render a baked take: the look from the recipe as it is now (no re-bake needed for it), size and quality
    /// from the profile. <paramref name="job"/> brings the outputs, range and ffmpeg; the rest is filled in here.
    /// </summary>
    public static int Render(TakeRecipe recipe, PathFile path, string bakePath, RenderProfile p, string profileLabel, FrameJob job)
    {
        ViewMode mode = ViewModes.Get(recipe.Mode);
        if (path.Mode != mode)
            throw new CliException($"{bakePath} is a {path.Panel} bake but the recipe is {recipe.Mode} mode; re-bake it.");

        mode.ApplyLook(path, recipe, p.Ppp);
        float aspect = RecipeFile.ParseAspect(recipe.Aspect);
        var (w, h) = p.Size(aspect);
        job.Width = w;
        job.Height = h;
        job.Ss = p.Ss;
        job.Orbits = path.Orbits;
        job.ExposureScale = (float)(recipe.Look.ExposureScale?.At(0) ?? 1);
        job.Codec = p.Codec;
        job.Crf = p.Crf;
        job.Fps = recipe.Fps;
        job.Every = p.Every;
        job.Dissolve = (float)recipe.Post.Dissolve;
        job.Look = LookTimeline.For(recipe, path.Frames.Count);
        ScaleIterations(path, job, p.MaxIterScale);
        Console.WriteLine($"profile {profileLabel}: {w}x{h}, " +
                          mode.DescribeQuality(p, path) +
                          $", {recipe.Look.Palette?.ToString() ?? Palettes.NameOf(path.Render.ColorMap)}, crf {p.Crf}{(p.Every > 1 ? $", every {p.Every}" : "")}" +
                          (p.MaxIterScale != 1 ? $", iterations x{p.MaxIterScale:G3}" : "") +
                          (job.Look != null ? ", animated look" + (recipe.Post.FadeIn > 0 ? $", fade in {recipe.Post.FadeIn:G3} s" : "") +
                                              (recipe.Post.FadeOut > 0 ? $", fade out {recipe.Post.FadeOut:G3} s" : "") : ""));
        return FramesCommand.Render(path, job);
    }

    /// <summary>Profile maxIterScale: scales the iteration limit every mode renderer reads (the path's, or the per-frame look's).</summary>
    private static void ScaleIterations(PathFile path, FrameJob job, double scale)
    {
        if (scale == 1)
            return;
        if (!(scale > 0))
            throw new CliException($"maxIterScale must be positive (got {scale}).");
        static int Scaled(int n, double s) => Math.Max(10, (int)Math.Round(n * s));
        path.Render.MaxIterations = Scaled(path.Render.MaxIterations, scale);
        if (job.Look is { } look)
            job.Look = f =>
            {
                FrameLook l = look(f);
                return l with { MaxIter = Scaled(l.MaxIter, scale) };
            };
    }

    /// <summary>Load the bake if it is current (or frozen), otherwise bake the recipe and save it.</summary>
    public static PathFile EnsureBake(TakeRecipe recipe, string recipePath, string bakePath, bool force, bool frozen)
    {
        if (frozen)
        {
            if (!File.Exists(bakePath))
                throw new CliException($"--frozen: no bake at {bakePath}.");
            PathFile frozenPath = PathFile.Load(bakePath);
            Console.WriteLine($"using frozen bake {bakePath}" + (frozenPath.Source is { } fs ? $" ({fs.Tool}, {fs.Baked})" : ""));
            return frozenPath;
        }

        string recipeDir = Path.GetDirectoryName(Path.GetFullPath(recipePath)) ?? ".";
        BakeSpec spec = TakeResolver.Resolve(recipe, recipeDir);
        string hash = spec.Hash();
        string reason;
        if (force)
            reason = "forced";
        else if (!File.Exists(bakePath))
            reason = "no bake yet";
        else
        {
            PathFile existing = PathFile.Load(bakePath);
            if (existing.Source?.Hash == hash)
            {
                Console.WriteLine($"bake {bakePath} is up to date ({hash})");
                return existing;
            }
            reason = existing.Source is null ? "the existing file has no recipe hash" : "the recipe changed";
        }

        Console.WriteLine($"baking {recipe.Name ?? Path.GetFileName(recipePath)} ({reason}): {recipe.Mode}, {spec.Motion}, " +
                          $"{spec.Frames} frames ({recipe.Duration:G4} s @ {recipe.Fps:G4} fps)");
        var sw = Stopwatch.StartNew();
        BakeResult b = Baker.Bake(spec, recipe, Console.WriteLine);
        b.Path.Source = Baker.Source(Path.GetFileName(recipePath), spec);
        Baker.Save(b, bakePath, Console.WriteLine);
        Console.WriteLine($"baked in {sw.Elapsed.TotalSeconds:F1}s ({hash})");
        return b.Path;
    }
}
