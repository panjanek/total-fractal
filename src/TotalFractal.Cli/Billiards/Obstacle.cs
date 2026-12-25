using static System.Math;

namespace TotalFractal.Cli.Billiards;

internal sealed record ObstacleSpec(double X, double Y, double Radius, double? RadiusY = null)
{
    public double Vertical() => RadiusY ?? Radius;
    public double Bound() => Max(Radius, Vertical());
}

/// <summary>Axis-aligned ellipse. Only its perimeter chart is tabulated. All flight
/// intersections and normals use the equation of the ellipse directly.</summary>
internal sealed class Obstacle
{
    private const int Steps = 4096;
    private readonly double x, y, rx, ry, ratio;
    private readonly double[]? lengths, angles;
    public double Perimeter { get; }

    public Obstacle(ObstacleSpec spec)
    {
        x = spec.X;
        y = spec.Y;
        rx = spec.Radius;
        ry = spec.Vertical();
        ratio = rx / ry;
        if (rx == ry)
        {
            Perimeter = Tau * rx;
            return;
        }
        lengths = new double[Steps + 1];
        angles = new double[Steps + 1];
        for (int i = 1; i <= Steps; i++)
        {
            var (sin, cos) = SinCos((i - .5) * Tau / Steps);
            lengths[i] = lengths[i - 1] + Sqrt(rx * rx * sin * sin + ry * ry * cos * cos) * Tau / Steps;
        }
        Perimeter = lengths[Steps];
        int lo = 0;
        for (int i = 0; i <= Steps; i++)
        {
            double q = Perimeter * i / Steps;
            while (lo < Steps - 1 && q > lengths[lo + 1]) lo++;
            angles[i] = (lo + (q - lengths[lo]) / (lengths[lo + 1] - lengths[lo])) * Tau / Steps;
        }
    }

    private static double At(double[] values, double t)
    {
        double f = Clamp(t, 0, 1) * Steps;
        int k = Min(Steps - 1, (int)f);
        return values[k] + (values[k + 1] - values[k]) * (f - k);
    }

    public bool Contains(double px, double py)
    {
        double dx = px - x, dy = (py - y) * ratio;
        return dx * dx + dy * dy <= rx * rx;
    }

    public Particle Launch(double s, double p, int index)
    {
        var (sin, cos) = SinCos(angles == null ? s * Tau : At(angles, s));
        double scale = 1 / Sqrt(cos * cos + sin * sin * ratio * ratio);
        var b = Particle.Launch(x + rx * cos, y - ry * sin, -cos * scale, sin * ratio * scale, Face.Obstacle, p);
        b.ObstacleIndex = index;
        return b;
    }

    public double DistanceAlong(in Particle b)
    {
        double t = Atan2((y - b.Y) * ratio, b.X - x) / Tau;
        if (t < 0) t++;
        return lengths == null ? t * Perimeter : At(lengths, t);
    }

    public double Curvature(in Particle b) => -BilliardTable.EllipseCurvature(b, rx, ry);

    public double Intersection(in Particle b)
    {
        double dx = b.X - x, dy = (b.Y - y) * ratio, v = b.V * ratio;
        double along = -(dx * b.U + dy * v);
        if (along <= 0) return double.PositiveInfinity;
        double speed2 = b.U * b.U + v * v;
        double cross = dx * v - dy * b.U;
        double h = speed2 * rx * rx - cross * cross;
        if (h <= 0) return double.PositiveInfinity;
        double t = (along - Sqrt(h)) / speed2;
        return t > 0 ? t : double.PositiveInfinity;
    }

    public void Reflect(ref Particle b, double t, int index)
    {
        double nx = x - b.X - t * b.U, ny = (y - b.Y - t * b.V) * ratio * ratio;
        double scale = 1 / Sqrt(nx * nx + ny * ny);
        b.Reflect(t, nx * scale, ny * scale, Face.Obstacle);
        b.ObstacleIndex = index;
    }
}
