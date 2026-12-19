using System.Globalization;

namespace TotalFractal.Model;

/// <summary>An attracting cycle of a map: its points in orbit order, how fast it attracts, its basin share.</summary>
public sealed class BasinCycle
{
    public int Period { get; init; }

    /// <summary>The cycle's points in orbit order: the map takes point i to point i + 1 (mod period).</summary>
    public double[] X { get; set; } = Array.Empty<double>();
    public double[] Y { get; set; } = Array.Empty<double>();

    /// <summary>Contraction per step near the cycle, |largest multiplier|^(1 / period), in (0, 1).</summary>
    public double Rate { get; init; }

    /// <summary>Share of the census seeds that settle on it.</summary>
    public double Share { get; set; }

    /// <summary>Colour slot given by tracking along a take (-1 = not tracked yet).</summary>
    public int Slot { get; set; } = -1;

    /// <summary>Rotate the point order so that point <paramref name="shift"/> becomes point 0.</summary>
    public void Rotate(int shift)
    {
        int p = Period;
        shift = ((shift % p) + p) % p;
        if (shift == 0)
            return;
        X = Enumerable.Range(0, p).Select(i => X[(i + shift) % p]).ToArray();
        Y = Enumerable.Range(0, p).Select(i => Y[(i + shift) % p]).ToArray();
    }
}

/// <summary>
/// The bounded orbits that settle on no cycle: a strange attractor, an invariant circle, or several of
/// them. They are one class (their fragments are hard to tell apart and rarely more than one), known by
/// points on them.
/// </summary>
public sealed class BasinSet
{
    public double Share { get; set; }

    /// <summary>Points on the set's orbits (where census orbits that ended on it were after 100 steps).</summary>
    public double[] X { get; set; } = Array.Empty<double>();
    public double[] Y { get; set; } = Array.Empty<double>();
}

/// <summary>The attractors that orbits started in a box settle on, and the share of each basin.</summary>
public sealed class BasinCensus
{
    public List<BasinCycle> Cycles { get; } = new();
    public BasinSet? Set { get; set; }

    /// <summary>Share of the census seeds that escape.</summary>
    public double Escape { get; set; }

    /// <summary>Attractors whose basin holds at least <paramref name="minShare"/> of the seeds.</summary>
    public int Count(double minShare) => Cycles.Count(c => c.Share >= minShare) + (Set is { } s && s.Share >= minShare ? 1 : 0);

    /// <summary>"cycle 2 24%, fixed point 21%, strange 42%, escape 13%".</summary>
    public string Describe()
    {
        static string P(double x) => (100 * x).ToString("F0", CultureInfo.InvariantCulture) + "%";
        var parts = Cycles.OrderByDescending(c => c.Share)
            .Select(c => $"{(c.Period == 1 ? "fixed point" : $"cycle {c.Period}")} {P(c.Share)}").ToList();
        if (Set != null)
            parts.Add($"strange {P(Set.Share)}");
        parts.Add($"escape {P(Escape)}");
        return string.Join(", ", parts);
    }
}

/// <summary>
/// Basins of attraction of a quadratic map: which attractor the orbit of each start point settles on.
/// <see cref="Census"/> finds the attractors (CPU, double precision); <see cref="SetMask"/> rasterises the
/// strange set for the GPU view (basins.comp).
/// </summary>
public static class Basins
{
    public const double EscapeRadius2 = 1e8;

    /// <summary>Longest cycle the census looks for.</summary>
    public const int MaxPeriod = 256;

    private const int Recorded = 2 * MaxPeriod + 1;

