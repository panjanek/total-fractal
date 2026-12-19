using OpenTK.Mathematics;
using TotalFractal.Cli.Commands;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Paths;

/// <summary>A push found for one map: how far along the direction, and how its orbits escape there.</summary>
public readonly record struct GhostFit(double Push, double Median, double Escaped);

/// <summary>
/// Finds how far to push a map along a direction in coefficient space so that it has just lost its
/// attractor (a boundary crisis): orbits started over the attractor's frame escape, but only after a
/// median of about <c>target</c> steps, tracing the attractor's ghost meanwhile. Escape times come
/// from <see cref="EscapeBatchEvaluator"/>: 64 pushes per dispatch, a 64x36 grid of start points each.
/// For cubic maps only start points in the attractor's basin count - those that stay bounded at push 0:
/// cubic attractors have thin basins, and start points outside them escape in a few steps at any push,
/// which made the median look like a crisis before any push. Quadratic maps count every point, as they
/// always have (their basins mostly cover the frame; where they don't, the push would move by a few per
/// cent and every existing ghost take with it). One family per take, so the rule never switches mid-take.
/// </summary>
public sealed class GhostPush : IDisposable
{
    private const int Gx = 64, Gy = 36, Pushes = EscapeBatchEvaluator.BatchSize;

    /// <summary>Largest push tried (coefficient units).</summary>
    public const double MaxPush = 2.0;

    private const double MinPush = 1e-4;

    private readonly EscapeBatchEvaluator _ev;
    private readonly double _target;

    // The basin mask of the last map measured (start points bounded at push 0), null = every point.
    private double[]? _maskMap;
    private Vector4 _maskRect;
    private int _maskCap;
    private bool[]? _mask;

    /// <param name="target">Median escape steps wanted.</param>
    public GhostPush(double target)
    {
        _target = target;
        _ev = new EscapeBatchEvaluator(Gx, Gy, Cap(target));
    }

    private static int Cap(double target) => (int)Math.Clamp(4 * target, 200, 20000);

    /// <summary>Median escape steps (bounded = infinity) and the share that escaped within the cap, at each push.</summary>
    public (double Median, double Escaped)[] Measure(double[] c, double[] dir, IReadOnlyList<double> pushes, OrbitView box, double aspect, double? target = null)
    {
        if (target is { } t)
            _ev.MaxIterations = Cap(t);
        float hw = (float)(box.HalfHeight * aspect), hh = (float)box.HalfHeight;
        var rect = new Vector4((float)box.Cx - hw, (float)box.Cy - hh, (float)box.Cx + hw, (float)box.Cy + hh);
        var items = pushes.Select(p => (PolyMap.FromArray(c.Select((v, i) => (float)(v + p * dir[i])).ToArray()), rect)).ToList();
        float[][] esc = _ev.Evaluate(items);
        bool[]? mask = BasinMask(c, rect);
        return esc.Select(e =>
        {
            IEnumerable<float> points = mask is null ? e : e.Where((_, i) => mask[i]);
            var sorted = points.Select(v => v < 0 ? double.PositiveInfinity : v).OrderBy(v => v).ToArray();
            return (sorted[sorted.Length / 2], sorted.Count(double.IsFinite) / (double)sorted.Length);
        }).ToArray();
    }

    /// <summary>
    /// The start points of the grid over <paramref name="rect"/> that map <paramref name="c"/> keeps bounded
    /// (within the escape cap), or null when that is all of them or none, or the map is quadratic (then every
    /// point counts).
    /// </summary>
    private bool[]? BasinMask(double[] c, Vector4 rect)
    {
        if (c.Length <= MapFamily.Quadratic.Count)
            return null;
        int cap = _ev.MaxIterations;
        if (_maskMap != null && _maskCap == cap && _maskRect == rect && _maskMap.SequenceEqual(c))
            return _mask;
        float[] e = _ev.Evaluate(new[] { (PolyMap.FromArray(c.Select(v => (float)v).ToArray()), rect) })[0];
        bool[] inside = e.Select(v => v < 0).ToArray();
        int n = inside.Count(b => b);
        (_maskMap, _maskRect, _maskCap) = ((double[])c.Clone(), rect, cap);
        _mask = n == 0 || n == inside.Length ? null : inside;
        return _mask;
    }

