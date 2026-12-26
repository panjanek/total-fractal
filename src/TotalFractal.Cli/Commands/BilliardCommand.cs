using System.Diagnostics;
using System.Text.Json;
using TotalFractal.Cli.Billiards;
using TotalFractal.Cli.Output;
using TotalFractal.Infrastructure;

namespace TotalFractal.Cli.Commands;

internal static class BilliardCommand
{
    public static int Run(CliArgs args)
    {
        if (args.Flag("help"))
        {
            Console.WriteLine(Help);
            return 0;
        }
        try
        {
            var r = BilliardRecipe.Load(args.RequiredPositional("FILE.billiard.json"));
            r.Apply(args);
            return Render(args, r);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or
                                   ArgumentException or InvalidOperationException)
        {
            throw new CliException($"billiard: {ex.Message}");
        }
    }

    private static int Render(CliArgs a, BilliardRecipe r)
    {
        var plan = new BilliardPlan(r, a.Int("workers", Environment.ProcessorCount));
        bool check = a.Flag("check"), profile = a.Flag("profile");
        string? output = a.Str("out"), poster = a.Str("poster"), save = a.Str("save-recipe");
        bool still = output?.EndsWith(".png", StringComparison.OrdinalIgnoreCase) == true;
        int frame = a.Int("frame", 0);
        var job = new FrameJob
        {
            Width = r.Width, Height = r.Height, Video = a.Str("video"), OutDir = still ? null : output,
            Fps = r.Fps, Ffmpeg = a.Str("ffmpeg", "ffmpeg"), Codec = a.Str("codec", "libx264"),
            Crf = a.Int("crf", 16), Start = a.Int("start", 0), End = a.Int("end", r.Frames),
            Every = a.Int("every", 1), Overwrite = a.Flag("overwrite")
        };
        a.EnsureAllUsed();
        if (!check && output == null && job.Video == null && save == null)
            throw new CliException("Use --out FILE.png, --out DIR or --video FILE.mp4.");
        if (job.Video != null && ((r.Width | r.Height) & 1) != 0)
            throw new CliException("Video dimensions must be even.");
        if (job.Start < 0 || job.Start >= job.End || job.End > r.Frames || job.Every < 1 ||
            frame < 0 || frame >= r.Frames || job.Crf is < 0 or > 51)
            throw new CliException("Invalid frame range or CRF.");
        if (still && (job.Video != null || a.Has("start") || a.Has("end") || a.Has("every")) ||
            a.Has("frame") && !still && !check || output?.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) == true)
            throw new CliException("Use --frame with --out FILE.png, or --out DIR and/or --video FILE.mp4 for a sequence.");
        if (poster != null && (!poster.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || job.Video == null ||
            r.Poster < job.Start || r.Poster >= job.End || (r.Poster - job.Start) % job.Every != 0))
            throw new CliException("Use --poster FILE.png with a video containing the poster frame.");
        if (save != null && !save.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new CliException("Use --save-recipe FILE.billiard.json.");

        string title = r.Name ?? r.Plot.Study;
        Console.WriteLine($"{title} | {r.Plot.Type} | {r.Width}x{r.Height} | {r.Frames} frames at {r.Fps} fps");
        if (save != null) r.Save(save);
        if (check || output == null && job.Video == null) return 0;

        int frames = 0;
        var timer = new Stopwatch();
        void Draw(int i, byte[] buffer)
        {
            timer.Start();
            plan.Draw(i, buffer);
            timer.Stop();
            frames++;
            if (still || poster != null && i == r.Poster)
                ScreenshotWriter.Save(buffer, r.Width, r.Height, still ? output! : poster!);
        }
        int result = 0;
        if (still) Draw(frame, new byte[4 * r.Width * r.Height]);
        else result = FrameOutput.Write(job, r.Frames, r.Fps, title, (i, buffer, _) => Draw(i, buffer));
        if (profile && frames > 0) Console.WriteLine($"billiard profile: {timer.Elapsed.TotalMilliseconds / frames:F2} ms/frame excluding output");
        return result;
    }

    private const string Help = """
tfractal billiard FILE.billiard.json [options]

  Plot     surface: lantern, three-flights, staircase, nautilus, doublet, orchid, kite, crossing
           portrait: archipelago (long trajectories, optional ring starts and temporal exposure)
           map: position, angle, heading, momentum, length, sensitivity, timed-position,
                exit, escape-time, survival (--ss N)
           --points N --workers N --palette NAME --gain G
  Motion   --frames N or --duration SECONDS --fps 30
  Output   --width 1280 --height 720 --out FILE.png [--frame N] or --out DIR and/or --video FILE.mp4
           --poster FILE.png [--poster-frame N] --start N --end N --every N --overwrite --crf 16
           --ffmpeg PATH --codec libx264 --check --save-recipe FILE.billiard.json --profile
  Recipe   sampling.pattern for surfaces: r2 (default), stratified, random
           plot.splatSigma for surfaces and portraits: Gaussian width in pixels (0.25 to 3)
See examples/billiards/README.md for the table geometry, sampling and camera conventions.
""";
}
