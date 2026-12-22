using System.Diagnostics;
using System.Text.Json;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Sections;
using TotalFractal.Infrastructure;

namespace TotalFractal.Cli.Commands;

internal static class SectionCommand
{
    public static int Run(CliArgs args)
    {
        string? path = args.Positional();
        if (args.Flag("help") || path == "help")
        {
            Console.WriteLine(Help);
            return 0;
        }
        try
        {
            var recipe = path == null ? new SectionRecipe() : SectionRecipe.Load(path);
            recipe.Apply(args);
            recipe.Validate();
            return Render(args, recipe);
        }
        catch (AggregateException ex) when (ex.Flatten().InnerExceptions.All(e => e is CliException))
        {
            throw new CliException(ex.Flatten().InnerExceptions[0].Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException or ArgumentException)
        {
            throw new CliException($"section: {ex.Message}");
        }
    }

    private static int Render(CliArgs a, SectionRecipe r)
    {
        var plot = new SectionPlot(r);
        int workers = a.Int("workers", Environment.ProcessorCount);
        bool check = a.Flag("check");
        bool profile = a.Flag("profile");
        string? output = a.Str("out"), poster = a.Str("poster"), save = a.Str("save-recipe"), cache = a.Str("cache");
        var job = new FrameJob
        {
            Width = r.Width,
            Height = r.Height,
            Video = a.Str("video"),
            Fps = r.Fps,
            Ffmpeg = a.Str("ffmpeg", "ffmpeg"),
            Codec = a.Str("codec", "libx264"),
            Crf = a.Int("crf", 16),
            Start = a.Int("start", 0),
            End = a.Int("end", r.Frames),
            Every = a.Int("every", 1),
            Overwrite = a.Flag("overwrite")
        };
        bool still = output?.EndsWith(".png", StringComparison.OrdinalIgnoreCase) == true;
        int frame = a.Int("frame", 0);
        if (!still) job.OutDir = output;
        if (!check && output == null && job.Video == null && save == null)
            throw new CliException("Use --out FILE.png, --out DIR or --video FILE.mp4.");
        if (job.Video != null && ((r.Width | r.Height) & 1) != 0) throw new CliException("Video dimensions must be even.");
        if (job.Start < 0 || job.Start >= job.End || job.End > r.Frames || job.Every < 1 || frame < 0 || frame >= r.Frames ||
            workers <= 0 || job.Crf is < 0 or > 51)
            throw new CliException("Check frame range, workers and CRF.");
        if (still && (job.Video != null || a.Has("start") || a.Has("end") || a.Has("every")) ||
            a.Has("frame") && !still && !check || output?.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) == true)
            throw new CliException("Use --frame with --out FILE.png, or --out DIR and/or --video FILE.mp4 for a sequence.");
        if (poster != null && (!poster.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || job.Video == null ||
            r.Poster < job.Start || r.Poster >= job.End || (r.Poster - job.Start) % job.Every != 0))
            throw new CliException("Use --poster FILE.png with a video containing the poster frame.");
        if (save != null && !save.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new CliException("Use --save-recipe FILE.section.json.");
        a.EnsureAllUsed();
        string title = r.Name ?? $"{r.System} {r.Event} {r.Axes}";
        Console.WriteLine($"{title} | {r.Width}x{r.Height} | {r.Frames} frames at {r.Fps} fps");
        if (save != null) r.Save(save);
        if (check || output == null && job.Video == null) return 0;

        var recorder = new SectionRecorder(r, workers);
        var sweep = r.Window > 0 ? new SectionSweep(r, workers, cache) : null;
        Gravity field = r.Field(r.At(0));
        Hit[]? fixedHits = null;
        Dictionary<double, Hit[]> batch = new();
        Hit[] Samples(int index, FrameState f)
        {
            if (r.MovingField)
            {
                field = r.Field(f);
                return recorder.Record(field, f, [recorder.Cut(f)])[0];
            }
            if (!r.MovingCut || r.Frames == 1)
                return fixedHits ??= recorder.Fixed(field, f, cache);
            // Bound the number of simultaneous cut streams, even for long movies.
            double cut = recorder.Cut(f);
            if (!batch.TryGetValue(cut, out var hits))
            {
                batch.Clear();
                int count = still ? 1 : Math.Clamp((int)(5e6 / (r.Time * r.Orbits)), 1, 128);
                var targets = new SortedSet<double>();
                for (long i = index; i < job.End && targets.Count < count; i += job.Every)
                    targets.Add(recorder.Cut(r.At((int)i)));
                double[] cuts = targets.ToArray();
                Hit[][] groups = recorder.Record(field, f, cuts);
                for (int i = 0; i < cuts.Length; i++) batch.Add(cuts[i], groups[i]);
                hits = batch[cut];
            }
            return hits;
        }

        var sampling = new Stopwatch();
        var drawing = new Stopwatch();
        long pointCount = 0;
        int frameCount = 0;
        void Draw(int index, byte[] buffer)
        {
            if (profile) sampling.Start();
            FrameState f = r.At(index);
            Exposure[] events;
            if (sweep != null)
                events = sweep.At(index, still ? index + 1 : job.End!.Value).ToArray();
            else
            {
                var hits = Samples(index, f);
                events = [new Exposure(hits, field, f, 1)];
            }
            if (profile)
            {
                sampling.Stop();
                drawing.Start();
            }
            int plotted = plot.Draw(events, f, index, buffer);
            if (profile)
            {
                drawing.Stop();
                pointCount += plotted;
                frameCount++;
            }
            if (plotted == 0) throw new CliException($"No visible points at frame {index}. Check the event, view, time and speed cutoff.");
            if (still || (poster != null && index == r.Poster))
            {
                Console.WriteLine($"frame {index}: {plotted} plotted points");
                ScreenshotWriter.Save(buffer, r.Width, r.Height, still ? output! : poster!);
            }
        }
        int result = 0;
        if (still) Draw(frame, new byte[4 * r.Width * r.Height]);
        else result = FrameOutput.Write(job, r.Frames, r.Fps, title, (index, buffer, _) => Draw(index, buffer));
        if (profile && frameCount > 0)
            Console.WriteLine($"section profile: {frameCount} frames | {pointCount / frameCount} points/frame | " +
                $"samples {sampling.Elapsed.TotalMilliseconds / frameCount:F2} ms/frame | draw {drawing.Elapsed.TotalMilliseconds / frameCount:F2} ms/frame");
        return result;
    }

    private const string Help = """
tfractal section [FILE.section.json] [options]

  System   --system binary|triangle|square --dimensions 2|3 --mu .02 --third .3333333333333333
           --jacobi 3.235 --time 12000 --step .13 --guard .000005 --tolerance .000001
           --seed 100 --orbits 1 --launch section|volume|corners --workers N
           --launch-yaw DEG --launch-pitch DEG --fan DEG (spread one launch over N orbits)
           --retries N retry rejected flights with nearby fan headings or fresh seeds (default 0)
           --initial x,y,z,dx,dy,dz (one position and velocity direction)
           --initial-speed V set speed and derive Jacobi instead (requires --initial)
           corners replicates the initial fan around a square. Use a multiple of four orbits.
  Event    --event x|y|z --level 0 --direction both|up|down
           or x-max|x-min|y-max|y-min|z-max|z-min|speed-max|speed-min|radius-max|radius-min|periapsis|apoapsis
           --heading DEGREES for x extrema. --max-speed V filters events.
  Plot     --axes dx,dy[,DEPTH] --color y --range .625,-.625 --view LEFT,RIGHT,BOTTOM,TOP
           Coordinates x y z dx dy dz speed t dt orbit along across rho r radius lx ly lz
           azimuth bearing inclination vzRatio. Prefix with next. or next2. and/or asinh. log. log1p. abs.
           --palette prism|lagoon|aqua|rose|ice|orchid|white|ember --gain 2 --size 1 --normalize-velocity
           --blend additive (original), density (hue from event), heat (palette from density)
           --yaw 0 --pitch 0 --roll 0 --rock 0 --depth-center 0 --depth-scale 1 --zoom 1
           --fit-axes fit the horizontal range before rotation for unequal axis units
  Flight   --flight use a perspective camera with three plot coordinates
           --eye 0,0,1.3 --stop-at 0,0,0 (right, up, toward viewer in view heights)
           --arrive .6 fraction of film before stopping, independent of mesh motion
           --fov 60 vertical degrees, --fade 0 half-light distance in view heights (0 disables)
  Motion   --frames N or --duration SECONDS --fps 30 --motion linear|cycle|loop|ease
           --to-level etc. Animate level, heading, jacobi, mu, third, max-speed, yaw, pitch, roll, zoom, gain.
           --to-launch-yaw DEG --to-launch-pitch DEG rotate the initial velocity at fixed speed.
           --to-initial-x X --to-initial-y Y --to-initial-z Z move the explicit launch point at the specified Jacobi constant.
           --window N average nearby clouds at the current camera with radius N in physical samples (default 0)
           --samples N physical samples for a windowed linear or eased sweep (default one per frame)
           --interlace stagger launch directions or seeds across the window
  Output   --width 1280 --height 720 --out FILE.png [--frame N] or --out DIR and/or --video FILE.mp4
           --poster FILE.png [--poster-frame N] --start N --end N --every N --overwrite --crf 16
           --ffmpeg PATH --codec libx264 --cache DIR (fixed or windowed events) --check --save-recipe FILE.section.json
           --profile report sampling and drawing times, excluding output
See examples/sections for recipes and projection conventions.
""";
}