    /// <summary>
    /// The smallest push with a median escape of <paramref name="target"/> steps (default: the one given
    /// at construction): first near <paramref name="near"/> (the previous frame's push), else over the
    /// whole range. Push 0 when the map already escapes that fast; null when no push up to
    /// <see cref="MaxPush"/> makes it.
    /// </summary>
    public GhostFit? Find(double[] c, double[] dir, OrbitView box, double aspect, double? near = null, double? target = null)
    {
        double tgt = target ?? _target;
        _ev.MaxIterations = Cap(tgt);
        if (near is > 0 and var n)
        {
            var pushes = Geometric(n * 0.7, n * 1.45);
            if (Crossing(c, dir, pushes, box, aspect, tgt, out GhostFit fit, out _))
                return fit;
        }
        var coarse = Geometric(MinPush, MaxPush);
        if (!Crossing(c, dir, coarse, box, aspect, tgt, out GhostFit cf, out int k))
            return null;
        if (k == 0)
            return cf;
        var fine = Enumerable.Range(0, Pushes).Select(i => coarse[k - 1] + (coarse[k] - coarse[k - 1]) * i / (Pushes - 1.0)).ToArray();
        return Crossing(c, dir, fine, box, aspect, tgt, out GhostFit ff, out _) ? ff : cf;
    }

    private static double[] Geometric(double lo, double hi)
        => Enumerable.Range(0, Pushes).Select(i => lo * Math.Pow(hi / lo, i / (Pushes - 1.0))).ToArray();

    /// <summary>The first push where the median escape falls to the target, interpolated in log(median).</summary>
    private bool Crossing(double[] c, double[] dir, double[] pushes, OrbitView box, double aspect, double target, out GhostFit fit, out int k)
    {
        var m = Measure(c, dir, pushes, box, aspect);
        double cap = _ev.MaxIterations;
        fit = default;
        for (k = 0; k < pushes.Length; k++)
        {
            if (!(m[k].Median <= target))
                continue;
            if (k == 0)
            {
                // Already escaping this fast at the first push: only meaningful when the range starts at zero.
                if (pushes[0] > MinPush * 1.01)
                    return false;
                fit = new GhostFit(0, m[0].Median, m[0].Escaped);
                return true;
            }
            double m0 = Math.Min(m[k - 1].Median, cap), m1 = Math.Max(m[k].Median, 1);
            double f = m0 > m1 ? Math.Clamp(Math.Log(m0 / target) / Math.Log(m0 / m1), 0, 1) : 1;
            fit = new GhostFit(pushes[k - 1] + f * (pushes[k] - pushes[k - 1]), target, m[k].Escaped);
            return true;
        }
        return false;
    }

    /// <summary>Directions "auto" tries: the constant terms a1 and a7 (they shift the map), both ways.</summary>
    public static readonly (int Index, int Sign)[] AutoAxes = { (0, -1), (0, 1), (6, -1), (6, 1) };

    /// <summary>
    /// The auto direction: of <see cref="AutoAxes"/>, the one whose push is smallest (the nearest crisis,
    /// so the ghost looks most like the attractor), preferring those where most orbits (75%) escape within
    /// four times the target; a long tail of survivors means another attractor or a slow leak nearby.
    /// </summary>
    public (int Index, int Sign, GhostFit Fit)? BestAxis(double[] c, OrbitView box, double aspect)
    {
        var fits = AutoAxes.Select(a => (a.Index, a.Sign, Fit: Find(c, Axis(c.Length, a.Index, a.Sign), box, aspect)))
                           .Where(x => x.Fit is { Push: > 0 })
                           .Select(x => (x.Index, x.Sign, Fit: x.Fit!.Value)).ToList();
        var pool = fits.Where(x => x.Fit.Escaped >= 0.75).ToList();
        if (pool.Count == 0)
            pool = fits;
        return pool.Count == 0 ? null : pool.MinBy(x => x.Fit.Push);
    }

    /// <summary>"a1", "-a7", "+a12" -> (0-based index, sign). The index is checked against the map in <see cref="Axis"/>.</summary>
    public static (int Index, int Sign) ParseAxis(string s)
    {
        string t = s.Trim();
        int sign = 1;
        if (t.StartsWith('-') || t.StartsWith('+'))
        {
            sign = t[0] == '-' ? -1 : 1;
            t = t[1..];
        }
        if (t.Length >= 2 && (t[0] is 'a' or 'A') && int.TryParse(t[1..], out int i) && i >= 1 && i <= MapFamily.MaxCount)
            return (i - 1, sign);
        throw new CliException($"'{s}' is not a direction: a coefficient name with an optional sign, e.g. -a1 or a7 (or auto).");
    }

    public static string AxisName(int index, int sign) => $"{(sign < 0 ? "-" : "+")}a{index + 1}";

    /// <summary>The unit direction of "a1", "-a7" (0-based index, sign) for maps with <paramref name="dims"/> coefficients.</summary>
    public static double[] Axis(int dims, int index, int sign)
    {
        if (index >= dims)
            throw new CliException($"a{index + 1}: the map has only {dims} coefficients (a1..a{dims}).");
        var d = new double[dims];
        d[index] = sign;
        return d;
    }

    public void Dispose() => _ev.Dispose();
}
