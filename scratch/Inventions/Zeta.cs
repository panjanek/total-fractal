using System.Numerics;
using System.Runtime.InteropServices;
namespace Inventions;

/// <summary>Riemann-Siegel Z(t) and its zeros. Good to about 1e-3 at these heights: enough for pictures of zeros, not for proofs.</summary>
public static class Zeta
{
    public static double Theta(double t) => t / 2 * Math.Log(t / Math.Tau) - t / 2 - Math.PI / 8 + 1 / (48 * t) + 7 / (5760 * t * t * t);
    private static double Rest(double t)
    {
        double a = Math.Sqrt(t / Math.Tau); int m = (int)a; double p = a - m; if (Math.Abs(Math.Cos(Math.Tau * p)) < 1e-5) p += 2e-5;
        return ((m & 1) == 1 ? 1 : -1) / Math.Sqrt(a) * Math.Cos(Math.Tau * (p * p - p - 1.0 / 16)) / Math.Cos(Math.Tau * p);
    }
    public static double Z(double t)
    {
        int m = (int)Math.Sqrt(t / Math.Tau); double s = 0, th = Theta(t); for (int n = 1; n <= m; n++) s += Math.Cos(th - t * Math.Log(n)) / Math.Sqrt(n); return 2 * s + Rest(t);
    }
    /// <summary>Z on t0 + k h, by turning one phasor per term instead of taking a cosine per term.</summary>
    public static void Row(double t0, double h, double[] z)
    {
        int m = (int)Math.Sqrt((t0 + h * z.Length) / Math.Tau) + 1, w = Vector<double>.Count, M = (m + w) / w * w; var c = new double[M]; var s = new double[M]; var dc = new double[M]; var ds = new double[M]; var am = new double[M];
        for (int n = 1; n <= M; n++) { double l = Math.Log(n), u = -t0 * l % Math.Tau; c[n - 1] = Math.Cos(u); s[n - 1] = Math.Sin(u); dc[n - 1] = Math.Cos(-h * l); ds[n - 1] = Math.Sin(-h * l); am[n - 1] = 1 / Math.Sqrt(n); }
        for (int k = 0; k < z.Length; k++)
        {
            double t = t0 + k * h; int N = (int)Math.Sqrt(t / Math.Tau); var X = Vector<double>.Zero; var Y = X; int i = 0; double x = 0, y = 0;
            for (; i + w <= N; i += w) { var a = new Vector<double>(am, i); X += a * new Vector<double>(c, i); Y += a * new Vector<double>(s, i); }
            for (int j = i; j < N; j++) { x += am[j] * c[j]; y += am[j] * s[j]; }
            for (int j = 0; j < M; j += w) { var a = new Vector<double>(c, j); var b = new Vector<double>(s, j); var e = new Vector<double>(dc, j); var f = new Vector<double>(ds, j); (a * e - b * f).CopyTo(c, j); (a * f + b * e).CopyTo(s, j); }
            x += Vector.Sum(X); y += Vector.Sum(Y); double th = Theta(t); z[k] = 2 * (Math.Cos(th) * x - Math.Sin(th) * y) + Rest(t);
        }
    }
    public static double[] Zeros(double from, double to)
    {
        const int B = 4096; double h = Math.Tau / Math.Log(to / Math.Tau) / 14; int blocks = (int)Math.Ceiling((to - from) / (h * B)); var found = new List<double>[blocks];
        Parallel.For(0, blocks, b =>
        {
            var z = new double[B + 4]; double t0 = from + b * h * B; Row(t0 - h, h, z); var l = found[b] = new List<double>();
            for (int i = 1; i <= B; i++) if (z[i] * z[i + 1] < 0)
                {   // cubic through four samples, bisected
                    double lo = 0, hi = 1, y0 = z[i - 1], y1 = z[i], y2 = z[i + 1], y3 = z[i + 2];
                    double P(double x) => y1 + x * ((-y0 / 3 - y1 / 2 + y2 - y3 / 6) + x * ((y0 / 2 - y1 + y2 / 2) + x * (-y0 / 6 + y1 / 2 - y2 / 2 + y3 / 6)));
                    for (int k = 0; k < 40; k++) { double mid = (lo + hi) / 2; if (P(mid) * y1 > 0) lo = mid; else hi = mid; }
                    l.Add(t0 + (i - 1 + lo) * h);
                }
        });
        return found.SelectMany(x => x).ToArray();
    }
    /// <summary>Gap scaled to mean 1.</summary>
    public static double Unfold(double t) => Theta(t) / Math.PI + 1;
    public static double[] Load(double top)
    {
        string f = $"D:/tmp/total-fractal-files/inventions/zeros-{top:0}.f64"; if (File.Exists(f)) return MemoryMarshal.Cast<byte, double>(File.ReadAllBytes(f)).ToArray();
        var z = Zeros(14, top); File.WriteAllBytes(f, MemoryMarshal.AsBytes<double>(z).ToArray()); Console.WriteLine($"{z.Length} zeros below {top}; counting formula says {Unfold(top):F1}; first {z[0]:F4} {z[1]:F4} {z[2]:F4}"); return z;
    }
}

