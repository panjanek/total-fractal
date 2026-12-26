// Circular binary or equilateral Lagrange triangle, viewed in the frame
// turning with the primaries. Total GM = separation = angular speed = 1.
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
    public Gravity(double mu, double third)
    {
        if (!(mu > 0 && third >= 0 && mu + third < 1)) throw new ArgumentException("Invalid masses");
        Vec centre = new(mu + .5 * third, Math.Sqrt(.75) * third, 0);
        Bodies = [new(1 - mu - third, default(Vec) - centre), new(mu, new Vec(1, 0, 0) - centre)];
        if (third > 0) Bodies = [.. Bodies, new(third, new Vec(.5, Math.Sqrt(.75), 0) - centre)];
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
    readonly double[] square = new double[3 * Order], force = new double[3 * Order];
    readonly Vec[] variation = new Vec[Order + 1];
    readonly double[] dSquare = new double[3 * Order], dForce = new double[3 * Order];

    // Linearised equations along the reference polynomial, at fixed physical
    // time. Differentiating the inverse-cube factor uses w df = -1.5 f dw.
    public State Tangent(State start, double h)
    {
        var da = variation;
        da[0] = start.Q; da[1] = start.V;
        for (int k = 0; k < Order - 1; k++)
        {
            double dq2 = 0;
            for (int i = 1; i <= k; i++) dq2 += 2 * Vec.Dot(a[i], da[k - i]);
            Vec g = new(da[k].X + 2 * (k + 1) * da[k + 1].Y, da[k].Y - 2 * (k + 1) * da[k + 1].X, 0);
            for (int i = 0; i <= k; i++) g -= da[i] * total[k - i];
            for (int j = 0; j < field.Bodies.Length; j++)
            {
                int startIndex = j * Order;
                var r = a[0] - field.Bodies[j].Q;
                dSquare[startIndex + k] = dq2 + 2 * Vec.Dot(r, da[k]);
                double c = 0;
                for (int i = 0; i <= k; i++)
                    c -= 1.5 * force[startIndex + i] * dSquare[startIndex + k - i];
                for (int i = 1; i <= k; i++)
                    c -= square[startIndex + i] * dForce[startIndex + k - i];
                dForce[startIndex + k] = c / square[startIndex];
                g -= r * dForce[startIndex + k];
                for (int i = 1; i <= k; i++) g -= a[i] * dForce[startIndex + k - i];
            }
            da[k + 2] = g * (1.0 / ((k + 1) * (k + 2)));
        }
        Vec q = da[Order], v = default;
        for (int i = Order - 1; i >= 0; i--)
        {
            v = v * h + q;
            q = q * h + da[i];
        }
        return new(q, v);
    }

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
