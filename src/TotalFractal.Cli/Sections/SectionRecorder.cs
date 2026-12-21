using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace TotalFractal.Cli.Sections;

// A plot can change coordinates, lags, camera or color without repeating the
// integration. Round only the final plotting coordinates, never the solver.
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal readonly record struct Hit(double Time, float X, float Y, float Z, float U, float V, float W, int Orbit)
{
    public Hit(double time, State p, int id) : this(time, (float)p.Q.X, (float)p.Q.Y, (float)p.Q.Z,
        (float)p.V.X, (float)p.V.Y, (float)p.V.Z, id)
    { }
    public double Speed => Math.Sqrt((double)U * U + (double)V * V + (double)W * W);
}

internal sealed class SectionRecorder(SectionRecipe recipe, int workers)
{
    private sealed class Flight(int count)
    {
        public readonly List<Hit>[] Events = Enumerable.Range(0, count).Select(_ => new List<Hit>()).ToArray();
        public double Clearance = double.MaxValue;
        public double Error;
        public bool Encounter;
        public bool Complete;
    }

    private readonly bool plane = recipe.Plane;
    private readonly bool tilted = recipe.Peak;
    private readonly bool rising = recipe.Plane ? recipe.Direction != "down" :
        recipe.Event.EndsWith("-min", StringComparison.Ordinal) || recipe.Event == "periapsis";
    private readonly bool falling = recipe.Plane ? recipe.Direction != "up" :
        recipe.Event.EndsWith("-max", StringComparison.Ordinal) || recipe.Event == "apoapsis";

    public double Cut(FrameState f) => tilted ? f.Slope : f.Level;

    public Hit[][] Record(Gravity field, FrameState frame, double[] cuts)
    {
        // Flights run in parallel, then merge in launch order for reproducibility.
        var flights = new Flight[recipe.Orbits];
        int retries = 0;
        var options = new ParallelOptions { MaxDegreeOfParallelism = workers };
        Parallel.For(0, flights.Length, options, i =>
        {
            flights[i] = Integrate(field, frame, recipe.Seed + i, cuts);
            // Discard the entire unsafe flight. At the same energy, try another
            // generated start or a heading near the original fan direction.
            int bins = recipe.Launch == "corners" ? recipe.Orbits / 4 : recipe.Orbits;
            for (int attempt = 1; !flights[i].Complete && attempt <= recipe.Retries; attempt++)
            {
                int id = recipe.Seed + i;
                var alternate = frame;
                if (recipe.Fan == 0) id += attempt * recipe.Orbits;
                else
                {
                    double offset = ((attempt * .618033988749895) % 1 - .5) * recipe.Fan / bins;
                    alternate = frame with { LaunchYaw = frame.LaunchYaw + offset };
                }
                flights[i] = Integrate(field, alternate, id, cuts);
                Interlocked.Increment(ref retries);
            }
        });
        var complete = flights.Where(x => x.Complete).ToArray();
        int near = flights.Count(x => x.Encounter);
        if (complete.Length == 0)
            throw new CliException($"No complete orbit. Close approaches {near}, numerical failures {flights.Length - near}.");
        var result = new Hit[cuts.Length][];
        for (int i = 0; i < cuts.Length; i++)
        {
            result[i] = new Hit[complete.Sum(x => x.Events[i].Count)];
            int offset = 0;
            foreach (var flight in complete)
            {
                flight.Events[i].CopyTo(result[i], offset);
                offset += flight.Events[i].Count;
            }
        }
        Console.WriteLine($"C={frame.Jacobi:G9} | completed {complete.Length}/{flights.Length}, close {near}, failed {flights.Length - near - complete.Length} | " +
            $"clearance >= {complete.Min(x => x.Clearance):G5}, peak |dC| {complete.Max(x => x.Error):G5} | {result.Sum(a => (long)a.Length)} hits on {cuts.Length} cut(s)" +
            (retries == 0 ? "" : $" | {retries} retries"));
        return result;
    }

    private double Axis(Vec p) => recipe.Event switch { "x" => p.X, "y" => p.Y, _ => p.Z };

    // The signal is A - cut * B. For an inclined turning point use
    // dx + tan(heading) dy = 0. For a plane use coordinate - level = 0.
    private (double A, double B) Signal(Gravity g, State p) => recipe.Event switch
    {
        "x" or "y" or "z" => (Axis(p.Q), 1),
        "x-max" or "x-min" => (p.V.X, -p.V.Y),
        "y-max" or "y-min" => (p.V.Y, 0),
        "z-max" or "z-min" => (p.V.Z, 0),
        "radius-min" or "radius-max" => (Vec.Dot(p.Q, p.V), 0),
        "periapsis" or "apoapsis" => (Vec.Dot(p.Q - g.Bodies[0].Q, p.V), 0),
        _ => (Vec.Dot(p.V, g.Acceleration(p)), 0)
    };

