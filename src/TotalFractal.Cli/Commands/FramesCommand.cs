using System.Diagnostics;
using OpenTK.Mathematics;
using TotalFractal.Cli.Modes;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;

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
        var job = new FrameJob
        {
            Width = a.Int("width", 1920),
            Height = a.Int("height", 1080),
        };
        string? note = path.Mode.ReadFrameOptions(a, path, job);
        job.Ss = a.Int("ss", 2);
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
        if (note != null)
            Console.WriteLine(note);
        return Render(path, job);
    }

    /// <summary>Render <paramref name="path"/> (with its mode's settings as given) as described by <paramref name="job"/>.</summary>
    public static int Render(PathFile path, FrameJob job)
    {
        ViewMode mode = path.Mode;
        int w = job.Width, h = job.Height, ss = job.Ss;
        float exposureScale = job.ExposureScale, dissolve = job.Dissolve;
        string? outDir = job.OutDir, video = job.Video;
        double fps = job.Fps > 0 ? job.Fps : path.Fps;

        if (outDir is null && video is null)
            throw new CliException("Give --out DIR (PNG frames) and/or --video FILE.mp4.");
        if (ss < 1 || ss > 8)
            throw new CliException("--ss must be 1..8.");
        if (job.Every < 1)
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
            List<Dissolves.Jump> jumps = mode.DetectFlashes(path, job, out candidates);
            int half = Math.Max(1, (int)Math.Round(dissolve * path.Fps / 2));
            plan = Dissolves.Plan(path.Frames.Count, path.Loop, jumps.Select(j => j.Frame), half);
            Console.WriteLine(jumps.Count == 0
                ? $"no flashes found ({candidates} large steps checked, {dsw.Elapsed.TotalSeconds:F1}s)"
                : $"{jumps.Count} flash(es) -> {2 * half}-frame dissolves at frames " +
                  string.Join(", ", jumps.Select(j => $"{j.Frame} ({j.Step / Math.Max(j.Baseline, 1e-6f):F0}x)")) +
                  $" ({candidates - jumps.Count} fast but continuous steps left alone, {dsw.Elapsed.TotalSeconds:F1}s)");
        }

        int frameBytes = w * h * 4;
        if (w < 16 || h < 16 || w > 16384 || h > 16384)
            throw new CliException($"Unsupported frame size {w}x{h}.");
        using IModeRenderer renderer = mode.CreateRenderer(path, job);
        return FrameOutput.Write(job, path.Frames.Count, fps, renderer.Describe(), (f, buf, pool) =>
        {
            FrameMix mix = plan[f];
            FrameLook? look = job.Look?.Invoke(f);
            RenderState(path.Frames[mix.A], buf, look, pool);
            if (mix.W > 0f)
            {
                byte[] other = pool.Rent();
                RenderState(path.Frames[mix.B], other, look, pool);
                Dissolves.Blend(buf, other, frameBytes, mix.W);
                pool.Return(other);
            }
            if (look is { Fade: < 1f } fl)
                Fade(buf, frameBytes, fl.Fade);
        });

        // A path state, plus the state it cross-dissolves towards if it has one (orbit tours).
        void RenderState(PathFrame fr, byte[] target, FrameLook? look, BufferPool pool)
        {
            renderer.Render(FrameState.Of(fr), look, target);
            if (fr.Mix is { W: > 0f } m)
            {
                byte[] other = pool.Rent();
                renderer.Render(FrameState.MixOf(fr), look, other);
                Dissolves.Blend(target, other, frameBytes, m.W);
                pool.Return(other);
            }
        }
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
