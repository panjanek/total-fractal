using System.Numerics;

static class HenonHeiles
{
    // H = (px²+py²+x²+y²)/2 + x² y - y³/3. Launch on the bounded component at x=0, px>0.
    public static Vector2[] Crossings(double energy, double dt, int orbits, int hits)
    {
        if (!(energy > 0 && energy < 1.0/6) || dt > .15)
            throw new TotalFractal.Cli.CliException("Use 0 < E < 1/6 and dt <= .15 for the bounded section.");
        double Root(double side)
        {
            double lo=0, hi=side;
            for (int i=0; i<55; i++)
            {
                double y=(lo+hi)/2;
                if (y*y*(.5-y/3) < energy) lo=y;
                else hi=y;
            }
            return lo;
        }
        double left = Root(-1), right = Root(1);
        var points = new Vector2[orbits*hits];
        var errors = new double[orbits];
        Parallel.For(0, orbits, k =>
        {
            // Include the vertical line to visit islands the horizontal line misses.
            int horizontal = orbits/2;
            double y = k < horizontal ? left+(right-left)*(k+.5)/horizontal : 0;
            double py = k < horizontal ? 0 : Math.Sqrt(2*energy)*(2*(k-horizontal+.5)/(orbits-horizontal)-1);
            var s = new State(0, y, Math.Sqrt(2*energy-y*y*(1-2*y/3)-py*py), py);
            int found = 0;
            double drift = 0;
            long maxSteps = (long)Math.Ceiling(30*hits/dt);
            for (long i=0; i<maxSteps && found<hits; i++)
            {
                var old = s;
                s.Advance(dt);
                drift = Math.Max(drift, Math.Abs(s.H-energy));
                if (old.X < 0 && s.X >= 0)
                    points[k*hits + found++] = Crossing(old, s, dt);
            }
            if (found != hits || !double.IsFinite(drift))
                throw new InvalidOperationException("Integration failed to produce the requested crossings.");
            errors[k] = drift;
        });
        Console.WriteLine($"{points.Length} upward crossings, max |H-E| {errors.Max():E2}");
        return points;
    }

    private static double Hermite(double a, double b, double da, double db, double h, double t)
        => a + t*(h*da + t*(3*(b-a)-h*(2*da+db) + t*(2*(a-b)+h*(da+db))));

    private static Vector2 Crossing(State a, State b, double dt)
    {
        double lo = 0, hi = 1;
        for (int k=0; k<20; k++)
        {
            double u = .5*(lo+hi);
            if (Hermite(a.X,b.X,a.Px,b.Px,dt,u) < 0) lo=u;
            else hi=u;
        }
        double t = .5*(lo+hi);
        return new((float)Hermite(a.Y,b.Y,a.Py,b.Py,dt,t),
                   (float)Hermite(a.Py,b.Py,a.Fy,b.Fy,dt,t));
    }

    private struct State(double x, double y, double px, double py)
    {
        public double X=x, Y=y, Px=px, Py=py;
        public double Fy => -Y-X*X+Y*Y;
        public double H => .5*(Px*Px+Py*Py+X*X+Y*Y) + X*X*Y - Y*Y*Y/3;

        // Fourth-order symmetric composition of drift-kick-drift steps.
        public void Advance(double dt)
        {
            const double a = 1.3512071919596578, b = 1-2*a;
            Drift(a*.5*dt);
            Kick(a*dt);
            Drift((a+b)*.5*dt);
            Kick(b*dt);
            Drift((a+b)*.5*dt);
            Kick(a*dt);
            Drift(a*.5*dt);
        }

        private void Drift(double h) { X += h*Px; Y += h*Py; }
        private void Kick(double h) { Px -= h*X*(1+2*Y); Py += h*Fy; }
    }
}
