namespace Inventions;
public static partial class Lab
{
    /// <summary>Three Lennard-Jones atoms on a ring. Section of the relative motion at one fixed energy: position against momentum.</summary>
    public static void Ring3(Args a)
    {
        var (w, h) = a.Size(); double L = a.D("ring", 4.2), E = a.D("e", -1.5), T = a.D("t", 3000), dt = a.D("dt", .002); int orbits = a.I("orbits", 60), md = a.I("mode", 0); int pal = Pal.Id(a.S("pal", "prism"));
        // Gaps a,b,c with a+b+c=L. Two free coordinates: u=(a-b)/sqrt2, v=(a+b-2c)/sqrt6. Potential sum of three bonds.
        static double U(double r) { double k = 1 / (r * r); k = k * k * k; return 4 * k * (k - 1); } static double D(double r) { double k = 1 / (r * r), k3 = k * k * k; return -24 * k3 * (2 * k3 - 1) / r; }
        double S2 = Math.Sqrt(2), S6 = Math.Sqrt(6); (double, double, double) Gaps(double u, double v) { double m = L / 3; return (m + u / S2 + v / S6, m - u / S2 + v / S6, m - 2 * v / S6); }
        double Pot(double u, double v) { var (p, q, r) = Gaps(u, v); return p < .8 || q < .8 || r < .8 ? 1e9 : U(p) + U(q) + U(r); }
        void F(double u, double v, out double fu, out double fv) { var (p, q, r) = Gaps(u, v); double A = D(p), B = D(q), C = D(r); fu = -(A - B) / S2; fv = -(A + B - 2 * C) / S6; }
        double R0 = 1.9 * L / 3; double vmax = 0, vmin = 0; for (double v = -R0; v < R0; v += .001) if (Pot(0, v) < E) { vmax = Math.Max(vmax, v); vmin = Math.Min(vmin, v); } double pm = Math.Sqrt(2 * Math.Max(0, E - new[] { 0 }.Concat(Enumerable.Range(0, 4000).Select(_ => 0)).Select((_, i) => Pot(0, vmin + (vmax - vmin) * i / 4000)).Min()));
        double sx = .44 * w / Math.Max(1e-6, (vmax - vmin) / 2), sy = .46 * h / pm, mid = (vmax + vmin) / 2;
        var c = Canvas.Run(w, h, orbits, (job, cv) =>
        {
            var rnd = new Random(job * 7 + a.I("seed", 1)); double u = 0, v, pv, pu2; int g = 0; do { v = vmin + (vmax - vmin) * rnd.NextDouble(); pv = pm * (2 * rnd.NextDouble() - 1); pu2 = 2 * (E - Pot(0, v)) - pv * pv; } while (pu2 <= 0 && g++ < 9999); if (pu2 <= 0) return; double pu = Math.Sqrt(pu2);
            var (R, G, B) = Pal.At(Pal.Id(a.S("ink", "prism")), .3 + .65 * Math.Abs(v - mid) / ((vmax - vmin) / 2)); F(u, v, out var fu, out var fv); double e0 = E;
            for (double t = 0; t < T; t += dt)
            {
                double ou = u, ov = v, opv = pv; pu += .5 * dt * fu; pv += .5 * dt * fv; u += dt * pu; v += dt * pv; F(u, v, out fu, out fv); pu += .5 * dt * fu; pv += .5 * dt * fv;
                if (ou < 0 && u >= 0) { double f = -ou / (u - ou); cv.Dot(w * .5 + (ov + f * (v - ov) - mid) * sx, h * .5 + (opv + f * (pv - opv)) * sy, 1, R * R, G * G, B * B); }
            }
        });
        Img.Save(c.Tone(pal, 0, a.D("gamma", 1), a.D("knee", .1), true), w, h, a.S("out", "out.png"));
    }
    /// <summary>Outcome of every two-heap position as a Grundy number, for "nim with a twist": reduce one heap by any amount, or both by amounts whose difference is below k.</summary>
    public static void Grundy(Args a)
    {
        var (w, h) = a.Size(); int S = Math.Max(w, h), k = a.I("k", 1), alt = a.I("alt", 0); int pal = Pal.Id(a.S("pal", "prism")); int M = 4 * S, words = M / 64 + 1; var g = new int[S * S]; var row = new ulong[S * words]; var col = new ulong[S * words]; var dia = new ulong[2 * S * words];
        for (int s = 0; s <= 2 * (S - 1); s++) Parallel.For(Math.Max(0, s - S + 1), Math.Min(S - 1, s) + 1, new ParallelOptions { MaxDegreeOfParallelism = s < 200 ? 1 : 16 }, x =>
        {   // cells on one antidiagonal never see each other
            int y = s - x, d = x - y + S; for (int i = 0; i < words; i++) { ulong b = row[y * words + i] | col[x * words + i]; if (alt == 0 || ((x ^ y) & alt) == 0) for (int e = -k + 1; e < k; e++) if (d + e >= 0 && d + e < 2 * S) b |= dia[(d + e) * words + i]; if (b != ulong.MaxValue) { int z = System.Numerics.BitOperations.TrailingZeroCount(~b), v = i * 64 + z; g[y * S + x] = v; row[y * words + i] |= 1UL << z; col[x * words + i] |= 1UL << z; Interlocked.Or(ref dia[d * words + i], 1UL << z); break; } }
        });
        var o = new byte[w * h * 4]; double q = a.D("rate", 1.0); int md = a.I("mode", 0); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int v = g[y * S + x]; double t = md == 0 ? v / (q * (x + y + 1)) : md == 1 ? (v % 64) / 64.0 : Math.Abs(v - Math.Abs(x - y)) / (q * (x + y + 1.0)); var (R, G, B) = Pal.At(pal, t); Img.Set(o, y * w + x, R, G, B); } Img.Save(o, w, h, a.S("out", "out.png"));
    }
    /// <summary>Kicked top: a spin turned about y by p, then twisted about z in proportion to z. Orbits on the sphere.</summary>
    public static void Top(Args a)
    {
        var (w, h) = a.Size(); double k = a.D("k", 2.6), p = a.D("p", Math.PI / 2), yaw = a.D("yaw", 20) * Math.PI / 180, pit = a.D("pitch", 20) * Math.PI / 180, cp = Math.Cos(p), sp = Math.Sin(p), cy = Math.Cos(yaw), sy = Math.Sin(yaw), ct = Math.Cos(pit), st = Math.Sin(pit), sc = h * .47; int orbits = a.I("orbits", 160), n = a.I("n", 60000); int pal = Pal.Id(a.S("pal", "prism"));
        var c = Canvas.Run(w, h, orbits, (job, cv) =>
        {
            double z = 1 - 2 * (job + .5) / orbits, f = job * 2.39996, r = Math.Sqrt(1 - z * z), x = r * Math.Cos(f), y = r * Math.Sin(f); var (R, G, B) = Pal.Hue(.5 + .5 * z);
            for (int i = 0; i < n; i++) { double X = cp * x + sp * z, Z = -sp * x + cp * z, q = k * Z, C = Math.Cos(q), S = Math.Sin(q); x = C * X - S * y; y = S * X + C * y; z = Z; double u = cy * x - sy * y, d = sy * x + cy * y, v = ct * z - st * d, e = ct * d + st * z; cv.Dot(w * .5 + u * sc, h * .5 + v * sc, e < 0 ? 1 : .12, R * R, G * G, B * B); }
        });
        Img.Save(c.Tone(pal, 0, a.D("gamma", 1), a.D("knee", .1), true), w, h, a.S("out", "out.png"));
    }
}
