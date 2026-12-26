using static System.Math;

// Extra charts and numerical checks for the solver shared with BilliardFilm.
internal readonly partial struct RoundBox
{
    public double HalfWidth => W;
    public double Radius => r;
    public double Position(in Ray q)
    {
        double x = q.x * C + q.y * S, y = q.y * C - q.x * S;
        double X = Abs(x), Y = Abs(y);
        double l = Y <= b && X >= a ? Y : X <= a ? P / 4 - X : b + r * Atan2(Y - b, (X - a) / E);
        if (x < 0) l = P / 2 - l;
        if (y < 0) l = P - l;
        return l / P;
    }
    public double Error(in Ray q)
    {
        double X = (Abs(q.x * C + q.y * S) - a) / E, Y = Abs(q.y * C - q.x * S) - b;
        return (X > 0 && Y > 0 ? Sqrt(X * X + Y * Y) : Max(X, Y)) - r;
    }

}
internal readonly partial struct Arena
{
    public RoundBox OuterWall => A;
    // The film starts on the obstacle if present. The lab selects the chart explicitly.
    public Ray Sample(double s, double p, int boundary = 0) => boundary switch
    {
        0 => A.Launch(s, p),
        1 when hole => B.Launch(s, p, true),
        _ => throw new ArgumentException("Expected boundary 0 for the wall or 1 for an existing insert.")
    };
    public static void Check()
    {
        foreach (var g in new Arena[] { new(1, 0), new(1, .0005), new(1.35, .27), new(1, .86), new(1, 1), new(1.51, 1), new(1, 0, .56, .001), new(1, 0, .56, .55), new(1, 0, .56, 1), new(1, .33, .56, .43, 32), new(1.48, .93, stretch: 1.48), new(1, .97, stretch: 1.22) })
        {
            double error = 0, rev = 0, pr = 0; int arcs = 0, holes = 0; var rand = new Random(14);
            for (int j = 0; j < 100; j++)
            {
                double s = rand.NextDouble(); var q = g.Sample(s, 2 * rand.NextDouble() - 1, g.hole ? j % 2 : 0);
                pr = Max(pr, Abs((q.inner ? g.B : g.A).Position(q) - s));
                for (int i = 0; i < 2000; i++)
                {
                    var old = q; g.Hit(ref q);
                    if (!(q.L > 0 && q.speedIn > 0 && Abs(q.u * q.u + q.v * q.v - 1) < 1e-10)) throw new Exception($"Bad ray {q.L} {q.speedIn}");
                    if (q.inner) holes++; if (q.k != 0) arcs++;
                    error = Max(error, Abs((q.inner ? g.B : g.A).Error(q)));
                    var back = new Ray(q.x, q.y, -old.u, -old.v) { inner = q.inner };
                    g.Hit(ref back);
                    rev = Max(rev, Abs(back.L - q.L));
                    if (old.inner != back.inner) throw new Exception("Inverse label");
                }
            }
            Console.WriteLine($"w {g.A.HalfWidth} r {g.A.Radius} inner {g.B.Radius}: {arcs} curved, {holes} inner, err {error:e2} rev {rev:e2} arc position {pr:e2}");
            if (error > 1e-8 || rev > 1e-6 || pr > 1e-10) throw new InvalidOperationException("Failed wall, reversal or boundary coordinate check.");
        }
    }
}
