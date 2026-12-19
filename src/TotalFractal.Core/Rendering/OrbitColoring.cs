using TotalFractal.Model;

namespace TotalFractal.Rendering;

/// <summary>What colours the orbit view beyond its density. Values match colorBy in orbits.comp.</summary>
public enum OrbitColorBy
{
    /// <summary>The palette at the tone-mapped density (the plain orbit view).</summary>
    Density = 0,

    /// <summary>Step length |z' - z|: where the orbit crawls and where it races.</summary>
    Speed = 1,

    /// <summary>Step direction: the flow of the orbit around the attractor.</summary>
    Direction = 2,

    /// <summary>One-step expansion along the unstable direction (log |J v|): where the attractor folds and stretches.</summary>
    Stretch = 3,
}

/// <summary>
/// Colouring of the orbit view by a per-point attribute. Brightness still comes from the density; the
/// colour is the palette at the mean attribute of the points in each pixel. Speed and stretch are
/// equalised through <see cref="Table"/> (the attribute at 65 evenly spaced quantiles) so each part of
/// the palette covers an equal share of the points. A video computes the table once for the whole take
/// (<see cref="Calibrate"/> over states along the path), so colours do not pump from frame to frame.
/// </summary>
public sealed class OrbitColoring
{
    public const int TableSize = 65;

    public OrbitColorBy By { get; }

    /// <summary>Speed, stretch: raw attribute (natural log) at quantiles 0, 1/64, ..., 1. Null for density and direction.</summary>
    public float[]? Table { get; }

    /// <summary>Attribute values the table was computed from.</summary>
    public int Samples { get; }

    public OrbitColoring(OrbitColorBy by, float[]? table = null, int samples = 0)
    {
        if (by is OrbitColorBy.Speed or OrbitColorBy.Stretch && table is not { Length: TableSize })
            throw new ArgumentException($"{by} needs a {TableSize}-entry equalisation table.", nameof(table));
        By = by;
        Table = table;
        Samples = samples;
    }

    public bool Equalised => By is OrbitColorBy.Speed or OrbitColorBy.Stretch;

    /// <summary>
    /// The colouring for <paramref name="by"/>, with the equalisation table measured over
    /// <paramref name="states"/> (map + view): seeds iterated as the GPU does (transient, cycle test),
    /// attribute values of the plotted steps that land in the view. Cheap: a few thousand seeds per state
    /// on the CPU.
    /// </summary>
    public static OrbitColoring Calibrate(OrbitColorBy by, IReadOnlyList<(QuadraticMap map, OrbitView view)> states,
                                          double aspect, OrbitSampling s, int seedsPerState = 3000)
    {
        if (by is OrbitColorBy.Density or OrbitColorBy.Direction)
            return new OrbitColoring(by);
        var values = new List<float>(states.Count * seedsPerState * 50);
        var rng = new Random(unchecked((int)s.RngSeed));
        int plotted = Math.Min(s.Plotted, 200), cycleCheck = s.HideCycles ? 16 : 0;
        bool stretch = by == OrbitColorBy.Stretch;
        foreach (var (map, view) in states)
        {
            double[] a = map.ToArray().Select(v => (double)v).ToArray();
            var (x0, y0, x1, y1) = view.Rect(aspect);
            double sw = view.HalfHeight * aspect * s.Spread, sh = view.HalfHeight * s.Spread;
            double eps = 1e-4 * view.HalfHeight;
            for (int k = 0; k < seedsPerState; k++)
            {
                double x = view.Cx + (2 * rng.NextDouble() - 1) * sw, y = view.Cy + (2 * rng.NextDouble() - 1) * sh;
                double vx = 1, vy = 0;
                bool alive = true;
                for (int n = 0; n < s.Transient && alive; n++)
                    alive = Step(a, stretch, ref x, ref y, ref vx, ref vy, out _);
                double px = x, py = y;
                for (int n = 1; n <= cycleCheck && alive; n++)
                    alive = Step(a, stretch, ref x, ref y, ref vx, ref vy, out _) && Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py)) >= eps;
                for (int n = 0; n < plotted && alive; n++)
                {
                    alive = Step(a, stretch, ref x, ref y, ref vx, ref vy, out double len);
                    if (alive && x >= x0 && x < x1 && y >= y0 && y < y1)
                        values.Add((float)Math.Log(Math.Max(len, 1e-30)));
                }
            }
        }

        var table = new float[TableSize];
        if (values.Count < TableSize)
        {
            for (int i = 0; i < TableSize; i++)
                table[i] = -8f + 10f * i / (TableSize - 1); // nothing to measure: a plain log ramp
            return new OrbitColoring(by, table, values.Count);
        }
        values.Sort();
        for (int i = 0; i < TableSize; i++)
            table[i] = values[(int)Math.Round((double)i / (TableSize - 1) * (values.Count - 1))];
        return new OrbitColoring(by, table, values.Count);
    }

    /// <summary>
    /// One map step as orbits.comp takes it. <paramref name="len"/> is the attribute's raw length: the step
    /// length, or with <paramref name="stretch"/> |J v| for the tangent v carried through the Jacobian.
    /// Returns false when the orbit escapes.
    /// </summary>
    private static bool Step(double[] a, bool stretch, ref double x, ref double y, ref double vx, ref double vy, out double len)
    {
        len = 0;
        if (stretch)
        {
            double jx = (a[1] + 2 * a[3] * x + a[4] * y) * vx + (a[2] + a[4] * x + 2 * a[5] * y) * vy;
            double jy = (a[7] + 2 * a[9] * x + a[10] * y) * vx + (a[8] + a[10] * x + 2 * a[11] * y) * vy;
            len = Math.Sqrt(jx * jx + jy * jy);
            (vx, vy) = len > 1e-30 ? (jx / len, jy / len) : (0.6, 0.8);
        }
        double nx = a[0] + a[1] * x + a[2] * y + a[3] * x * x + a[4] * x * y + a[5] * y * y;
        double ny = a[6] + a[7] * x + a[8] * y + a[9] * x * x + a[10] * x * y + a[11] * y * y;
        if (!stretch)
            len = Math.Sqrt((nx - x) * (nx - x) + (ny - y) * (ny - y));
        x = nx;
        y = ny;
        return x * x + y * y < 1e8;
    }
}
