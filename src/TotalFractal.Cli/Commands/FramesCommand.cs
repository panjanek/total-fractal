using System.Diagnostics;
using OpenTK.Mathematics;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal frames: render a path.json to a PNG sequence and/or straight to a video through ffmpeg.
/// One process, one GL context: the GPU renders a 1080p frame in a few ms, so throughput is set by
/// PNG encoding (parallel workers) or the video encoder. PNG runs are resumable: existing frames are
/// skipped, and --start/--end split long renders into chunks.
/// </summary>
public static class FramesCommand
{
    public static int Run(CliArgs a)
    {
        PathFile path = PathFile.Load(a.Required("path"));
        bool orbits = path.IsOrbits;
        bool escapeOnlyGiven = a.Has("ss") || a.Has("maxiter") || a.Has("color-scale");
        var job = new FrameJob
        {
            Width = a.Int("width", 1920),
            Height = a.Int("height", 1080),
            Ss = a.Int("ss", 2),
            Orbits = orbits ? OrbitOutput.ReadOverrides(a, path.Orbits!) : null,
            Seeds = orbits ? OrbitOutput.SeedsOverride(a) : null,
            ExposureScale = orbits ? a.Float("exposure-scale", 1f) : 1f,
        };
        RenderSettings s = path.Render;
        s.MaxIterations = a.Int("maxiter", s.MaxIterations);
        s.ColorMap = a.ColorMap("colormap", s.ColorMap);
        s.ColorScale = a.Float("color-scale", s.ColorScale);
        job.OutDir = a.Str("out");
        job.Video = a.Str("video");
        job.Codec = a.Str("codec", job.Codec);
        job.Crf = a.Int("crf", job.Crf);
        job.Ffmpeg = a.Str("ffmpeg", job.Ffmpeg);
        job.Fps = a.Float("fps", (float)path.Fps);
        job.Start = a.Int("start", 0);
        job.End = a.Int("end", path.Frames.Count);
        job.Every = a.Int("every", 1);
        job.Overwrite = a.Flag("overwrite");
        job.Writers = a.Int("writers", job.Writers);
        job.Dissolve = a.Float("dissolve", job.Dissolve);
        a.EnsureAllUsed();
        if (orbits && escapeOnlyGiven)
            Console.WriteLine("note: --ss, --maxiter and --color-scale are not used for orbit paths (raise --ppp for less grain).");
        return Render(path, job);
    }

    /// <summary>Render <paramref name="path"/> (with its Render/Orbits settings as given) as described by <paramref name="job"/>.</summary>
    public static int Render(PathFile path, FrameJob job)
    {
        bool orbits = path.IsOrbits;
        int w = job.Width, h = job.Height, ss = job.Ss, every = job.Every, writers = job.Writers;
        OrbitSettings? os = orbits ? job.Orbits ?? path.Orbits : null;
        int? seeds = job.Seeds;
        float exposureScale = job.ExposureScale, dissolve = job.Dissolve;
        RenderSettings s = path.Render;
        string? outDir = job.OutDir, video = job.Video;
        double fps = job.Fps > 0 ? job.Fps : path.Fps;
        int start = job.Start, end = job.End ?? path.Frames.Count;
        bool overwrite = job.Overwrite;

        if (outDir is null && video is null)
            throw new CliException("Give --out DIR (PNG frames) and/or --video FILE.mp4.");
        if (ss < 1 || ss > 8)
            throw new CliException("--ss must be 1..8.");
        start = Math.Clamp(start, 0, path.Frames.Count);
        end = Math.Clamp(end, start, path.Frames.Count);
        if (every < 1)
            throw new CliException("--every must be >= 1.");
        if (exposureScale <= 0f)
            throw new CliException("--exposure-scale must be positive.");
        float aspect = (float)w / h;
        if (Math.Abs(aspect / path.Aspect - 1f) > 0.02f)
            Console.WriteLine($"note: path was framed for aspect {path.Aspect:F3}, rendering {aspect:F3} - framing keeps the half-height, so the sides differ.");

        if (dissolve < 0f)
            throw new CliException("--dissolve must be >= 0 seconds (0 = off).");
        FrameMix[] plan = Dissolves.Plan(path.Frames.Count, path.Loop, Array.Empty<int>(), 0);
        if (dissolve > 0f)
        {
            var dsw = Stopwatch.StartNew();
            int candidates;
            List<Dissolves.Jump> jumps = orbits
                ? Dissolves.DetectOrbits(path, os!, out candidates)
                : Dissolves.Detect(path, s.MaxIterations, out candidates);
            int half = Math.Max(1, (int)Math.Round(dissolve * path.Fps / 2));
            plan = Dissolves.Plan(path.Frames.Count, path.Loop, jumps.Select(j => j.Frame), half);
            Console.WriteLine(jumps.Count == 0
                ? $"no flashes found ({candidates} large steps checked, {dsw.Elapsed.TotalSeconds:F1}s)"
                : $"{jumps.Count} flash(es) -> {2 * half}-frame dissolves at frames " +
                  string.Join(", ", jumps.Select(j => $"{j.Frame} ({j.Step / Math.Max(j.Baseline, 1e-6f):F0}x)")) +
                  $" ({candidates - jumps.Count} fast but continuous steps left alone, {dsw.Elapsed.TotalSeconds:F1}s)");
        }

        int frameBytes = w * h * 4;
        using FrameRenderer? renderer = orbits ? null : new FrameRenderer(w, h);
        renderer?.Configure(s, ss);
        using OrbitDensityRenderer? orbit = orbits ? new OrbitDensityRenderer(w, h) : null;
        OrbitSampling? sampling = orbits ? os!.Sampling(w, h, seeds) : null;
        var pool = new BufferPool(frameBytes, max: writers * 2 + 4);
        using PngSequenceSink? png = outDir is null ? null : new PngSequenceSink(outDir, w, h, pool, writers);
        using FfmpegSink? mp4 = video is null ? null : new FfmpegSink(video, w, h, fps / every, job.Codec, job.Crf, job.Ffmpeg, pool);

        bool cancel = false;
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true; // finish cleanly: flush queued frames and finalise the video
            cancel = true;
            Console.WriteLine("\nstopping after the current frame...");
        };

