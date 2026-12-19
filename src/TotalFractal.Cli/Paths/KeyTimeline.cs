namespace TotalFractal.Cli.Paths;

/// <summary>
/// Frame -> position along a keyframe path (arc, 0..1) with pinned arrival times, holds and eased
/// stops. Anchors are the start, every pinned key and the end. Between two anchors the path runs at
/// one cruise speed; an eased key ramps the speed down to 0 (or up from 0) with a smoothstep over the
/// ease time, and every stretch gets the time its ramps cost, so the speed stays continuous through
/// keys without an ease. A hold keeps the position at its key for that many frames after arrival.
/// </summary>
public sealed class KeyTimeline
{
    private readonly record struct Piece(double F0, double T, double Arc0, double Delta, double V, double Rs, double Re);

    private readonly List<Piece> _pieces = new();

    /// <summary>Frame position where each key is reached.</summary>
    public double[] Arrive { get; }

    /// <summary>Frame position where each key's hold ends (= Arrive without a hold).</summary>
    public double[] Depart { get; }

    /// <param name="keyArc">Arc position of every key (key 0 at 0; for an open path the last at 1).</param>
    /// <param name="loop">Closed path: after the last key the path returns to key 0 (arc 1) at endF.</param>
    /// <param name="endF">Frame position of the end of the timeline.</param>
    /// <param name="pinFrames">Pinned arrival frame per key, NaN where paced (null = none).</param>
    /// <param name="holdFrames">Hold per key in frames.</param>
    /// <param name="easeIn">Slow arrival per key.</param>
    /// <param name="easeOut">Slow departure per key.</param>
    /// <param name="easeFrames">Ramp length in frames (shortened where a stretch is too short).</param>
    public KeyTimeline(double[] keyArc, bool loop, double endF, double[]? pinFrames, double[] holdFrames,
                       bool[] easeIn, bool[] easeOut, double easeFrames)
    {
        int n = keyArc.Length, m = loop ? n + 1 : n;
        var karc = new double[m];
        var hold = new double[m];
        for (int k = 0; k < n; k++)
        {
            karc[k] = keyArc[k];
            hold[k] = holdFrames[k];
        }
        if (loop)
            karc[n] = 1;
        bool In(int k) => easeIn[k % n];
        bool Out(int k) => easeOut[k % n];

        var arrive = Enumerable.Repeat(double.NaN, m).ToArray();
        arrive[0] = 0;
        if (pinFrames != null)
            for (int k = 1; k < n; k++)
                if (!double.IsNaN(pinFrames[k]) && (loop || k < n - 1))
                    arrive[k] = pinFrames[k];
        arrive[m - 1] = loop ? endF : endF - hold[n - 1];

        var anchors = Enumerable.Range(0, m).Where(k => !double.IsNaN(arrive[k])).ToList();
        for (int q = 0; q < anchors.Count - 1; q++)
        {
            int a = anchors[q], b = anchors[q + 1], segs = b - a;
            double tm = arrive[b] - arrive[a] - Enumerable.Range(a, segs).Sum(k => hold[k]);
            var delta = new double[segs];
            var ends = new int[segs];
            for (int i = 0; i < segs; i++)
            {
                delta[i] = Math.Max(0, karc[a + i + 1] - karc[a + i]);
                ends[i] = (Out(a + i) ? 1 : 0) + (In(a + i + 1) ? 1 : 0);
            }
            double sumD = delta.Sum();
            if (tm < -1e-6 || (tm <= 1e-6 && sumD > 1e-12))
                throw new CliException($"keys {a + 1}..{b % n + 1}: the holds leave no time to move between them.");

            var r = new double[segs];
            var t = new double[segs];
            double v = 0;
            if (sumD <= 1e-12)
            {
                for (int i = 0; i < segs; i++)
                    t[i] = tm / segs;
            }
            else
            {
                int sumE = ends.Sum();
                double r0 = sumE > 0 ? Math.Min(easeFrames, tm / sumE) : 0;
                for (int i = 0; i < segs; i++)
                    r[i] = ends[i] > 0 ? r0 : 0;
                for (int it = 0; it < 50; it++)
                {
                    double denom = tm;
                    for (int i = 0; i < segs; i++)
                        denom -= ends[i] * r[i] / 2;
                    v = sumD / denom;
                    bool changed = false;
                    for (int i = 0; i < segs; i++)
                    {
                        // a stretch too short for its ramps becomes all ramp (peaks at the cruise speed)
                        double cap = ends[i] > 0 ? 2 * delta[i] / (ends[i] * v) : 0;
                        if (r[i] > cap + 1e-12)
                        {
                            r[i] = cap;
                            changed = true;
                        }
                    }
                    if (!changed)
                        break;
                }
                for (int i = 0; i < segs; i++)
                    t[i] = delta[i] / v + ends[i] * r[i] / 2;
            }

            double f = arrive[a];
            for (int i = 0; i < segs; i++)
            {
                int k = a + i;
                arrive[k] = f;
                if (hold[k] > 0)
                {
                    _pieces.Add(new Piece(f, hold[k], karc[k], 0, 0, 0, 0));
                    f += hold[k];
                }
                _pieces.Add(new Piece(f, t[i], karc[k], delta[i], v, Out(k) ? r[i] : 0, In(k + 1) ? r[i] : 0));
                f += t[i];
            }
        }
        if (!loop && hold[n - 1] > 0)
            _pieces.Add(new Piece(arrive[n - 1], hold[n - 1], karc[n - 1], 0, 0, 0, 0));

        Arrive = arrive.Take(n).ToArray();
        Depart = Arrive.Select((f, k) => f + hold[k]).ToArray();
    }

    /// <summary>Arc position at frame position f.</summary>
    public double ArcAt(double f)
    {
        for (int p = _pieces.Count - 1; p >= 0; p--)
            if (f >= _pieces[p].F0)
                return Eval(_pieces[p], f - _pieces[p].F0);
        return 0;
    }

    private static double Eval(Piece p, double tau)
    {
        if (p.T <= 0 || p.V <= 0)
            return p.T <= 0 ? p.Arc0 + p.Delta : p.Arc0;
        tau = Math.Clamp(tau, 0, p.T);
        double x;
        if (tau < p.Rs)
            x = p.V * p.Rs * Ramp(tau / p.Rs);
        else if (tau > p.T - p.Re)
            x = p.Delta - p.V * p.Re * Ramp((p.T - tau) / p.Re);
        else
            x = p.V * p.Rs / 2 + p.V * (tau - p.Rs);
        return p.Arc0 + Math.Clamp(x, 0, p.Delta);
    }

    /// <summary>Distance covered while the speed rises along a smoothstep: integral of 3u^2 - 2u^3.</summary>
    private static double Ramp(double u) => u * u * u - u * u * u * u / 2;
}
