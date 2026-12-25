using TotalFractal.Cli.Billiards;
using static System.Math;

static void Require(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

static void Check(TableSpec spec)
{
    var t = new BilliardTable(spec);
    for (int i = 1; i <= 1000; i++)
    {
        double s = i * .63601491 % 1;
        var b = t.Launch(s, 2 * (i * .816510328 % 1) - 1);
        Require(Abs(s - t.Position(b)) < 1e-10, "boundary chart");
        for (int j = 0; j < 200; j++)
        {
            var prev = b;
            t.Hit(ref b);
            Require(b.Length > 0 && b.Length <= t.Diameter + 1e-10, "bad length");
            Require(t.Inside((b.X + prev.X) / 2, (b.Y + prev.Y) / 2), "outside");
            Require(Abs(b.U * b.U + b.V * b.V - 1) < 1e-12, "speed");
            Require(Abs(b.Nx * b.Nx + b.Ny * b.Ny - 1) < 1e-12, "normal");
            if (j % 10 != 0) continue;
            var reverse = b.Reverse();
            t.Hit(ref reverse);
            Require(Abs(reverse.X - prev.X) + Abs(reverse.Y - prev.Y) < 1e-7, "reversal");
            Require(Abs(reverse.P + prev.P) < 1e-7, "incidence");
        }
    }
}

Check(new());
Check(new() { HalfLength = 0, Radius = 2 });
Check(new() { HalfLength = 2.22 });
var stadium = new BilliardTable(new() { HalfLength = .48 });
var start = stadium.Launch(PI / (4 * (Tau + 4 * .48)), Sqrt(.5));
var orbit = start;
for (int i = 0; i < 4; i++) stadium.Hit(ref orbit);
Require(Abs(start.X - orbit.X) + Abs(start.Y - orbit.Y) < 1e-10, "period four");
var grazing = stadium.Launch(0, 1 - 1e-10);
stadium.Hit(ref grazing);
Require(grazing.Length > 0 && grazing.Length < .001, "grazing");
Console.WriteLine("Billiard geometry checks passed.");