    /// <summary>
    /// Run <paramref name="seeds"/> orbits from uniform random points in <paramref name="box"/> (plus any
    /// <paramref name="extra"/> start points, which find attractors but do not count in the shares) for
    /// <paramref name="transient"/> steps, then sort them: escaped, on an attracting cycle (found by its
    /// return within 1e-4 of the box, refined and kept when its multiplier is below 1), or on the set.
    /// </summary>
    public static BasinCensus Census(double[] a, (double X0, double Y0, double X1, double Y1) box, int seeds = 2048,
                                     int transient = 1500, int rngSeed = 1, IReadOnlyList<(double X, double Y)>? extra = null)
    {
        var rng = new Random(rngSeed);
        int total = seeds + (extra?.Count ?? 0);
        var sx = new double[total];
        var sy = new double[total];
        for (int i = 0; i < seeds; i++)
        {
            sx[i] = box.X0 + rng.NextDouble() * (box.X1 - box.X0);
            sy[i] = box.Y0 + rng.NextDouble() * (box.Y1 - box.Y0);
        }
        for (int i = seeds; i < total; i++)
            (sx[i], sy[i]) = extra![i - seeds];
        double scale = Math.Max(box.X1 - box.X0, box.Y1 - box.Y0) / 2;
        double loose = 1e-4 * scale;

        // Per seed: -1 escaped, 0 bounded on no cycle, p > 0 returns after p steps; and where it was.
        var period = new int[total];
        var fx = new double[total];
        var fy = new double[total];
        // Where each orbit was early on: the set's samples. Inside a periodic window too long for the period
        // test, the set's orbits wander a while and then settle on its cycle; sampled late they would show
        // only that cycle, not the region the orbits on screen cross on their way.
        var ex = new double[total];
        var ey = new double[total];
        int early = Math.Min(100, transient / 4);
        Parallel.For(0, total, i =>
        {
            double x = sx[i], y = sy[i];
            for (int n = 0; n < transient; n++)
            {
                if (n == early)
                {
                    ex[i] = x;
                    ey[i] = y;
                }
                AttractorAnalysis.Step(a, ref x, ref y);
                if (!(x * x + y * y < EscapeRadius2))
                {
                    period[i] = -1;
                    return;
                }
            }
            Span<double> rx = stackalloc double[Recorded];
            Span<double> ry = stackalloc double[Recorded];
            for (int n = 0; n < Recorded; n++)
            {
                rx[n] = x;
                ry[n] = y;
                AttractorAnalysis.Step(a, ref x, ref y);
                if (!(x * x + y * y < EscapeRadius2))
                {
                    period[i] = -1;
                    return;
                }
            }
            fx[i] = rx[0];
            fy[i] = ry[0];
            for (int p = 1; p <= MaxPeriod; p++)
                if (Dist(rx[p], ry[p], rx[0], ry[0]) < loose && Dist(rx[2 * p], ry[2 * p], rx[p], ry[p]) < loose)
                {
                    period[i] = p;
                    return;
                }
        });

        var census = new BasinCensus();
        var setX = new List<double>();
        var setY = new List<double>();
        int escaped = 0, onSet = 0;
        var counts = new List<int>();
        var unsettled = new List<int>();
        var failed = new List<(int P, double X, double Y)>();
        for (int i = 0; i < total; i++)
        {
            bool counted = i < seeds;
            if (period[i] < 0)
            {
                if (counted)
                    escaped++;
                continue;
            }
            int k = -1;
            if (period[i] > 0)
            {
                k = census.Cycles.FindIndex(c => c.Period == period[i] && Near(c, fx[i], fy[i], 1e-3 * scale));
                int pi = period[i];
                double xi = fx[i], yi = fy[i];
                bool failedBefore = k < 0 && failed.Any(f => f.P == pi && Dist(f.X, f.Y, xi, yi) < 1e-3 * scale);
                BasinCycle? cyc = k < 0 && !failedBefore ? Refine(a, xi, yi, pi, scale) : null;
                if (k < 0 && !failedBefore && cyc == null)
                    failed.Add((pi, xi, yi));
                if (cyc != null)
                {
                    // A weakly attracting cycle (near a bifurcation) converges slowly: seeds that have not
                    // settled yet refine to points a little apart. They are the same cycle.
                    k = census.Cycles.FindIndex(c => c.Period == cyc.Period && Near(c, cyc.X[0], cyc.Y[0], 1e-2 * scale));
                    if (k < 0)
                    {
                        census.Cycles.Add(cyc);
                        counts.Add(0);
                        k = census.Cycles.Count - 1;
                    }
                }
            }
            if (k >= 0)
            {
                if (counted)
                    counts[k]++;
                continue;
            }
            unsettled.Add(i);
        }

        // Bounded seeds on no cycle yet: near a weakly attracting cycle (rate close to 1) an orbit takes far
        // longer than the transient to settle. Follow those that are close to a cycle point a while longer.
        var late = new int[unsettled.Count];
        if (census.Cycles.Count > 0)
            Parallel.For(0, unsettled.Count, u =>
            {
                int i = unsettled[u];
                late[u] = -1;
                if (!census.Cycles.Any(c => Near(c, fx[i], fy[i], 0.05 * scale)))
                    return;
                double x = fx[i], y = fy[i];
                for (int n = 0; n < LateSteps; n++)
                {
                    AttractorAnalysis.Step(a, ref x, ref y);
                    if (!(x * x + y * y < EscapeRadius2))
                        return;
                    if ((n & 15) == 15)
                        for (int k = 0; k < census.Cycles.Count; k++)
                            if (Near(census.Cycles[k], x, y, loose))
                            {
                                late[u] = k;
                                return;
                            }
                }
            });
        for (int u = 0; u < unsettled.Count; u++)
        {
            int i = unsettled[u];
            bool counted = i < seeds;
            if (late[u] >= 0 && census.Cycles.Count > 0)
            {
                if (counted)
                    counts[late[u]]++;
                continue;
            }
            if (counted)
                onSet++;
            if (setX.Count < 256)
            {
                setX.Add(ex[i]);
                setY.Add(ey[i]);
            }
        }
        double n0 = Math.Max(1, seeds);
        for (int k = 0; k < census.Cycles.Count; k++)
            census.Cycles[k].Share = counts[k] / n0;
        census.Escape = escaped / n0;
        if (setX.Count > 0)
            census.Set = new BasinSet { Share = onSet / n0, X = setX.ToArray(), Y = setY.ToArray() };
        return census;
    }

