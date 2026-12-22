namespace TotalFractal.Cli.Sections;

// Circular binary, equilateral Lagrange triangle or square, viewed in the frame
// turning with the primaries. Total GM = angular speed = 1.
readonly record struct Vec(double X, double Y, double Z)
{
    public double Norm2 => X * X + Y * Y + Z * Z;
    public static double Dot(Vec a, Vec b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static Vec operator +(Vec a, Vec b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec operator -(Vec a, Vec b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec operator *(Vec a, double s) => new(a.X * s, a.Y * s, a.Z * s);
}
readonly record struct State(Vec Q, Vec V);
readonly record struct Body(double Mass, Vec Q);

sealed class Gravity
{
    public const double Radius = 1.2;
    public readonly Body[] Bodies;
    public Gravity(SectionRecipe recipe, double mu, double third)
    {
        if (recipe.System == "square")
        {
            // At a corner (a,a), the inward component is (1 + 1/sqrt(8))/(16 a²).
            // Choose a so this equals a, retaining the same time and GM units.
            double a = Math.Cbrt((1 + 1 / Math.Sqrt(8)) / 16);
            Bodies = [new(.25, new(-a, -a, 0)), new(.25, new(a, -a, 0)), new(.25, new(a, a, 0)), new(.25, new(-a, a, 0))];
            return;
        }
        if (!(mu > 0 && third >= 0 && mu + third < 1)) throw new CliException("Invalid primary masses.");
        Vec centre = new(mu + .5 * third, Math.Sqrt(.75) * third, 0);
        Bodies = [new(1 - mu - third, default(Vec) - centre), new(mu, new Vec(1, 0, 0) - centre)];
        if (third > 0) Bodies = [.. Bodies, new(third, new Vec(.5, Math.Sqrt(.75), 0) - centre)];
    }

    public State Launch(SectionRecipe r, int id, FrameState f)
    {
        // A fan shares one starting point and Jacobi constant. Sample bin centers
        // so a full 360 degree fan never duplicates its first direction.
        State s = Start(r, r.Fan > 0 ? r.Seed : id, f);
        int bin = id - r.Seed, count = r.Orbits;
        if (r.Launch == "corners")
        {
            // Quarter turns preserve the square potential. Rotate *initial*
            // positions and velocities, then integrate every flight separately.
            static Vec Turn(Vec p) => new(-p.Y, p.X, p.Z);
            for (int i = 0; i < bin % 4; i++) s = new(Turn(s.Q), Turn(s.V));
            bin /= 4;
            count /= 4;
        }
        double yaw = f.LaunchYaw + r.Fan * ((bin + .5) / count - .5);
        if (yaw == 0 && f.LaunchPitch == 0) return s;
        double horizontal = Math.Sqrt(s.V.X * s.V.X + s.V.Y * s.V.Y);
        double angle = Math.Atan2(s.V.Y, s.V.X) + yaw * Math.PI / 180;
        double tilt = Math.Atan2(s.V.Z, horizontal) + f.LaunchPitch * Math.PI / 180;
        double speed = Math.Sqrt(s.V.Norm2), planar = speed * Math.Cos(tilt);
        return new(s.Q, new(planar * Math.Cos(angle), planar * Math.Sin(angle), speed * Math.Sin(tilt)));
    }

    private State Start(SectionRecipe r, int id, FrameState frame)
    {
        double jacobi = frame.Jacobi;
        if (frame.Initial is { } p)
        {
            Vec q = new(p[0], p[1], p[2]), v = new(p[3], p[4], p[5]);
            double available = TwicePotential(q) - jacobi;
            if (!(available > 0 && double.IsFinite(available) && v.Norm2 > 0 && double.IsFinite(v.Norm2)))
                throw new CliException("Initial position is forbidden or velocity direction is zero.");
            return new(q, v * Math.Sqrt(available / v.Norm2));
        }
        // Keep the section prototype's launch sequence, including the arithmetic order.
        static double Frac(double x) => x - Math.Floor(x);
        for (int k = 0; k < 2000; k++)
        {
            int i = id + k * 100003;
            double x = 1.69 * (Frac(i * .618033988749895) - .5);
            double z = r.Dimensions == 2 ? 0 : .42 * (Frac(i * .754877666246693) - .5);
            double y = r.Launch == "volume" ? 1.69 * (Frac(i * .569840290998053) - .5) : 0;
            Vec q = new(x, y, z);
            if (Bodies.Any(b => (q - b.Q).Norm2 < .0064)) continue;
            double v2 = TwicePotential(q) - jacobi;
            if (v2 < .0001) continue;
            double angle = Math.Tau * Frac(i * .414213562373095);
            double tilt = r.Dimensions == 2 ? 0 : 1.84 * (Frac(i * .302775637731995) - .5);
            double speed = Math.Sqrt(v2 * (1 - tilt * tilt));
            return new(q, new(speed * Math.Cos(angle), speed * Math.Sin(angle), tilt * Math.Sqrt(v2)));
        }
        throw new CliException("No valid launch found at this Jacobi constant.");
    }

    public double TwicePotential(Vec q)
    {
        double f = q.X * q.X + q.Y * q.Y;
        foreach (var b in Bodies) f += 2 * b.Mass / Math.Sqrt((q - b.Q).Norm2);
        return f;
    }
    public double Jacobi(State s) => TwicePotential(s.Q) - s.V.Norm2;
    public Vec Acceleration(State s)
    {
        Vec a = new(s.Q.X + 2 * s.V.Y, s.Q.Y - 2 * s.V.X, 0);
        foreach (var b in Bodies)
        {
            Vec r = s.Q - b.Q;
            a -= r * (b.Mass / (r.Norm2 * Math.Sqrt(r.Norm2)));
        }
        return a;
    }

    // Cover the entire cylinder with angular patches. On the wall each
    // distance is >= its midpoint distance at z=0 minus the half arc length.
    // On either lid every mass is at distance >= Radius.
    public double BoundaryUpperBound()
    {
        const int n = 32768;
        double max = Radius * Radius + 2 / Radius;
        for (int i = 0; i < n; i++)
        {
            double a = Math.Tau * i / n;
            Vec q = new(Radius * Math.Cos(a), Radius * Math.Sin(a), 0);
            double f = Radius * Radius;
            foreach (var b in Bodies)
                f += 2 * b.Mass / (Math.Sqrt((q - b.Q).Norm2) - Radius * Math.PI / n);
            max = Math.Max(max, f);
        }
        return max;
    }
}

// Adaptive Taylor integration in physical time. A step is also the dense
// polynomial used to locate all events on the same numerical orbit.
sealed class Taylor(Gravity field)
{
    const int Order = 18;
    readonly Vec[] a = new Vec[Order + 1];
    readonly double[] total = new double[Order];
    readonly double[] square = new double[4 * Order], force = new double[4 * Order];
    public State At(double h)
    {
        Vec q = a[Order], v = default;
        for (int i = Order - 1; i >= 0; i--)
        {
            v = v * h + q;
            q = q * h + a[i];
        }
        return new(q, v);
    }

    public double TravelBound(double h)
    {
        double b = 0;
        for (int i = Order; i > 0; i--) b = (b + Math.Sqrt(a[i].Norm2)) * h;
        return b;
    }

    public double Step(State s, double safety, double remaining, out double closest)
    {
        a[0] = s.Q; a[1] = s.V;
        double min2 = double.MaxValue, scale2 = 1;
        var bodies = field.Bodies;
        for (int j = 0; j < bodies.Length; j++)
        {
            double d2 = (s.Q - bodies[j].Q).Norm2;
            min2 = Math.Min(min2, d2);
            scale2 = Math.Min(scale2, d2 * Math.Sqrt(d2) / bodies[j].Mass);
        }
        closest = Math.Sqrt(min2);
        double h = Math.Min(remaining, safety * Math.Sqrt(Math.Min(scale2, min2 / (1e-30 + s.V.Norm2))));
        for (int k = 0; k < Order - 1; k++)
        {
            // Coefficients of |q|^2, then of |q-centre|^2 for each primary.
            double q2 = 0;
            for (int i = 1; i < k; i++) q2 += Vec.Dot(a[i], a[k - i]);
            double sum = 0, cx = 0, cy = 0;
            for (int j = 0; j < bodies.Length; j++)
            {
                var b = bodies[j];
                int start = j * Order;
                Vec r = s.Q - b.Q;
                double f;
                if (k == 0)
                {
                    square[start] = r.Norm2;
                    f = b.Mass / (r.Norm2 * Math.Sqrt(r.Norm2));
                }
                else
                {
                    square[start + k] = q2 + 2 * Vec.Dot(r, a[k]);
                    // w = |r|^2, f = mass*w^(-3/2).  w f' = -3/2 f w'.
                    double c = 0;
                    for (int i = 1; i <= k; i++)
                        c += (k + .5 * i) * square[start + i] * force[start + k - i];
                    f = -c / (k * square[start]);
                }
                force[start + k] = f;
                sum += f; cx += f * b.Q.X; cy += f * b.Q.Y;
            }
            total[k] = sum;
            Vec g = new(cx + a[k].X + 2 * (k + 1) * a[k + 1].Y, cy + a[k].Y - 2 * (k + 1) * a[k + 1].X, 0);
            for (int i = 0; i <= k; i++) g -= a[i] * total[k - i];
            a[k + 2] = g * (1.0 / ((k + 1) * (k + 2)));
        }
        return h;
    }
}
