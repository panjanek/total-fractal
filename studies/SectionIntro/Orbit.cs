using V = OpenTK.Mathematics.Vector3;
using TotalFractal.Cli.Sections;

// A cut is a square in world space with local axes U,V. N points to the
// viewer in the final shot. The drawing and the root finder share this basis.
sealed class Study(int id, string name, State launch, double tilt, double azimuth,
    double level, float halfWidth, float radius, double period, double[] clock)
{
    public readonly int Id = id;
    public readonly string Name = name;
    public readonly State Start = launch;
    public readonly float Half = halfWidth, Radius = radius;
    public readonly double Period = period;
    public readonly Vec Normal = new(Math.Sin(azimuth) * Math.Sin(tilt), -Math.Cos(azimuth) * Math.Sin(tilt), Math.Cos(tilt));
    public double Distance(Vec q) => Vec.Dot(q, Normal) - level;
    public readonly V U = new((float)Math.Cos(azimuth), (float)Math.Sin(azimuth), 0);
    public V N => Point(Normal);
    public V Up => V.Cross(N, U);
    public V Center => N * (float)level + (Id == 3 ? new V(.5f, -(float)Math.Sqrt(1.0 / 12), 0) : V.Zero);
    public static V Point(Vec q) => new((float)q.X, (float)q.Y, (float)q.Z);
    public bool Opening { get; private init; }
    const double OpeningDuration = 43;
    public double Duration => Opening ? OpeningDuration : 36;
    // Let the camera keep moving while the tracer slows down at the first hit.
    // By the start of the turn, the original camera choreography is back in sync.
    public float SceneTime(double seconds)
    {
        float t = (float)seconds;
        return Opening ? t - 3 * Ease.Ramp(0, 16, t) : t;
    }
    // Seconds on screen -> physical time. Interpolate with a monotone Hermite
    // curve. Running the movie faster never changes the orbit or step size.
    private static readonly double[] PreviewSeconds = [0, 5, 9, 13, 16, 19, 22, 25, 28, 31, 34, 35.6];
    private static readonly double[] OpeningSeconds = [0, 4.5, 6.4, 7.6, 8.8, 10.15, 13, 16, 19, 22, 25, 28, 31, 34, 37, OpeningDuration];
    public double Time(double t)
    {
        var seconds = Opening ? OpeningSeconds : PreviewSeconds;
        if (t <= 0) return clock[0];
        if (t >= seconds[^1]) return clock[^1];
        // Keep the camera moving during a short slow-motion beat at the first contact.
        if (Id == 3)
        {
            double near = t - 4.732;
            t -= .86 * near * Math.Exp(-near * near / .65);
        }
        int i = 0;
        while (t > seconds[i + 1]) i++;
        double Slope(int j) => (clock[j + 1] - clock[j]) / (seconds[j + 1] - seconds[j]);
        double Deriv(int j) => j == 0 ? Slope(0) : j == clock.Length - 1 ? 0 :
            2 / (1 / Slope(j - 1) + 1 / Slope(j));
        double span = seconds[i + 1] - seconds[i], u = (t - seconds[i]) / span;
        return clock[i] + u * u * (3 - 2 * u) * (clock[i + 1] - clock[i]) +
            span * u * (1 - u) * ((1 - u) * Deriv(i) - u * Deriv(i + 1));
    }

    public static Study Choose(int id, bool opening = false)
    {
        const double deg = Math.PI / 180;
        // Retrograde initial velocity in the rotating frame.
        State Outer(double inclination) => new(new Vec(1.3, 0, 0),
            new Vec(0, -1.3 - 1.04 * Math.Cos(inclination) / Math.Sqrt(1.3), 1.04 * Math.Sin(inclination) / Math.Sqrt(1.3)));
        var field = Orbit.Field;
        var recipe = new SectionRecipe { System = "triangle", Dimensions = 3, Jacobi = 3.37 };
        double[] pairedClock = [15.55, 17.12, 19.5, 25, 37, 77, 230, 880, 4900, 23000, 81400, 103000];
        if (opening)
        {
            if (id != 2) throw new ArgumentException("The opening is composed for The Gate (2).");
            pairedClock = [15.55, 16.32, 16.69, 16.78, 16.891, 17.42, 19.5, 25, 40, 120, 520, 2300, 8500, 25800, 70000, 103000];
        }
        return id switch
        {
            1 => new(1, "01-halo", Outer(.67), 18 * deg, 0, .33, 1.475f, .164f, 4,
                [27.85, 29.9, 32.2, 37.8, 50, 94, 260, 980, 5100, 24100, 76400, 94000]),
            2 => new(2, opening ? "the-gate-opening" : "02-the-gate", Outer(.22), 90 * deg, 30 * deg, 1.076, .953f, .157f, 3.45,
                pairedClock) { Opening = opening },
            3 => new(3, "03-double-thread", field.Launch(recipe, 320, recipe.At(0)), 0, 0, .142, .344f, .081f, 1.55,
                [1.01, 1.81, 2.52, 4.27, 8.4, 19.8, 67, 280, 1300, 5200, 17600, 22600]),
            4 => new(4, "04-crescent", Outer(.22), 20 * deg, 0, .4, 1.475f, .157f, 3.45,
                pairedClock),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
    }
}

readonly record struct Mark(double At, V P, float Speed);
sealed class Orbit
{
    internal static readonly Gravity Field = new(new SectionRecipe { System = "triangle", Dimensions = 3 }, 1d / 3, 1d / 3);
    public readonly List<Mark> Hits = new();
    readonly List<V> path = new();
    readonly double step;
    public double Start { get; }
    public Orbit(Study study, double safety = .16)
    {
        var t0 = Start = study.Time(0);
        step = study.Period / 1500;
        State s = study.Start;
        var solver = new Taylor(Field);
        double initial = Field.Jacobi(s), error = 0, closest = double.PositiveInfinity;
        double end = study.Time(study.Duration), traceEnd = study.Time(study.Opening ? 27 : 24);
        double t = 0;
        void Crossing(double a, State sa, double b, State sb)
        {
            double left = study.Distance(sa.Q), right = study.Distance(sb.Q);
            if (!((left < 0 && right >= 0) || (left > 0 && right <= 0))) return;
            for (int j = 0; j < 39; j++)
            {
                double m = (a + b) * .5;
                if ((study.Distance(solver.At(m).Q) < 0) == (left < 0)) a = m; else b = m;
            }
            double h = (a + b) * .5;
            if (t + h < t0) return;
            var at = solver.At(h);
            var p = Study.Point(at.Q);
            if (Math.Abs(V.Dot(p - study.Center, study.U)) > study.Half ||
                Math.Abs(V.Dot(p - study.Center, study.Up)) > study.Half)
                throw new InvalidOperationException("The section square misses a crossing.");
            Hits.Add(new(t + h, p, (float)Vec.Dot(at.V, study.Normal)));
        }
        void Find(double a, State sa, double b, State sb)
        {
            // A grazing pass can enter and leave the plane in one step.
            double da = Vec.Dot(sa.V, study.Normal), db = Vec.Dot(sb.V, study.Normal);
            if (da * db < 0)
            {
                double lo = a, hi = b;
                for (int j = 0; j < 35; j++)
                {
                    double m = .5 * (lo + hi);
                    if (Vec.Dot(solver.At(m).V, study.Normal) * da > 0) lo = m; else hi = m;
                }
                var apex = solver.At(lo);
                Crossing(a, sa, lo, apex); Crossing(lo, apex, b, sb);
            }
            else Crossing(a, sa, b, sb);
        }
        while (t < end)
        {
            double h = solver.Step(s, safety, end - t, out double d);
            closest = Math.Min(closest, d - solver.TravelBound(h));
            if (closest <= study.Radius || s.Q.Norm2 > 16 || !(h > 0))
                throw new InvalidOperationException($"Unsafe orbit at {t:F3}, clearance {closest:F4}.");
            State m = solver.At(.5 * h), next = solver.At(h);
            Find(0, s, .5 * h, m); Find(.5 * h, m, h, next);
            while (t0 + path.Count * step <= Math.Min(traceEnd, t + h))
                path.Add(Study.Point(solver.At(t0 + path.Count * step - t).Q));
            t += h;
            s = next;
            error = Math.Max(error, Math.Abs(Field.Jacobi(s) - initial));
            if (!(error < 1e-6)) throw new InvalidOperationException($"Jacobi drift {error} at {t}");
        }
        Console.WriteLine($"{study.Name} | {Hits.Count} crossings | Jacobi {initial:G9}, max drift {error:G3} | clearance ≥ {closest:F4}");
    }

    public V At(double t)
    {
        double f = Math.Clamp((t - Start) / step, 0, path.Count - 1);
        int i = Math.Min(path.Count - 2, (int)f);
        return V.Lerp(path[i], path[i + 1], (float)(f - i));
    }
}
