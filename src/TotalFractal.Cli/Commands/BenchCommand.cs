using System.Diagnostics;
using OpenTK.Mathematics;
using TotalFractal.Cli.Output;
using TotalFractal.Infrastructure;
using TotalFractal.Model;

namespace TotalFractal.Cli.Commands;

/// <summary>tfractal bench: GPU render, readback and PNG-encode timings at 1080p and 4K.</summary>
public static class BenchCommand
{
    public static int Run(CliArgs a)
    {
        int maxIter = a.Int("maxiter", 500);
        int frames = a.Int("frames", 10);
        a.EnsureAllUsed();

        // A connected Julia-like set with plenty of interior (worst case: interior pixels run maxIter).
        var map = new QuadraticMap { A1 = -0.12f, A4 = 1, A6 = -1, A7 = 0.75f, A11 = 2 };
        string tmp = Path.Combine(Path.GetTempPath(), "tfractal_bench.png");
        foreach (var (w, h) in new[] { (1920, 1080), (3840, 2160) })
            foreach (int ss in new[] { 1, 2, 3 })
            {
                using var fr = new FrameRenderer(w, h);
                fr.Configure(new RenderSettings { MaxIterations = maxIter }, ss);
                var buf = new byte[fr.FrameBytes];
                fr.Render(map, Vector2.Zero, 1.3f, buf); // warm-up
                FrameRenderer.Finish();
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < frames; i++)
                    fr.Render(map, Vector2.Zero, 1.3f + 0.001f * i, buf);
                double render = sw.Elapsed.TotalMilliseconds / frames;
                sw.Restart();
                ScreenshotWriter.Save(buf, w, h, tmp);
                double png = sw.Elapsed.TotalMilliseconds;
                Console.WriteLine($"{w}x{h} ss {ss}: render+readback {render,6:F1} ms/frame, PNG encode {png,5:F0} ms (single thread)");
            }
        File.Delete(tmp);
        return 0;
    }
}
