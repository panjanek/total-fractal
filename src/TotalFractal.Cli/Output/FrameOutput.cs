using System.Diagnostics;
using TotalFractal.Cli.Commands;

namespace TotalFractal.Cli.Output;

/// <summary>Shared resumable PNG sequence and streaming video output. Render receives the absolute frame index.</summary>
internal static class FrameOutput
{
    public static int Write(FrameJob job, int frameCount, double fps, string description, Action<int, byte[], BufferPool> render)
    {
        int w = job.Width, h = job.Height, every = job.Every, writers = job.Writers;
        string? outDir = job.OutDir, video = job.Video;
        int start = Math.Clamp(job.Start, 0, frameCount);
        int end = Math.Clamp(job.End ?? frameCount, start, frameCount);
        bool overwrite = job.Overwrite;
        int frameBytes = w * h * 4;
        var pool = new BufferPool(frameBytes, max: writers * 2 + 4);
        using PngSequenceSink? png = outDir is null ? null : new PngSequenceSink(outDir, w, h, pool, writers);
        using FfmpegSink? mp4 = video is null ? null : new FfmpegSink(video, w, h, fps / every, job.Codec, job.Crf, job.Ffmpeg, pool);

        bool cancel = false;
        void OnCancel(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true; // finish cleanly: flush queued frames and finalise the video
            cancel = true;
            Console.WriteLine("\nstopping after the current frame...");
        }

        Console.CancelKeyPress += OnCancel;
        try
        {
            int total = (int)((end - start + (long)every - 1) / every), done = 0, skipped = 0;
            var sw = Stopwatch.StartNew();
            double lastReport = 0;
            Console.WriteLine($"rendering frames {start}..{end - 1} (every {every}) at {w}x{h}, {description}" +
                              (png != null ? $" -> {outDir}" : "") + (mp4 != null ? $" -> {video}" : ""));
            for (long index = start; index < end && !cancel; index += every)
            {
                int f = (int)index;
                bool needPng = png != null && (overwrite || !File.Exists(png.PathFor(f)));
                if (!needPng && mp4 is null)
                {
                    skipped++;
                    continue;
                }

                byte[] buf = pool.Rent();
                render(f, buf, pool);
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
            Exception? final = png?.Error ?? mp4?.Error;
            if (final != null)
                throw final as CliException ?? new CliException($"writing frames failed: {final.Message}");

            Console.WriteLine($"\n{(cancel ? "stopped" : "done")}: {done} rendered, {skipped} already present, {sw.Elapsed.TotalSeconds:F1}s " +
                              $"({(done > 0 ? sw.Elapsed.TotalMilliseconds / done : 0):F0} ms/frame)");
            return cancel ? 130 : 0;
        }
        finally
        {
            Console.CancelKeyPress -= OnCancel;
        }
    }
}