    /// <summary>Extra steps for a bounded seed near a cycle point that has not settled in the transient.</summary>
    private const int LateSteps = 30000;

    private static double Dist(double x0, double y0, double x1, double y1) => Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));

    private static bool Near(BasinCycle c, double x, double y, double tol)
    {
        for (int i = 0; i < c.Period; i++)
            if (Dist(c.X[i], c.Y[i], x, y) < tol)
                return true;
        return false;
    }

    /// <summary>
    /// Follow a returning orbit until it settles on its cycle; the cycle when it attracts (largest
    /// multiplier below 1), else null (a near-return of a chaotic orbit, or a neutral cycle).
    /// </summary>
    private static BasinCycle? Refine(double[] a, double x, double y, int p, double scale)
    {
        double tight = 1e-11 * scale;
        int laps = Math.Clamp(400000 / p, 50, 4000);
        for (int lap = 0; lap < laps; lap++)
        {
            double x0 = x, y0 = y;
            for (int n = 0; n < p; n++)
                AttractorAnalysis.Step(a, ref x, ref y);
            if (!(x * x + y * y < EscapeRadius2))
                return null;
            if (Dist(x, y, x0, y0) < tight)
                break;
        }
        // The cycle's points, and the product of the Jacobians around it.
        var px = new double[p];
        var py = new double[p];
        double m00 = 1, m01 = 0, m10 = 0, m11 = 1;
        for (int n = 0; n < p; n++)
        {
            px[n] = x;
            py[n] = y;
            double j00 = a[1] + 2 * a[3] * x + a[4] * y, j01 = a[2] + a[4] * x + 2 * a[5] * y;
            double j10 = a[7] + 2 * a[9] * x + a[10] * y, j11 = a[8] + a[10] * x + 2 * a[11] * y;
            (m00, m01, m10, m11) = (j00 * m00 + j01 * m10, j00 * m01 + j01 * m11, j10 * m00 + j11 * m10, j10 * m01 + j11 * m11);
            AttractorAnalysis.Step(a, ref x, ref y);
        }
        if (Dist(x, y, px[0], py[0]) > 1e-6 * scale)
            return null;
        // An orbit spiralling into a cycle from alternating sides (multiplier near -1) returns after twice
        // the period: when its points coincide in steps of a divisor, it is that shorter cycle.
        for (int d = 1; d < p; d++)
            if (p % d == 0 && Enumerable.Range(0, p - d).All(i => Dist(px[i + d], py[i + d], px[i], py[i]) < 1e-6 * scale))
                return Refine(a, px[0], py[0], d, scale);
        // Eigenvalue magnitudes of the 2x2 product.
        double tr = m00 + m11, det = m00 * m11 - m01 * m10, disc = tr * tr / 4 - det;
        double lambda = disc >= 0 ? Math.Max(Math.Abs(tr / 2 + Math.Sqrt(disc)), Math.Abs(tr / 2 - Math.Sqrt(disc))) : Math.Sqrt(Math.Abs(det));
        if (!(lambda < 0.9999))
            return null;
        // Point 0: the leftmost one, so the order does not depend on where the seed entered the cycle.
        int first = 0;
        for (int n = 1; n < p; n++)
            if (px[n] < px[first] || (px[n] == px[first] && py[n] < py[first]))
                first = n;
        var c = new BasinCycle { Period = p, X = px, Y = py, Rate = Math.Clamp(Math.Pow(Math.Max(lambda, 1e-300), 1.0 / p), 1e-6, 0.9999) };
        c.Rotate(first);
        return c;
    }

    private static float Hyp(float dx, float dy) => MathF.Sqrt(dx * dx + dy * dy);

    /// <summary>Mask distance (cells) beyond which <see cref="SetMask"/> does not measure.</summary>
    public const float MaskCap = 8;

    /// <summary>
    /// The set as a distance field over its bounding box (a little enlarged): the orbits of its census
    /// points (<paramref name="steps"/> steps each, the first 50 skipped), and the distance from every
    /// cell centre of a <paramref name="size"/> grid to the nearest of their points, in cells (capped at
    /// <see cref="MaskCap"/>). Row-major, row 0 at the box's bottom. Interpolated and thresholded, it gives
    /// the set's region an edge that follows its orbits at any zoom.
    /// </summary>
    public static (double X0, double Y0, double X1, double Y1, float[] Dist)? SetMask(double[] a, IReadOnlyList<double> xs, IReadOnlyList<double> ys,
                                                                                      int size = 512, int steps = 4000)
    {
        int m = Math.Min(xs.Count, ys.Count);
        if (m == 0)
            return null;
        int perPoint = Math.Max(100, steps * 64 / m);
        var ox = new double[m][];
        var oy = new double[m][];
        Parallel.For(0, m, i =>
        {
            var bx = new List<double>(perPoint);
            var by = new List<double>(perPoint);
            double x = xs[i], y = ys[i];
            for (int n = 0; n < perPoint + 50; n++)
            {
                AttractorAnalysis.Step(a, ref x, ref y);
                if (!(x * x + y * y < EscapeRadius2))
                    break;
                if (n >= 50)
                {
                    bx.Add(x);
                    by.Add(y);
                }
            }
            ox[i] = bx.ToArray();
            oy[i] = by.ToArray();
        });
        double[] px = ox.SelectMany(o => o).ToArray(), py = oy.SelectMany(o => o).ToArray();
        if (px.Length == 0)
            return null;
        double x0 = px.Min(), x1 = px.Max(), y0 = py.Min(), y1 = py.Max();
        double pad = 0.01 * Math.Max(x1 - x0, y1 - y0) + 1e-9;
        x0 -= pad;
        x1 += pad;
        y0 -= pad;
        y1 += pad;
        // Each cell keeps the sample point nearest its centre (in cell units), passed on to its neighbours
        // in two sweeps (a vector distance transform): distances to the samples themselves, not to the cells
        // they fall in, so the region's edge follows them instead of the grid.
        int cells = size * size;
        var nx = new float[cells];
        var ny = new float[cells];
        var dist = new float[cells];
        Array.Fill(dist, float.MaxValue);
        double sx = size / (x1 - x0), sy = size / (y1 - y0);
        for (int k = 0; k < px.Length; k++)
        {
            float u = (float)((px[k] - x0) * sx), v = (float)((py[k] - y0) * sy);
            int i = Math.Clamp((int)u, 0, size - 1), j = Math.Clamp((int)v, 0, size - 1), c = j * size + i;
            float d = Hyp(u - (i + 0.5f), v - (j + 0.5f));
            if (d < dist[c])
            {
                dist[c] = d;
                nx[c] = u;
                ny[c] = v;
            }
        }
        void Take(int c, int from, int i, int j)
        {
            if (dist[from] == float.MaxValue)
                return;
            float d = Hyp(nx[from] - (i + 0.5f), ny[from] - (j + 0.5f));
            if (d < dist[c])
            {
                dist[c] = d;
                nx[c] = nx[from];
                ny[c] = ny[from];
            }
        }
        for (int j = 0; j < size; j++)
        {
            for (int i = 0; i < size; i++)
            {
                int c = j * size + i;
                if (i > 0) Take(c, c - 1, i, j);
                if (j > 0)
                {
                    Take(c, c - size, i, j);
                    if (i > 0) Take(c, c - size - 1, i, j);
                    if (i < size - 1) Take(c, c - size + 1, i, j);
                }
            }
            for (int i = size - 2; i >= 0; i--)
                Take(j * size + i, j * size + i + 1, i, j);
        }
        for (int j = size - 1; j >= 0; j--)
        {
            for (int i = size - 1; i >= 0; i--)
            {
                int c = j * size + i;
                if (i < size - 1) Take(c, c + 1, i, j);
                if (j < size - 1)
                {
                    Take(c, c + size, i, j);
                    if (i < size - 1) Take(c, c + size + 1, i, j);
                    if (i > 0) Take(c, c + size - 1, i, j);
                }
            }
            for (int i = 1; i < size; i++)
                Take(j * size + i, j * size + i - 1, i, j);
        }
        for (int c = 0; c < cells; c++)
            dist[c] = Math.Min(dist[c], MaskCap);
        return (x0, y0, x1, y1, dist);
    }

    /// <summary>
    /// The box of the start points whose orbits stay bounded (300 steps): a 96 x 54 grid over
    /// <paramref name="start"/> (at least 1 high), widened and re-centred while bounded points reach its
    /// edge, or narrowed onto them when they fill little of it; all but 0.5% of them on each side, with a
    /// 10% margin. Null when nothing stays bounded.
    /// </summary>
    public static OrbitView? BoundedFrame(double[] a, OrbitView start, double aspect)
    {
        const int gw = 96, gh = 54;
        OrbitView box = start with { HalfHeight = Math.Max(start.HalfHeight, 0.5) };
        OrbitView? best = null;
        for (int round = 0; round < 6; round++)
        {
            var (x0, y0, x1, y1) = box.Rect(aspect);
            var bounded = new bool[gw * gh];
            Parallel.For(0, gh, j =>
            {
                for (int i = 0; i < gw; i++)
                {
                    double x = x0 + (i + 0.5) / gw * (x1 - x0), y = y0 + (j + 0.5) / gh * (y1 - y0);
                    bool ok = true;
                    for (int n = 0; n < 300 && ok; n++)
                    {
                        AttractorAnalysis.Step(a, ref x, ref y);
                        ok = x * x + y * y < EscapeRadius2;
                    }
                    bounded[j * gw + i] = ok;
                }
            });
            var col = new double[gw];
            var row = new double[gh];
            int count = 0;
            for (int j = 0; j < gh; j++)
                for (int i = 0; i < gw; i++)
                    if (bounded[j * gw + i])
                    {
                        col[i]++;
                        row[j]++;
                        count++;
                    }
            if (count < 4)
                return best;
            var (ca, cb) = Quantiles(col, count, 0.005);
            var (ra, rb) = Quantiles(row, count, 0.005);
            double fx0 = x0 + ca / gw * (x1 - x0), fx1 = x0 + cb / gw * (x1 - x0);
            double fy0 = y0 + ra / gh * (y1 - y0), fy1 = y0 + rb / gh * (y1 - y0);
            double hh = Math.Max((fy1 - fy0) / 2, (fx1 - fx0) / 2 / aspect) * 1.1;
            best = new OrbitView((fx0 + fx1) / 2, (fy0 + fy1) / 2, Math.Max(hh, 1e-6));
            bool edge = ca < 1 || cb > gw - 1 || ra < 1 || rb > gh - 1;
            if (edge && box.HalfHeight < 64)
                box = new OrbitView(best.Value.Cx, best.Value.Cy, Math.Max(box.HalfHeight * 2, best.Value.HalfHeight * 2));
            else if (!edge && best.Value.HalfHeight < 0.3 * box.HalfHeight)
                box = best.Value with { HalfHeight = best.Value.HalfHeight * 1.5 };
            else
                return best;
        }
        return best;
    }

    /// <summary>Positions (continuous, in cells) where the cumulative count passes q and 1 - q of the total.</summary>
    private static (double Lo, double Hi) Quantiles(double[] sums, double total, double q)
    {
        double acc = 0, lo = 0, hi = sums.Length;
        bool haveLo = false;
        for (int i = 0; i < sums.Length; i++)
        {
            double next = acc + sums[i];
            if (!haveLo && next >= q * total)
            {
                lo = i + (sums[i] > 0 ? (q * total - acc) / sums[i] : 0);
                haveLo = true;
            }
            if (next >= (1 - q) * total)
            {
                hi = i + (sums[i] > 0 ? ((1 - q) * total - acc) / sums[i] : 1);
                break;
            }
            acc = next;
        }
        return (lo, hi);
    }
}
