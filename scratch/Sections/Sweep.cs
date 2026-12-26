using System.Runtime.InteropServices;

// A family of parallel sections through the same orbit. Each record is
// interpolated from the integrator polynomial, never from adjacent frames.
sealed class Sweep(int axis, int count, double low, double high)
{
    readonly List<Sample>[] slices = Enumerable.Range(0, count).Select(_ => new List<Sample>()).ToArray();
    double Coord(Vec q) => axis switch { 1 => q.X, 2 => q.Y, _ => q.Z };

    public double Add(Taylor solver, double a, State start, double b, State end,
                      Gravity field, double jacobi)
    {
        double x0 = Coord(start.Q), x1 = Coord(end.Q);
        double error = 0;
        if (x0 == x1 || Math.Min(x0, x1) > high || Math.Max(x0, x1) < low) return error;
        double scale = (count - 1) / (high - low);
        int first = Math.Max(0, (int)Math.Floor((Math.Min(x0, x1) - low) * scale));
        int last = Math.Min(count - 1, (int)Math.Ceiling((Math.Max(x0, x1) - low) * scale));
        bool up = x1 > x0;
        for (int i = first; i <= last; i++)
        {
            double x = low + (high - low) * i / (count - 1);
            if (up ? x <= x0 || x > x1 : x >= x0 || x < x1) continue;
            double lo = a, hi = b, s = a + (b - a) * ((x - x0) / (x1 - x0));
            State hit = solver.At(s);
            for (int j = 0; j < 40; j++)
            {
                double offset = Coord(hit.Q) - x;
                if (Math.Abs(offset) < 2e-14) break;
                if ((offset < 0) == up) lo = s; else hi = s;
                double trial = s - offset / Coord(hit.V);
                s = j < 7 && trial > lo && trial < hi ? trial : .5 * (lo + hi);
                hit = solver.At(s);
            }
            error = Math.Max(error, Math.Abs(field.Jacobi(hit) - jacobi));
            slices[i].Add(new Sample(hit));
        }
        return error;
    }

    public void Write(string name)
    {
        using var file = File.Create(name + ".cuts");
        var counts = slices.Select(s => s.Count).ToArray();
        file.Write(MemoryMarshal.AsBytes(counts.AsSpan()));
        foreach (var slice in slices)
            file.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(slice)));
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    readonly struct Sample(State s)
    {
        public readonly float X = (float)s.Q.X, Y = (float)s.Q.Y, Z = (float)s.Q.Z;
        public readonly float U = (float)s.V.X, V = (float)s.V.Y, W = (float)s.V.Z;
    }
}
