namespace TotalFractal.Cli.Billiards;

/// <summary>Reproducible launches in boundary coordinate and signed tangential speed.
/// The table maps the coordinate to its wall chart. Stretched stadium caps retain
/// their circular angle parameter, so equal chart steps can span unequal arcs.</summary>
internal readonly struct SurfaceSampler
{
    private enum Pattern { R2, Random, Stratified }
    private readonly Pattern pattern;
    private readonly uint seed;
    private readonly int cells, columns, extra, cutoff, step;
    private readonly double jitter;

    public SurfaceSampler(string name, int seed, int count, int cells, double jitterScale = .94)
    {
        pattern = name switch
        {
            "r2" => Pattern.R2,
            "random" => Pattern.Random,
            "stratified" => Pattern.Stratified,
            _ => throw new ArgumentException("Unsupported surface sampling pattern.")
        };
        this.seed = unchecked((uint)seed * 0x9e3779b9u);
        jitter = jitterScale / Math.Ceiling(Math.Sqrt(count));
        this.cells = cells;
        int rows = Math.Max(1, (int)Math.Sqrt(cells / 2.0));
        columns = cells / rows;
        extra = cells % rows;
        cutoff = extra * (columns + 1);
        // Keep the first pass fixed during a point-count ramp. Visit cells in
        // dispersed order on additional passes, including a partial final pass.
        step = Math.Max(1, (int)(cells * .6180339887498949));
        while (Gcd(step, cells) != 1) step++;
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return a;
    }

    public (double S, double P) Launch(int i)
    {
        uint key = unchecked(2 * (uint)i + seed);
        if (pattern == Pattern.R2)
        {
            double s = i * .7548776662466927 + Noise(key) * jitter;
            double v = i * .5698402909980532 + Noise(key + 1) * jitter;
            return (s, 2 * (v - Math.Floor(v)) - 1);
        }

        // Derive both offsets from the sample index alone, never the frame or worker.
        double x = Uniform(key), y = Uniform(key + 1);
        if (pattern == Pattern.Random) return (x, 2 * y - 1);

        // A row with one more column also gets proportionally more height,
        // keeping every stratum at exactly 1/cells, even for prime counts.
        int cell = i < cells ? i : (int)((long)(i - cells) * step % cells);
        int row = cell < cutoff ? cell / (columns + 1) : extra + (cell - cutoff) / columns;
        int begin = row * columns + Math.Min(row, extra);
        int size = row < extra ? columns + 1 : columns;
        return ((cell - begin + x) / size, 2 * ((begin + y * size) / cells) - 1);
    }

    private static double Uniform(uint r)
    {
        r ^= r >> 16;
        r *= 0x7feb352du;
        r ^= r >> 15;
        r *= 0x846ca68bu;
        r ^= r >> 16;
        return (r + .5) / 4294967296.0;
    }

    private static double Noise(uint r)
    {
        r ^= r >> 17;
        r *= 0xed5ad4bb;
        r ^= r >> 11;
        r *= 0xac4c1b51;
        r ^= r >> 15;
        return (r + .5) / 4294967296.0 - .5;
    }
}
