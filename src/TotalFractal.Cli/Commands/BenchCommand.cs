using System.Diagnostics;
using OpenTK.Mathematics;
using TotalFractal.Cli.Output;
using TotalFractal.Infrastructure;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

/// <summary>tfractal bench: GPU render, readback and PNG-encode timings at 1080p and 4K (escape, orbit, ghost, plane and basins views).</summary>
public static class BenchCommand
{
    public static int Run(CliArgs a)
    {
        int maxIter = a.Int("maxiter", 500);
        int frames = a.Int("frames", 10);
        a.EnsureAllUsed();

        // A connected Julia-like set with plenty of interior (worst case: interior pixels run maxIter).
        var map = PolyMap.FromArray(new[] { -0.12f, 0, 0, 1, 0, -1, 0.75f, 0, 0, 0, 2, 0 });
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
        var att = PolyMap.FromArray(new[] { -0.8325506f, 0.9357943f, 0.3404658f, 0.8989177f, 0.9666604f, 0.7043107f,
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

        // Ghost view: the same attractor pushed to its nearest crisis (median escape 300), at the default
        // budget (64 points per pixel of seeds, orbits up to 3000 steps).
        double[] ac = att.ToArray().Select(x => (double)x).ToArray();
        float[] seedView = { (float)view.Cx, (float)view.Cy, (float)view.HalfHeight };
        using (var gp = new Paths.GhostPush(300))
        {
            var sw = Stopwatch.StartNew();
            var best = gp.BestAxis(ac, view, 16.0 / 9);
            double search = sw.Elapsed.TotalMilliseconds;
            if (best is { } bx)
            {
                double[] dir = Paths.GhostPush.Axis(ac.Length, bx.Index, bx.Sign);
                float[] gc = ac.Select((x, i) => (float)(x + bx.Fit.Push * dir[i])).ToArray();
                var ghost = PolyMap.FromArray(gc);
                Console.WriteLine($"ghost: nearest crisis {Paths.GhostPush.AxisName(bx.Index, bx.Sign)} by {bx.Fit.Push:G3}, push search {search:F0} ms (4 directions)");
                OrbitView gv;
                using (var mr = new TotalFractal.Rendering.OrbitDensityRenderer(320, 180))
                {
                    sw.Restart();
                    gv = Modes.GhostBake.Frame(mr, gc, seedView, new Paths.GhostSettings().Sampling(320, 180)) ?? view;
                    Console.WriteLine($"ghost: framing {sw.Elapsed.TotalMilliseconds:F0} ms (a bake does this once per frame)");
                }
                foreach (var (w, h) in new[] { (1280, 720), (1920, 1080), (3840, 2160) })
                {
                    using var r = new TotalFractal.Rendering.OrbitDensityRenderer(w, h);
                    var s = new Paths.GhostSettings().Sampling(w, h);
                    var box = Paths.GhostSettings.SeedBox(seedView, r.Aspect);
                    var buf = new byte[r.FrameBytes];
                    foreach (var by in new[] { GhostColorBy.Density, GhostColorBy.Direction })
                    {
                        if (by == GhostColorBy.Direction && w != 1920)
                            continue;
                        r.AccumulateGhost(ghost, gv, box, s, by); // warm-up
                        double e = r.MeasureExposure();
                        r.Resolve(e, 6, 1f, 0.6f, buf);
                        sw.Restart();
                        for (int i = 0; i < frames; i++)
                        {
                            r.AccumulateGhost(ghost, gv, box, s, by);
                            r.Resolve(e, 6, 1f, 0.6f, buf);
                        }
                        var (_, pts) = r.GhostCounts();
                        Console.WriteLine($"{w}x{h} ghost{(by == GhostColorBy.Direction ? " by direction" : "")}: {s.Seeds / 1e6:F1}M seeds, {pts / 1e6,4:F0}M points, accumulate+tone map+readback {sw.Elapsed.TotalMilliseconds / frames,6:F1} ms/frame");
                    }
                }
            }
            else
                Console.WriteLine("ghost: the bench attractor has no crisis within reach (skipped)");
        }

        // Parameter planes: the a4/a10 plane through the same attractor (about a third chaotic, the
        // worst case: chaotic maps run every iteration), at the modes' default iterations.
        double[] c = att.ToArray().Select(v => (double)v).ToArray();
        var (e1, e2) = CoefficientPlane.Axes(c.Length, 3, 9).Basis(0);
        double[] b = CoefficientPlane.Base(c, e1, e2);
        var (u, v) = CoefficientPlane.Project(c, e1, e2);
        foreach (var (kind, iters) in new[] { (PlaneKind.Slice, Modes.ViewModes.Slice.DefaultMaxIter), (PlaneKind.Lyapunov, Modes.ViewModes.Lyapunov.DefaultMaxIter) })
            foreach (var (w, h, ss) in new[] { (1920, 1080, 1), (1920, 1080, 3), (3840, 2160, 3) })
            {
                using var pr = new PlaneRenderer(w, h) { Kind = kind, MaxIterations = iters, Supersample = ss, ColorMap = 6, InsideMap = 5 };
                var buf = new byte[pr.FrameBytes];
                double hh = 0.6, hw = hh * w / h;
                pr.Render(b, e1, e2, u - hw, v - hh, u + hw, v + hh, null, buf); // warm-up
                int n = Math.Max(1, frames / (ss * ss * (w / 1920) * (w / 1920)));
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < n; i++)
                    pr.Render(b, e1, e2, u - hw, v - hh + 0.001 * i, u + hw, v + hh + 0.001 * i, null, buf);
                Console.WriteLine($"{w}x{h} ss {ss} {kind.ToString().ToLowerInvariant(),-8} maxiter {iters}: {sw.Elapsed.TotalMilliseconds / n,7:F1} ms/frame");
            }

        // Basins: a map with a fixed point, a 2-cycle and a strange attractor side by side, at the mode's
        // defaults (maxiter 1000, settling on the set ends an orbit after 128 steps).
        double[] mb = { -0.5206676800365874, 0.5097819190983575, -1.0101584906737127, -0.04728948457505999, -1.0637906871101774, 0.7184154005341303,
                        -0.911375259473629, 0.2287662725098274, 0.03432504070658462, 0.9276607419027298, 0.10613599703932923, 0.9358314758799184 };
        {
            var sw = Stopwatch.StartNew();
            OrbitView bv = Basins.BoundedFrame(mb, new OrbitView(0, 0, 2), 16.0 / 9) ?? new OrbitView(0, 0, 2);
            double frame = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            BasinCensus census = Basins.Census(mb, bv.Rect(16.0 / 9));
            double took = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            Basins.SetMask(mb, census.Set!.X, census.Set.Y);
            Console.WriteLine($"basins: {census.Describe()}; bounded-region framing {frame:F0} ms, census {took:F0} ms, set mask {sw.Elapsed.TotalMilliseconds:F0} ms (a bake does each once per frame)");
            foreach (var (w, h, ss, settle) in new[] { (1920, 1080, 1, 128), (1920, 1080, 1, 0), (1920, 1080, 3, 128), (3840, 2160, 3, 128) })
            {
                using var br = new BasinsRenderer(w, h) { Supersample = ss, Settle = settle };
                var buf = new byte[br.FrameBytes];
                br.Render(mb, census, bv, buf); // warm-up (and the set mask, kept while the census is the same)
                int n = Math.Max(1, frames / (ss * ss * (w / 1920) * (w / 1920)));
                sw.Restart();
                for (int i = 0; i < n; i++)
                    br.Render(mb, census, bv with { Cy = bv.Cy + 1e-4 * i }, buf);
                Console.WriteLine($"{w}x{h} ss {ss} basins maxiter {br.MaxIterations}{(settle == 0 ? ", no early exit" : "")}: {sw.Elapsed.TotalMilliseconds / n,7:F1} ms/frame");
            }
        }
        return 0;
    }
}
