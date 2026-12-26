using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Globalization;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
if (args.Length % 2 != 0) throw new ArgumentException("Expected --option value pairs.");
var opt = new Dictionary<string, string>();
for (int i = 0; i < args.Length; i += 2) opt.Add(args[i], args[i + 1]);
string Get(string k, string fallback) => opt.Remove("--" + k, out var x) ? x : fallback;
double D(string k, double fallback) => double.Parse(Get(k, fallback.ToString()));
string output = Get("out", "runs/sections/test");
double third = D("third", 0), mu = D("mu", (1 - third) / 2), C = D("c", third == 0 ? 3.65 : 3.40);
int dim = (int)D("dim", 2), n = (int)D("n", 16);
double end = D("t", 200), safety = D("step", .13), guard = D("guard", .0001), tol = D("tol", 1e-6);
bool tangent = D("tangent", 0) > 0, save = D("save", 1) > 0;
int skip = (int)D("skip", 0), workers = (int)D("workers", Environment.ProcessorCount);
int planes = (int)D("planes", 0);
int axis = Get("axis", "x") switch { "x" => 1, "y" => 2, "z" => 3, _ => throw new ArgumentException("Use x, y or z.") };
double low = D("low", 0), high = D("high", .5);
var ids = Get("ids", "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
if (ids.Length == 0) ids = Enumerable.Range(skip + 1, n).ToArray();
if (planes != 0 && (planes < 2 || axis > dim || !(low < high) || ids.Length != 1 || !save))
    throw new ArgumentException("Sweep needs one --ids value, --save 1, --planes >= 2, --low < --high, and valid --axis.");
if (opt.Count > 0) throw new ArgumentException(string.Join(" ", opt.Keys));
if (ids.Length == 0 || workers <= 0 || ids.Distinct().Count() != ids.Length)
    throw new ArgumentException("Use a positive number of workers and unique launch IDs.");
if (dim is not (2 or 3) || !(safety > 0 && safety < .4 && guard >= 1e-7 && end > 0 && tol > 0))
    throw new ArgumentException("Check dimension, step, guard, time and tolerance.");
var gravity = new Gravity(mu, third);
double barrier = gravity.BoundaryUpperBound();
if (!(C > barrier + tol)) throw new ArgumentException($"C={C} does not give a closed outer barrier above {barrier}.");
Console.WriteLine($"{output} masses {1 - mu - third:G4},{mu:G4},{third:G4}, C={C} > {barrier:F6}, {ids.Length} launches for t={end}");
var watch = Stopwatch.StartNew();
var reports = new Report[ids.Length];
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using var file = save ? File.Create(output + ".bin") : null;

double Frac(double x) => x - Math.Floor(x);
State Launch(int id)
{
    // A repeatable set on the y=0 section. Reject forbidden points *before* integration.
    for (int k = 0; k < 2000; k++)
    {
        int i = id + k * 100003;
        double x = 1.69 * (Frac(i * .618033988749895) - .5);
        double z = dim == 2 ? 0 : .42 * (Frac(i * .754877666246693) - .5);
        Vec p = new(x, 0, z);
        if (gravity.Bodies.Any(b => (p - b.Q).Norm2 < .0064)) continue;
        double v2 = gravity.TwicePotential(p) - C;
        if (v2 < .0001) continue;
        double angle = Math.Tau * Frac(i * .414213562373095);
        double tilt = dim == 2 ? 0 : 1.84 * (Frac(i * .302775637731995) - .5);
        double r = Math.Sqrt(v2 * (1 - tilt * tilt));
        return new(p, new(r * Math.Cos(angle), r * Math.Sin(angle), tilt * Math.Sqrt(v2)));
    }
    throw new ArgumentException("No valid launch found.");
}

Parallel.For(0, ids.Length, new ParallelOptions { MaxDegreeOfParallelism = workers }, idx =>
{
    int id = ids[idx];
    var s = Launch(id);
    var log = reports[idx] = new Report { Id = id, Start = s };
    var solver = new Taylor(gravity);
    Sweep? sweep = planes == 0 ? null : new Sweep(axis, planes, low, high);
    var events = new List<Hit>();
    var signals = new double[12];
    var before = new double[12];
    var midSignals = new double[12];
    int last = 8 + gravity.Bodies.Length;
    double Signal(int code, State a) => code switch
    {
        1 => a.Q.X,
        2 => a.Q.Y,
        3 => a.Q.Z,
        4 => a.V.X,
        5 => a.V.Y,
        6 => a.V.Z,
        7 => Vec.Dot(a.V, gravity.Acceleration(a)),
        8 => Vec.Dot(a.Q, a.V),
        _ => Vec.Dot(a.Q - gravity.Bodies[code - 9].Q, a.V)
    };
    void Signals(State a, double[] values)
    {
        for (int i = 1; i <= last; i++) values[i] = Signal(i, a);
    }

    // Bracket per half step. For positions, split again at each detected
    // velocity zero. Even very shallow pairs of plane crossings then count.
    (double, State)? Find(double time, int code, double lo, double f0, double hi, double f1)
    {
        bool up = f0 < 0 && f1 >= 0;
        if (!up && !(f0 > 0 && f1 <= 0)) return null;
        if (code == 2 && up) log.Crossings++;
        if (!save && code != 5) return null;
        for (int j = 0; j < 36; j++)
        {
            double m = .5 * (lo + hi);
            if ((Signal(code, solver.At(m)) < 0) == up) lo = m; else hi = m;
        }
        double at = .5 * (lo + hi);
        var p = solver.At(at);
        log.MaxError = Math.Max(log.MaxError, Math.Abs(gravity.Jacobi(p) - C));
        if (save) events.Add(new Hit(time + at, p, up ? code : -code, id));
        return (at, p);
    }

    void Plane(double time, int code, double lo, State a, double hi, State b)
    {
        Find(time, code, lo, Signal(code, a), hi, Signal(code, b));
        if (sweep != null && code == axis)
            log.MaxError = Math.Max(log.MaxError, sweep.Add(solver, lo, a, hi, b, gravity, C));
    }

    void Segment(double time, double lo, State a, double[] fa, double hi, State b, double[] fb)
    {
        int first = events.Count;
        for (int i = 1; i <= dim; i++)
        {
            if (!save && i != 2) continue;
            var turn = Find(time, i + 3, lo, fa[i + 3], hi, fb[i + 3]);
            if (turn is (double at, State vertex))
            {
                Plane(time, i, lo, a, at, vertex);
                Plane(time, i, at, vertex, hi, b);
            }
            else Plane(time, i, lo, a, hi, b);
        }
        if (!save) return;
        for (int code = 7; code <= last; code++) Find(time, code, lo, fa[code], hi, fb[code]);
        for (int i = first + 1; i < events.Count; i++)
            for (int j = i; j > first && events[j].T < events[j - 1].T; j--)
                (events[j], events[j - 1]) = (events[j - 1], events[j]);
    }

    // Rotate the initial velocity infinitesimally within the Jacobi surface.
    // Only the variation is normalised. The orbit never reads it.
    var dv = new Vec(s.V.Y, -s.V.X, 0);
    State delta = new(default, dv * (1 / Math.Sqrt(dv.Norm2)));
    double growth = 0;
    double t = 0;
    Signals(s, before);
    while (t < end)
    {
        double h = solver.Step(s, safety, end - t, out double d);
        double lower = d - solver.TravelBound(h);
        log.MinDistance = Math.Min(log.MinDistance, lower);
        if (!(lower > guard))
        {
            log.Stop = "approach";
            break;
        }
        State next = solver.At(h);
        log.Steps++;
        double error = Math.Abs(gravity.Jacobi(next) - C);
        log.MaxError = Math.Max(log.MaxError, error);
        if (!(error <= tol && t + h > t && next.Q.X * next.Q.X + next.Q.Y * next.Q.Y < Gravity.Radius * Gravity.Radius &&
             Math.Abs(next.Q.Z) < Gravity.Radius))
        {
            log.Stop = "error";
            break;
        }
        Signals(next, signals);
        State middle = solver.At(h / 2);
        Signals(middle, midSignals);
        Segment(t, 0, s, before, h / 2, middle, midSignals);
        Segment(t, h / 2, middle, midSignals, h, next, signals);
        if (tangent)
        {
            State d1 = solver.Tangent(delta, h);
            double length = Math.Sqrt(d1.Q.Norm2 + d1.V.Norm2);
            growth += Math.Log(length);
            delta = new(d1.Q * (1 / length), d1.V * (1 / length));
        }
        (signals, before) = (before, signals);
        s = next; t += h;
    }
    log.Elapsed = t;
    log.FinalError = gravity.Jacobi(s) - C;
    if (tangent && t > 0) log.Exponent = growth / t;
    if (log.MaxError > tol) log.Stop = "error";
    if (log.Stop == "ok" && file != null)
    {
        log.Events = events.Count;
        sweep?.Write(output);
        lock (file) file.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(events)));
    }
});
var complete = reports.Where(x => x.Stop == "ok").ToArray();
File.WriteAllText(output + ".json", JsonSerializer.Serialize(new { mu, third, C, dim, end, safety, guard, tol, barrier, tangent, save, planes, axis, low, high, reports },
    new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"complete {complete.Length}/{ids.Length}, approaches {reports.Count(x => x.Stop == "approach")}, errors {reports.Count(x => x.Stop == "error")}, {reports.Sum(x => x.Steps):N0} steps, {watch.Elapsed.TotalSeconds:F2}s");
if (complete.Length > 0) Console.WriteLine($"accepted {complete.Sum(x => x.Events):N0} events, {complete.Sum(x => x.Crossings):N0} upward y hits, min r {complete.Min(x => x.MinDistance):G4}, peak |dC| {complete.Max(x => x.MaxError):E3}");
return complete.Length > 0 ? 0 : 2;

sealed class Report
{
    public int Id { get; set; }
    public State Start { get; set; }
    public string Stop { get; set; } = "ok";
    public double Elapsed { get; set; }
    public int Steps { get; set; }
    public int Crossings { get; set; }
    public int Events { get; set; }
    public double MaxError { get; set; }
    public double FinalError { get; set; }
    public double MinDistance { get; set; } = double.MaxValue;
    public double? Exponent { get; set; }
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
readonly struct Hit(double time, State a, int code, int id)
{
    public readonly double T = time;
    public readonly float X = (float)a.Q.X, Y = (float)a.Q.Y, Z = (float)a.Q.Z;
    public readonly float U = (float)a.V.X, V = (float)a.V.Y, W = (float)a.V.Z;
    public readonly int Code = code, Id = id;
}