        int total = (end - start + every - 1) / every, done = 0, skipped = 0;
        var sw = Stopwatch.StartNew();
        double lastReport = 0;
        string what = orbits
            ? $"orbits, {sampling!.Seeds} seeds x {sampling.Plotted} = {sampling.PlottedTotal / 1e6:F0}M points, colormap {Palettes.NameOf(s.ColorMap)}"
            : $"ss {ss}, maxiter {s.MaxIterations}";
        Console.WriteLine($"rendering frames {start}..{end - 1} (every {every}) at {w}x{h}, {what}" +
                          (png != null ? $" -> {outDir}" : "") + (mp4 != null ? $" -> {video}" : ""));
        for (int f = start; f < end && !cancel; f += every)
        {
            bool needPng = png != null && (overwrite || !File.Exists(png.PathFor(f)));
            if (!needPng && mp4 is null)
            {
                skipped++;
                continue;
            }

            FrameMix mix = plan[f];
            FrameLook? look = job.Look?.Invoke(f);
            byte[] buf = pool.Rent();
            RenderState(path.Frames[mix.A], buf, look);
            if (mix.W > 0f)
            {
                byte[] other = pool.Rent();
                RenderState(path.Frames[mix.B], other, look);
                Dissolves.Blend(buf, other, frameBytes, mix.W);
                pool.Return(other);
            }
            if (look is { Fade: < 1f } fl)
                Fade(buf, frameBytes, fl.Fade);
            if (needPng && mp4 != null)
            {
                byte[] copy = pool.Rent();
                Buffer.BlockCopy(buf, 0, copy, 0, frameBytes);
                png!.Write(f, buf);
                mp4.Write(f, copy);
            }
            else if (needPng)
                png!.Write(f, buf);
            else
                mp4!.Write(f, buf);
            done++;

            Exception? err = png?.Error ?? mp4?.Error;
            if (err != null)
                throw err as CliException ?? new CliException($"writing frames failed: {err.Message}");

            double t = sw.Elapsed.TotalSeconds;
            if (t - lastReport >= 1.0)
            {
                lastReport = t;
                double rate = done / t;
                int remaining = total - done - skipped;
                Console.Write($"\rframe {f} | {done + skipped}/{total} | {rate:F1} fps | ETA {TimeSpan.FromSeconds(remaining / Math.Max(rate, 1e-6)):hh\\:mm\\:ss}   ");
            }
        }

        png?.Complete();
        mp4?.Complete();

        // A path state, plus the state it cross-dissolves towards if it has one (orbit tours).
        void RenderState(PathFrame fr, byte[] target, FrameLook? look)
        {
            RenderPlain(fr.Coeffs, fr.View, fr.Exposure, target, look);
            if (fr.Mix is { W: > 0f } m)
            {
                byte[] other = pool.Rent();
                RenderPlain(m.Coeffs, m.View, m.Exposure, other, look);
                Dissolves.Blend(target, other, frameBytes, m.W);
                pool.Return(other);
            }
        }

