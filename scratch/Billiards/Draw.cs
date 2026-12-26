using TotalFractal.Cli.Billiards;
using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using static System.Math;

internal sealed record Spec(string name, string table, string mode, double a = 0, double b = 1,
 double yaw = -42, double turn = 160, double pitch = 19, double zoom = .8, double gain = 1,
 int boundary = 0, string palette = "moon", int frames = 360, int points = 4200000, int steps = 16,
 double center = .25, double cy = 0, double span = 1, double height = 2, int ss = 1, bool loop = false);
internal class Drawing
{
    readonly Spec spec;
    readonly BilliardRecipe recipe;
    readonly ParallelOptions parallel = new();
    readonly int[] palette;
    readonly BilliardDensity density;
    readonly int W, H;
    public Drawing(Spec s, int w, int h)
    {
        W = w; H = h; spec = s; palette = BilliardPalette.Create(s.palette);
        recipe = new BilliardRecipe
        {
            Width = W,
            Height = H,
            Plot = new PlotSpec { Study = s.mode, Blur = .19 },
            Camera = new CameraKey(Yaw: s.yaw, Pitch: s.pitch, Zoom: s.zoom),
            To = new BilliardTarget { Camera = new CameraKey(Yaw: s.yaw + s.turn) }
        };
        density = new BilliardDensity(recipe, parallel, palette);
    }
    static double Noise(uint r)
    {
        r ^= r >> 17; r *= 0xed5ad4bb; r ^= r >> 11; r *= 0xac4c1b51; r ^= r >> 15;
        return (r + .5) / 4294967296.0 - .5;
    }
    public double Fraction(double t)
    {
        double u = spec.loop ? .5 - .5 * Cos(Tau * t) : t - .74 * Sin(Tau * t) / Tau;
        return spec.a + (spec.b - spec.a) * u;
    }
    public void Draw(double t, byte[] buf)
    {
        var s = spec;
        var g = Lab.Table(s.table, Fraction(t));
        if (s.mode is "angle" or "echo" or "mandala") { Map(g, buf); return; }
        var cam = new BilliardCamera(recipe, t);
        double width = g.OuterWall.HalfWidth;
        int n = s.points;
        double jitter = .96 / Ceiling(Sqrt(n));
        // The original Citadel uses a single exposure in proof mode, five in video.
        if (s.mode == "citadel")
        {
            density.Accumulate((lane, stride, layer) =>
            {
                int orbits = s.steps, nc = n / orbits;
                for (int i = lane; i < orbits; i += stride)
                {
                    double x = (.17 + .7548776662466927 * i) % 1;
                    double u = (.34 + .5698402909980532 * i) % 1;
                    Ray q = new Ray(x * width, 0, u, Sqrt(1 - u * u));
                    double rate = Growth(g, q, 52) / 52;
                    double intensity = .125 + .86 * Exp(-10 * rate);
                    for (int j = 0; j < nc; j++)
                    {
                        var old = q; g.Hit(ref q);
                        if ((old.y < 0) != (q.y < 0))
                        {
                            double pos = (old.x - old.y * old.u / old.v) / width * .485 * W;
                            double v = old.u * .485 * H;
                            density.Deposit(layer, pos, v, intensity); density.Deposit(layer, -pos, v, intensity);
                            density.Deposit(layer, pos, -v, intensity); density.Deposit(layer, -pos, -v, intensity);
                        }
                    }
                }
            });
        }
        else density.Accumulate((lane, stride, layer) =>
        {
            for (int i = lane; i < n; i += stride)
            {
                double launch = i * .7548776662466927 + Noise((uint)(2 * i)) * jitter;
                double v = i * .5698402909980532 + Noise((uint)(2 * i + 1)) * jitter;
                Ray a = g.Sample(launch, 2 * (v - Floor(v)) - 1, s.boundary);
                Ray b = a; g.Hit(ref b); Ray c = b; g.Hit(ref c);
                (double x, double y, double z) = s.mode switch
                {
                    "orchid" => ((a.x + b.x + c.x) / (3 * width), (a.y + b.y + c.y) / 3, (a.p + b.p + c.p) / 3),
                    "nautilus" => ((b.x - a.x) / (2 * width), (b.y - a.y) / 2, c.p),
                    "lantern" => ((a.x + c.x) / (2 * width), (a.y + c.y) / 2, b.p),
                    "stair" => (2 * g.OuterWall.Position(a) - 1, 2 * g.OuterWall.Position(b) - 1, 2 * g.OuterWall.Position(c) - 1),
                    "heart" => ((a.x - c.x) / (2 * width), (a.y - c.y) / 2, b.p),
                    _ => throw new Exception(s.mode)
                };
                cam.Deposit(density, layer, x, y, z);
            }
        });
        density.Finish(buf, s.gain * W * H / n);
    }
    void Map(Arena g, byte[] buf)
    {
        var s = spec; int m = s.ss;
        // The supplied echo and growth maps are symmetric about s=1/4 and p=0.
        bool mirror = (s.mode is "mandala" or "echo") && s.table != "tilt" && s.center == .25 && s.cy == 0;
        Parallel.For(0, mirror ? H / 2 : H, j =>
        {
            for (int i = 0; i < (mirror ? W / 2 : W); i++)
            {
                int red = 0, green = 0, blue = 0;
                for (int a = 0; a < m; a++) for (int b = 0; b < m; b++)
                {
                    double x = s.center + s.span * ((i + (a + .5) / m) / W - .5);
                    double p = s.cy + s.height * ((j + (b + .5) / m) / H - .5);
                    var q = g.Sample(x, p, s.boundary);
                    double z;
                    if (s.mode == "mandala")
                    {
                        var bq = g.Sample(x, -p, s.boundary);
                        double lw = Growth(g, q, s.steps), rw = Growth(g, bq, s.steps);
                        z = Exp(-.093 * (lw + rw));
                    }
                    else if (s.mode == "echo")
                    {
                        // Count flat hits before the first curved reflection, in each direction.
                        var q2 = g.Sample(x, -p, s.boundary);
                        int time = Delay(g, q, s.steps), back = Delay(g, q2, s.steps);
                        z = .55 * Min(back, time) + .225 * (time + back);
                        z = Log(1 + z * .27) / Log(1 + .27 * s.steps);
                    }
                    else
                    {
                        for (int k = 0; k < s.steps; k++) g.Hit(ref q);
                        z = .5 + .5 * q.p;
                    }
                    int rgb = palette[(int)Clamp(8191 * s.gain * z, 0, 8191)];
                    red += rgb >> 16; green += (rgb >> 8) & 255; blue += rgb & 255;
                }
                Set(buf, j * W + i, red, green, blue, m);
                if (mirror)
                {
                    Set(buf, j * W + W - 1 - i, red, green, blue, m);
                    Set(buf, (H - 1 - j) * W + i, red, green, blue, m);
                    Set(buf, (H - 1 - j) * W + W - 1 - i, red, green, blue, m);
                }
            }
        });
    }
    static void Set(byte[] pixels, int offset, int red, int green, int blue, int m)
    {
        int k0 = 4 * offset;
        pixels[k0] = (byte)(blue / (m * m)); pixels[k0 + 1] = (byte)(green / (m * m)); pixels[k0 + 2] = (byte)(red / (m * m)); pixels[k0 + 3] = 255;
    }
    static double Growth(Arena g, Ray q, int count)
    {
        double w = 0, u = 1;
        for (int j = 0; j < count; j++)
        {
            g.Hit(ref q);
            w += q.L * u; u -= 2 * q.k * w / q.speedIn;
        }
        return Log(1 + Sqrt(w * w + u * u));
    }
    static int Delay(Arena g, Ray q, int count)
    {
        for (int i = 0; i < count; i++) { g.Hit(ref q); if (q.k != 0) return i; }
        return count;
    }
    public void Video(string dir)
    {
        string path = Path.Combine(dir, spec.name);
        var job = new FrameJob { Width = W, Height = H, Fps = 30, Video = path + ".mp4", Crf = 15 };
        var ring = new byte[5][];
        int newest = -1;
        int result = FrameOutput.Write(job, spec.frames, 30, spec.name, (i, buf, _) =>
        {
            if (spec.mode != "citadel") { Draw(i / (double)(spec.loop ? spec.frames : spec.frames - 1), buf); return; }
            // Symmetric five-frame shutter to keep individual chaotic samples from flickering.
            byte[] At(int j) => ring[Clamp(j, 0, spec.frames - 1) % 5];
            while (newest < Min(i + 2, spec.frames - 1))
            {
                newest++;
                ring[newest % 5] ??= new byte[W * H * 4];
                Draw(newest / (double)(spec.frames - 1), At(newest));
            }
            byte[] a = At(i - 2), b = At(i - 1), c = At(i), d = At(i + 1), e = At(i + 2);
            Parallel.For(0, H, y =>
            {
                for (int l = y * W * 4; l < (y + 1) * W * 4; l++) buf[l] = (byte)((a[l] + 3 * b[l] + 6 * c[l] + 3 * d[l] + e[l] + 7) / 14);
            });
        });
        if (result != 0) throw new Exception("incomplete");
    }
}