public static partial class Lab
{
    /// <summary>Three gaps in a row as a point in space.</summary>
    public static void ZetaGaps(Args a)
    {
        var (w, h) = a.Size(); var z = Zeta.Load(a.D("top", 1e6)); var u = z.Select(Zeta.Unfold).ToArray(); int lag = a.I("lag", 1); double yaw = a.D("yaw", 45) * Math.PI / 180, pit = a.D("pitch", 35.26) * Math.PI / 180, sc = h * a.D("scale", .22);
        double cy = Math.Cos(yaw), sy = Math.Sin(yaw), cp = Math.Cos(pit), sp = Math.Sin(pit); double X0 = a.D("cx", 0), Y0 = a.D("cy", 0);
        var c = Canvas.Run(w, h, 64, (job, cv) =>
        {
            for (int i = job; i + 3 * lag + 1 < u.Length; i += 64)
            {
                double p = u[i + 1] - u[i] - 1, q = u[i + 1 + lag] - u[i + lag] - 1, r = u[i + 1 + 2 * lag] - u[i + 2 * lag] - 1;
                double x = cy * p - sy * q, d = sy * p + cy * q, y = cp * r - sp * d, dep = cp * d + sp * r; var (R, G, B) = Pal.At(Pal.Id(a.S("pal", "prism")), .5 + .22 * dep);
                cv.Dot(w * .5 + (x - X0) * sc, h * .5 + (y - Y0) * sc, 1, R * R, G * G, B * B);
            }
        });
        Img.Save(c.Tone(Pal.Id(a.S("pal", "prism")), 0, a.D("gamma", 1), a.D("knee", .1), a.I("colour", 1) == 1), w, h, a.S("out", "out.png"));
    }
    /// <summary>Z(t) read like a book: each line of the page is the next stretch of the critical line, of length P.</summary>
    public static void ZetaCarpet(Args a)
    {
        var (w, h) = a.Size(); double t0 = a.D("t", 1e6), P = a.D("period", Math.Tau / Math.Log(2)), dx = a.D("dx", .02), rows = a.D("rows", 1); int pal = Pal.Id(a.S("pal", "prism")); var o = new byte[w * h * 4]; double g = a.D("gain", .35);
        Parallel.For(0, h, y => { var z = new double[w]; Zeta.Row(t0 + (h - 1 - y) * P * rows, dx, z); for (int x = 0; x < w; x++) { double v = .5 + .5 * Math.Tanh(z[x] * g); var (r, gg, b) = Pal.At(pal, v); float k = a.I("lines", 1) == 1 ? (float)(1 - Math.Exp(-Math.Abs(z[x]) * 5)) : 1; Img.Set(o, y * w + x, r * k, gg * k, b * k); } });
        Img.Save(o, w, h, a.S("out", "out.png"));
    }
    /// <summary>Partial sums of n^-1/2-it, drawn as a walk, for every zero in a stretch, on top of each other.</summary>
    public static void ZetaWalk(Args a)
    {
        var (w, h) = a.Size(); var z = Zeta.Load(a.D("top", 1e6)); int from = a.I("from", 1000), count = a.I("count", 3000), md = a.I("mode", 0); double sc = h * a.D("scale", .12), cx = a.D("cx", 0), cyy = a.D("cy", 0); double len = a.D("len", 1.0); int pal = Pal.Id(a.S("pal", "prism"));
        var c = Canvas.Run(w, h, 128, (job, cv) =>
        {
            for (int i = job; i < count; i += 128)
            {
                double t = md == 1 ? .5 * (z[from + i] + z[from + i + 1]) : z[from + i], x = 0, y = 0, f = (double)i / count; if (md == 2) t = z[from] + i * a.D("dt", .001); int N = (int)(len * t / Math.PI); double th = a.I("turn", 1) == 1 ? Zeta.Theta(t) : 0;
                for (int n = 1; n <= N; n++)
                {
                    double u = th - t * Math.Log(n), am = 1 / Math.Sqrt(n), x1 = x + am * Math.Cos(u), y1 = y + am * Math.Sin(u); int k = Math.Max(1, (int)(am * sc / 1.5)); var (R, G, B) = Pal.At(pal, .15 + .8 * (a.I("by", 0) == 0 ? f : Math.Log(n) / Math.Log(N)));
                    for (int j = 0; j < k; j++) { double s = (j + .5) / k; cv.Dot(w * .5 + (x + s * (x1 - x) - cx) * sc, h * .5 + (y + s * (y1 - y) - cyy) * sc, 1, R * R, G * G, B * B); }
                    x = x1; y = y1;
                }
            }
        });
        Img.Save(c.Tone(pal, 0, a.D("gamma", 1), a.D("knee", .05), a.I("colour", 1) == 1), w, h, a.S("out", "out.png"));
    }
    /// <summary>Sum of e^(i gamma u) over a window of zeros: x is u, y the window. Bright columns stand at logs of primes and prime powers.</summary>
    public static void ZetaPrimes(Args a)
    {
        var (w, h) = a.Size(); var z = Zeta.Load(a.D("top", 1e6)); int from = a.I("from", 0), win0 = a.I("win", 120), step = a.I("step", 20); double u0 = a.D("u0", .4), u1 = a.D("u1", 3.6); int pal = Pal.Id(a.S("pal", "prism")); var o = new byte[w * h * 4]; double g = a.D("gain", 1);
        Parallel.For(0, h, y => { int s0 = from + y * step; int win = a.I("grow", 0) == 1 ? Math.Max(2, (int)(win0 * Math.Pow((y + 1.0) / h, 2))) : win0; if (a.I("grow", 0) == 1) s0 = from; for (int x = 0; x < w; x++) { double u = u0 + (u1 - u0) * (x + .5) / w, c = 0, s = 0; if (a.I("logx", 0) == 1) u = Math.Log(u); for (int i = 0; i < win; i++) { double f = z[s0 + i] * u, k = .5 - .5 * Math.Cos(Math.Tau * (i + .5) / win); c += k * Math.Cos(f); s += k * Math.Sin(f); } double r = 2 * Math.Sqrt(c * c + s * s) / Math.Sqrt(win); var (R, G, B) = Pal.At(pal, 1 - Math.Exp(-r * g)); Img.Set(o, y * w + x, R, G, B); } });
        Img.Save(o, w, h, a.S("out", "out.png"));
    }
}
public static partial class Lab
{
    /// <summary>Close pairs and wide gaps of zeros, placed by the phases gamma*log(2), log(3), log(5) at the middle of the gap.</summary>
    public static void ZetaPhases(Args a)
    {
        var (w, h) = a.Size(); var z = Zeta.Load(a.D("top", 1e6)); double lo = a.D("close", .35), hi = a.D("wide", 1.9); int kind = a.I("kind", 0); var L = a.V("primes", 2, 3, 5).Select(p => Math.Log(p) / Math.Tau).ToArray(); double yaw = a.D("yaw", 32) * Math.PI / 180, pit = a.D("pitch", 24) * Math.PI / 180, sc = h * a.D("scale", .56), cy = Math.Cos(yaw), sy = Math.Sin(yaw), cp = Math.Cos(pit), sp = Math.Sin(pit); long nc = 0, nw = 0;
        var c = Canvas.Run(w, h, 32, (job, cv) =>
        {
            for (int i = job + 32; i + 1 < z.Length; i += 32)
            {
                int gi = a.I("shuffle", 0) == 1 ? 1 + (int)((long)i * 7919 % (z.Length - 2)) : i; double g = Zeta.Unfold(z[gi + 1]) - Zeta.Unfold(z[gi]); bool cl = g < lo, wi = g > hi; if (!cl && !wi) continue; if (cl && kind == 2 || wi && kind == 1) continue; if (cl) Interlocked.Increment(ref nc); else Interlocked.Increment(ref nw);
                double t = .5 * (z[i] + z[i + 1]), sh = a.D("shift", 0); double F(int k) { double f = t * L[k] + sh; return f - Math.Floor(f) - .5; } double X = F(0), Y = F(1), Z = F(2), u = cy * X - sy * Z, d = sy * X + cy * Z, v = cp * Y - sp * d, dep = cp * d + sp * Y, per = 2.6 / (2.6 + dep), b = per * per * per; var (R, G, B) = cl ? (.16f, .55f, 1f) : (1f, .52f, .14f);
                cv.Dot(w * .5 + u * sc * per, h * .5 + v * sc * per, b, R * R, G * G, B * B);
            }
        });
        Console.WriteLine($"{nc} close, {nw} wide of {z.Length}"); Img.Save(c.Tone(0, 0, a.D("gamma", 1), a.D("knee", .15), true), w, h, a.S("out", "out.png"));
    }
}
