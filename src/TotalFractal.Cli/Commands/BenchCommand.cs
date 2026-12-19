using System.Diagnostics;
using OpenTK.Mathematics;
using TotalFractal.Cli.Output;
using TotalFractal.Infrastructure;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

/// <summary>tfractal bench: GPU render, readback and PNG-encode timings at 1080p and 4K (escape and orbit views).</summary>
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

        // Orbit view: a robust strange attractor at the default point budget (64 points per pixel).
        var att = QuadraticMap.FromArray(new[] { -0.8325506f, 0.9357943f, 0.3404658f, 0.8989177f, 0.9666604f, 0.7043107f,
                                                 -0.7915245f, 0.4099629f, 0.1812078f, -0.7078608f, 0.5470865f, 1.009005f });
        var view = new OrbitView(-0.0287, -0.505, 0.813);
        foreach (var (w, h) in new[] { (1280, 720), (1920, 1080), (3840, 2160) })
        {
            using var r = new TotalFractal.Rendering.OrbitDensityRenderer(w, h);
            var s = new Paths.OrbitSettings().Sampling(w, h);
            var buf = new byte[r.FrameBytes];
            r.Render(att, view, s, 20, 6, 1f, 0.6f, buf); // warm-up
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < frames; i++)
                r.Render(att, view, s, 20, 6, 1f, 0.6f, buf);
            double render = sw.Elapsed.TotalMilliseconds / frames;
            Console.WriteLine($"{w}x{h} orbits: {s.PlottedTotal / 1e6,4:F0}M points, accumulate+tone map+readback {render,6:F1} ms/frame");
            if (w != 1920)
                continue;
            // Colouring by an attribute: one or two more atomic adds per splat, plus the tangent for stretch.
            foreach (var by in new[] { OrbitColorBy.Speed, OrbitColorBy.Direction, OrbitColorBy.Stretch })
            {
                r.Coloring = OrbitColoring.Calibrate(by, new[] { (att, view) }, (double)w / h, s);
                r.Render(att, view, s, 20, 10, 1f, 0.6f, buf);
                sw.Restart();
                for (int i = 0; i < frames; i++)
                    r.Render(att, view, s, 20, 10, 1f, 0.6f, buf);
                Console.WriteLine($"{w}x{h} orbits coloured by {by.ToString().ToLowerInvariant(),-9}: {sw.Elapsed.TotalMilliseconds / frames,6:F1} ms/frame");
            }
            r.Coloring = null;
        }
        return 0;
    }
}