    private Flight Integrate(Gravity g, FrameState frame, int id, double[] cuts)
    {
        var log = new Flight(cuts.Length);
        State s = g.Launch(recipe, id, frame);
        double jacobi = frame.Jacobi;
        var solver = new Taylor(g);
        double t = 0;

        void Scan(double start, State left, double end, State right)
        {
            var a = Signal(g, left);
            var b = Signal(g, right);
            int first = 0, last = cuts.Length - 1;
            // Each sample interval only touches a small subset of a moving
            // plane sweep. If B changes sign we must check all orientations.
            if (last > 0 && a.B * b.B > 0)
            {
                double x = a.A / a.B, y = b.A / b.B;
                double min = Math.Min(x, y), max = Math.Max(x, y);
                if (min > cuts[last] || max < cuts[0]) return;
                first = Array.BinarySearch(cuts, min);
                if (first < 0) first = ~first;
                last = Array.BinarySearch(cuts, max);
                if (last < 0) last = ~last - 1;
            }
            for (int i = first; i <= last; i++)
            {
                double value = cuts[i];
                double f0 = a.A - value * a.B, f1 = b.A - value * b.B;
                bool up = f0 < 0 && f1 >= 0;
                if (!(rising && up) && !(falling && f0 > 0 && f1 <= 0)) continue;
                double lo = start, hi = end;
                double at = lo + (hi - lo) * (f0 / (f0 - f1));
                State hit = solver.At(at);
                for (int j = 0; j < 44; j++)
                {
                    var pair = Signal(g, hit);
                    double f = pair.A - value * pair.B;
                    if (f == 0 || hi - lo < 2e-12 * (end - start)) break;
                    if ((f < 0) == up) lo = at; else hi = at;
                    // Safeguarded Newton for the moving families. For a
                    // general extremum the polynomial bracket alone suffices.
                    double next = double.NaN;
                    if (j < 6 && (plane || tilted))
                    {
                        if (Math.Abs(f) < 2e-14) break;
                        Vec d = plane ? hit.V : g.Acceleration(hit);
                        next = at - f / (plane ? Axis(d) : d.X + value * d.Y);
                    }
                    at = next > lo && next < hi ? next : (lo + hi) * .5;
                    hit = solver.At(at);
                }
                log.Error = Math.Max(log.Error, Math.Abs(g.Jacobi(hit) - jacobi));
                log.Events[i].Add(new Hit(t + at, hit, id));
            }
        }

        void HalfStep(double lo, State a, double hi, State b)
        {
            if (plane && Axis(a.V) * Axis(b.V) < 0)
            {
                // Both endpoints can be on the same side of the plane while
                // the trajectory crosses twice near a shallow turning point.
                double l = lo, h = hi;
                bool up = Axis(a.V) < 0;
                for (int j = 0; j < 36; j++)
                {
                    double m = .5 * (l + h);
                    if ((Axis(solver.At(m).V) < 0) == up) l = m; else h = m;
                }
                double turn = .5 * (l + h);
                State apex = solver.At(turn);
                Scan(lo, a, turn, apex);
                Scan(turn, apex, hi, b);
            }
            else Scan(lo, a, hi, b);
        }

        while (t < recipe.Time)
        {
            double h = solver.Step(s, recipe.Step, recipe.Time - t, out double d);
            log.Clearance = Math.Min(log.Clearance, d - solver.TravelBound(h));
            if (!(log.Clearance > recipe.Guard))
            {
                log.Encounter = true;
                return log;
            }
            State next = solver.At(h);
            log.Error = Math.Max(log.Error, Math.Abs(g.Jacobi(next) - jacobi));
            if (!(log.Error <= recipe.Tolerance && t + h > t &&
                 next.Q.X * next.Q.X + next.Q.Y * next.Q.Y < Gravity.Radius * Gravity.Radius &&
                 Math.Abs(next.Q.Z) < Gravity.Radius)) return log;
            State middle = solver.At(h / 2);
            HalfStep(0, s, h / 2, middle);
            HalfStep(h / 2, middle, h, next);
            if (!(log.Error <= recipe.Tolerance)) return log;
            s = next;
            t += h;
        }
        log.Complete = true;
        return log;
    }

    // Each cache entry describes one physical sample. Camera and exposure
    // controls never take part in the key.
    public Hit[] Fixed(Gravity field, FrameState f, string? directory)
    {
        if (directory == null) return Record(field, f, [Cut(f)])[0];
        var r = recipe;
        byte[] key = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            version = 1,
            retries = r.Retries == 0 ? (int?)null : r.Retries,
            r.System,
            r.Dimensions,
            f.Mu,
            f.Third,
            f.Jacobi,
            r.Time,
            r.Step,
            r.Guard,
            r.Tolerance,
            r.Seed,
            r.Orbits,
            r.Initial,
            r.Launch,
            r.Fan,
            f.LaunchYaw,
            f.LaunchPitch,
            r.Event,
            r.Direction,
            f.Level,
            f.Heading
        }));
        Directory.CreateDirectory(directory);
        string file = Path.Combine(directory, Convert.ToHexString(key) + ".hits");
        if (File.Exists(file))
        {
            using var input = File.OpenRead(file);
            using var reader = new BinaryReader(input);
            if (!reader.ReadBytes(key.Length).SequenceEqual(key))
                throw new CliException($"Invalid section cache header in {file}.");
            int count = reader.ReadInt32();
            if (count < 0 || input.Length - input.Position != (long)count * Marshal.SizeOf<Hit>())
                throw new CliException($"Invalid section cache length in {file}.");
            var hits = new Hit[count];
            input.ReadExactly(MemoryMarshal.AsBytes(hits.AsSpan()));
            Console.WriteLine($"reused {count} hits from {file}");
            return hits;
        }
        var result = Record(field, f, [Cut(f)])[0];
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = File.Create(temp))
            using (var writer = new BinaryWriter(output))
            {
                writer.Write(key);
                writer.Write(result.Length);
                writer.Write(MemoryMarshal.AsBytes(result.AsSpan()));
            }
            File.Move(temp, file, true);
        }
        finally { File.Delete(temp); }
        return result;
    }
}