        // One state with the frame's look; during a palette cross-fade the second map is blended in
        // (orbits: a second tone-map pass over the same density; escape: a second render).
        void RenderPlain(float[] coeffs, float[] view, float? exposure, byte[] target, FrameLook? look)
        {
            if (look is not { } l)
            {
                if (orbit != null)
                    orbit.Render(QuadraticMap.FromArray(coeffs), OrbitOutput.View(view), sampling!,
                                 (exposure ?? double.NaN) * exposureScale, s.ColorMap, os!.Gamma, os.Knee, target);
                else
                    renderer!.Render(QuadraticMap.FromArray(coeffs), new Vector2(view[0], view[1]), view[2], target);
                return;
            }
            if (orbit != null)
            {
                double used = orbit.Render(QuadraticMap.FromArray(coeffs), OrbitOutput.View(view), sampling!,
                                           (exposure ?? double.NaN) * l.ExposureScale, l.ColorMap, l.Gamma, l.Knee, target);
                if (l.Mix > 0f)
                {
                    byte[] other = pool.Rent();
                    orbit.Resolve(used, l.ColorMap2, l.Gamma, l.Knee, other);
                    Dissolves.Blend(target, other, frameBytes, l.Mix);
                    pool.Return(other);
                }
                return;
            }
            renderer!.SetLook(l.MaxIter, l.ColorMap, l.ColorScale);
            renderer.Render(QuadraticMap.FromArray(coeffs), new Vector2(view[0], view[1]), view[2], target);
            if (l.Mix > 0f)
            {
                byte[] other = pool.Rent();
                renderer.SetLook(l.MaxIter, l.ColorMap2, l.ColorScale);
                renderer.Render(QuadraticMap.FromArray(coeffs), new Vector2(view[0], view[1]), view[2], other);
                Dissolves.Blend(target, other, frameBytes, l.Mix);
                pool.Return(other);
            }
        }
        Exception? final = png?.Error ?? mp4?.Error;
        if (final != null)
            throw final as CliException ?? new CliException($"writing frames failed: {final.Message}");

        Console.WriteLine($"\n{(cancel ? "stopped" : "done")}: {done} rendered, {skipped} already present, {sw.Elapsed.TotalSeconds:F1}s " +
                          $"({(done > 0 ? sw.Elapsed.TotalMilliseconds / done : 0):F0} ms/frame)");
        return cancel ? 130 : 0;
    }

    /// <summary>Scale the colour channels towards black (BGRA; alpha kept).</summary>
    private static void Fade(byte[] bgra, int bytes, float k)
    {
        int m = (int)Math.Round(Math.Clamp(k, 0f, 1f) * 256);
        for (int i = 0; i < bytes; i += 4)
        {
            bgra[i] = (byte)(bgra[i] * m >> 8);
            bgra[i + 1] = (byte)(bgra[i + 1] * m >> 8);
            bgra[i + 2] = (byte)(bgra[i + 2] * m >> 8);
        }
    }
}

/// <summary>
/// The look of one frame: colour map (and the map it cross-fades to, with weight Mix), escape colour
/// scale and iteration limit, orbit tone map and exposure scale, and the fade factor (1 = full picture).
/// </summary>
public readonly record struct FrameLook(int ColorMap, int ColorMap2, float Mix, float ColorScale, int MaxIter,
                                        float Gamma, float Knee, float ExposureScale, float Fade);

/// <summary>How to render a path: size, quality, outputs and range (the 'frames' options, or a take's profile).</summary>
public sealed class FrameJob
{
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    public int Ss { get; set; } = 2;

    /// <summary>Orbit sampling and tone map (null = the path file's).</summary>
    public OrbitSettings? Orbits { get; set; }
    public int? Seeds { get; set; }
    public float ExposureScale { get; set; } = 1f;
    public string? OutDir { get; set; }
    public string? Video { get; set; }
    public string Codec { get; set; } = "libx264";
    public int Crf { get; set; } = 18;
    public string Ffmpeg { get; set; } = "ffmpeg";

    /// <summary>Video frame rate (0 = the path's).</summary>
    public double Fps { get; set; }
    public int Start { get; set; }
    public int? End { get; set; }
    public int Every { get; set; } = 1;
    public bool Overwrite { get; set; }
    public int Writers { get; set; } = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
    public float Dissolve { get; set; } = 0.5f;

    /// <summary>Per-frame look (animated look, palette cross-fades, fades); null = the path's settings throughout.</summary>
    public Func<int, FrameLook>? Look { get; set; }
}
