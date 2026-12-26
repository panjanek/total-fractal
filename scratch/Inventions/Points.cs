namespace Inventions;
public static partial class Lab
{
    /// <summary>n against its 3x+1 parity record, both read as binary fractions from the last digit up.</summary>
    public static void Parity(Args a)
    {
        var (w, h) = a.Size(); int bits = a.I("bits", 24); long m1 = a.I("m", 3), m2 = a.I("m2", 5), add = a.I("add", 1); int md = a.I("mode", 0); int pal = Pal.Id(a.S("pal", "prism"));
        static double Rev(long n, int b) { double s = 0, f = .5; for (int i = 0; i < b; i++, f /= 2) if (((n >> i) & 1) == 1) s += f; return s; }
        double Q(long n, long m, long add) { double s = 0, f = .5; Int128 x = n; for (int i = 0; i < bits; i++, f /= 2) if ((x & 1) == 1) { s += f; x = (m * x + add) >> 1; } else x >>= 1; return s; }
        double yaw = a.D("yaw", 30) * Math.PI / 180, pit = a.D("pitch", 25) * Math.PI / 180, cy = Math.Cos(yaw), sy = Math.Sin(yaw), cp = Math.Cos(pit), sp = Math.Sin(pit), sc = h * a.D("scale", md == 0 ? .96 : .6);
        var c = Canvas.Run(w, h, 1024, (job, cv) =>
        {
            for (long n = job; n < 1L << bits; n += 1024)
            {
                double x = Rev(n, bits) - .5, y = Q(n, m1, add) - .5, z = md == 0 ? 0 : Q(n, m2, add) - .5; if (md == 0) { cv.Dot(w * .5 + x * sc, h * .5 + y * sc); continue; }
                double u = cy * x - sy * z, d = sy * x + cy * z, v = cp * y - sp * d; var (R, G, B) = Pal.At(pal, .1 + .85 * (z + .5)); cv.Dot(w * .5 + u * sc, h * .5 + v * sc, 1, R * R, G * G, B * B);
            }
        });
        Img.Save(c.Tone(pal, 0, a.D("gamma", 1), a.D("knee", .1), md == 1), w, h, a.S("out", "out.png"));
    }
    /// <summary>Two players learn rock-paper-scissors from each other. The section x2-x1+y2-y1=0 of their strategies.</summary>
    public static void Rps(Args a)
    {
        var (w, h) = a.Size(); double e = a.D("e", .5), T = a.D("t", 20000), dt = a.D("dt", .02); int orbits = a.I("orbits", 24), pal = Pal.Id(a.S("pal", "prism")); double sc = h * a.D("scale", 1.0); int md = a.I("mode", 0); double k0 = a.D("k0", .02), k1 = a.D("k1", .32);
        var c = Canvas.Run(w, h, orbits, (job, cv) =>
        {
            double k = k0 + (k1 - k0) * job / Math.Max(1, orbits - 1); // starts as in Sato, Akiyama and Farmer: x=(.5,.01k,.5-.01k), y=(.5,.25,.25)
            double[] x0 = [.5, k, .5 - k], y0 = [.5, .25, .25]; double u1 = Math.Log(x0[0] / x0[2]), u2 = Math.Log(x0[1] / x0[2]), v1 = Math.Log(y0[0] / y0[2]), v2 = Math.Log(y0[1] / y0[2]); var (R, G, B) = Pal.Hue(a.D("h0", .07) + a.D("h1", .83) * job / orbits); double ex = e, ey = -e;
            (double, double) Soft(double p, double q) { double P = Math.Exp(p), Q = Math.Exp(q), s = 1 + P + Q; return (P / s, Q / s); }
            void F(double a1, double a2, double b1, double b2, out double d1, out double d2, out double d3, out double d4)
            {
                var (x1, x2) = Soft(a1, a2); var (y1, y2) = Soft(b1, b2); double x3 = 1 - x1 - x2, y3 = 1 - y1 - y2;
                double A1 = ex * y1 - y2 + y3, A2 = y1 + ex * y2 - y3, A3 = -y1 + y2 + ex * y3, B1 = ey * x1 - x2 + x3, B2 = x1 + ey * x2 - x3, B3 = -x1 + x2 + ey * x3; d1 = A1 - A3; d2 = A2 - A3; d3 = B1 - B3; d4 = B2 - B3;
            }
            double Sec() { var (x1, x2) = Soft(u1, u2); var (y1, y2) = Soft(v1, v2); return x2 - x1 + y2 - y1; }
            double last = Sec(); var P1 = Soft(u1, u2); var V1 = Soft(v1, v2);
            for (double t = 0; t < T; t += dt)
            {
                F(u1, u2, v1, v2, out var a1, out var a2, out var a3, out var a4); double q = dt / 2; F(u1 + q * a1, u2 + q * a2, v1 + q * a3, v2 + q * a4, out var b1, out var b2, out var b3, out var b4);
                F(u1 + q * b1, u2 + q * b2, v1 + q * b3, v2 + q * b4, out var c1, out var c2, out var c3, out var c4); F(u1 + dt * c1, u2 + dt * c2, v1 + dt * c3, v2 + dt * c4, out var d1, out var d2, out var d3, out var d4);
                u1 += dt / 6 * (a1 + 2 * (b1 + c1) + d1); u2 += dt / 6 * (a2 + 2 * (b2 + c2) + d2); v1 += dt / 6 * (a3 + 2 * (b3 + c3) + d3); v2 += dt / 6 * (a4 + 2 * (b4 + c4) + d4);
                double s = Sec(); var p = Soft(u1, u2); var vv = Soft(v1, v2);
                if (md == 0 ? last < 0 && s >= 0 : true)
                {
                    double f = md == 0 ? last / (last - s) : 1, X1 = P1.Item1 + f * (p.Item1 - P1.Item1), X2 = P1.Item2 + f * (p.Item2 - P1.Item2); double X = X2 + .5 * (1 - X1 - X2) - .5 + 0, Y = (1 - X1 - X2) * .8660254 - .2887; if (md == 2) { double yw = a.D("yaw", 30) * Math.PI / 180, pt = a.D("pitch", 20) * Math.PI / 180, zz = vv.Item1 - .333, uu = Math.Cos(yw) * X - Math.Sin(yw) * zz, dd = Math.Sin(yw) * X + Math.Cos(yw) * zz; Y = Math.Cos(pt) * Y - Math.Sin(pt) * dd; X = uu; } X -= a.D("cx", 0); Y -= a.D("cy", 0);
                    cv.Dot(w * .5 + X * sc, h * .5 + Y * sc, 1, R * R, G * G, B * B);
                }
                last = s; P1 = p; V1 = vv;
            }
        });
        Img.Save(c.Tone(pal, 0, a.D("gamma", 1), a.D("knee", .1), true), w, h, a.S("out", "out.png"));
    }
    /// <summary>A two-heap game with a few allowed moves. Colour: who wins and in how many moves with best play.</summary>
    public static void Game(Args a)
    {
        var (w, h) = a.Size(); var rnd = new Random(a.I("seed", 1)); int n = a.I("moves", 4), R = a.I("reach", 5); var mv = new List<(int X, int Y)>(); var V = a.V("set");
        if (V.Length > 0) for (int i = 0; i + 1 < V.Length; i += 2) mv.Add(((int)V[i], (int)V[i + 1])); else while (mv.Count < n) { var m = (rnd.Next(-R + 2, R + 1), rnd.Next(-R + 2, R + 1)); if (m.Item1 + m.Item2 > 0 && !mv.Contains(m)) mv.Add(m); }
        int cell = a.I("cell", 1), W = w / cell, H = h / cell, S = W + H + 40, ox = a.I("ox", 0), oy = a.I("oy", 0); W += ox; H += oy; S = W + H + 8 * R; var r = new int[S * S]; bool lose = a.I("misere", 0) == 1;
        for (int d = 0; d < S; d++) for (int x = 0; x <= d; x++)
            {
                int y = d - x, win = int.MaxValue, los = -1; bool any = false; foreach (var (X, Y) in mv) { int p = x - X, q = y - Y; if (p < 0 || q < 0) continue; any = true; int v = r[q * S + p]; if ((v & 1) == 0) win = Math.Min(win, v); else los = Math.Max(los, v); }
                r[y * S + x] = !any ? (lose ? 1 : 0) : win != int.MaxValue ? win + 1 : los + 1; // even: the player to move loses
            }
        int pal = Pal.Id(a.S("pal", "prism")), pal2 = Pal.Id(a.S("pal2", a.S("pal", "prism"))); double k = a.D("rate", .02), hi = a.D("lift", 0); var o = new byte[w * h * 4];
        Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { int v = r[Math.Min(S - 1, y / cell + oy) * S + Math.Min(S - 1, x / cell + ox)]; var (A, B, C) = (v & 1) == 0 ? Pal.At(pal, 1 - .8 * ((v * k) % 1)) : Pal.At(pal2, hi + .55 * ((v * k) % 1)); Img.Set(o, y * w + x, A, B, C); } });
        Console.WriteLine("moves " + string.Join(" ", mv)); Img.Save(o, w, h, a.S("out", "out.png"));
    }
}
