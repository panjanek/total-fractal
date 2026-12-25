using static System.Math;

namespace TotalFractal.Cli.Billiards;

internal sealed record TableSpec
{
    public double HalfLength { get; init; } = 1;
    public double Radius { get; init; } = 1;

    public void Validate()
    {
        if (!(HalfLength is >= 0 and <= 1e4 && Radius is >= 1e-4 and <= 1e4))
            throw new ArgumentException("Invalid billiard halfLength or radius.");
    }
}

internal enum Face { Right, Top, Left, Bottom, Obstacle }

/// <summary>Unit speed. At a wall, velocity is outgoing, the normal points out of
/// the playable domain, P is signed tangential speed and Length is the incoming flight.</summary>
internal struct Particle
{
    public double X, Y, U, V, Nx, Ny, P, Length;
    public Face Face;
    public readonly double Momentum => X * V - Y * U;

    public static Particle Launch(double x, double y, double nx, double ny, Face face, double p)
    {
        double inward = -Sqrt(Max(0, 1 - p * p));
        return new Particle
        {
            X = x, Y = y, Nx = nx, Ny = ny, Face = face, P = p,
            U = inward * nx - p * ny, V = inward * ny + p * nx
        };
    }

    // Reverse the itinerary at a collision, including the reflection there.
    public readonly Particle Reverse() => Launch(X, Y, Nx, Ny, Face, -P);

    public void Reflect(double t, double nx, double ny, Face face)
    {
        X += t * U;
        Y += t * V;
        Nx = nx;
        Ny = ny;
        Face = face;
        Length = t;
        double twice = 2 * (nx * U + ny * V);
        P = nx * V - ny * U;
        U -= twice * nx;
        V -= twice * ny;
        double scale = 1 / Sqrt(U * U + V * V);
        U *= scale;
        V *= scale;
    }
}

/// <summary>Immutable geometry for one frame. No integration step or position nudges.</summary>
internal sealed class BilliardTable
{
    private readonly double a, r, perimeter;
    public double HalfWidth => a + r;
    public double HalfHeight => r;
    public double Diameter => 2 * HalfWidth;

    public BilliardTable(TableSpec spec)
    {
        spec.Validate();
        a = spec.HalfLength;
        r = spec.Radius;
        perimeter = 4 * a + Tau * r;
    }

    public bool Inside(double x, double y)
    {
        double dx = Max(0, Abs(x) - a);
        return dx * dx + y * y < r * r;
    }

    // Boundary coordinate starts at the rightmost point and runs counterclockwise.
    public Particle Launch(double fraction, double p)
    {
        double s = (fraction - Floor(fraction)) * perimeter;
        double quarter = PI * r / 2;
        if (s < quarter || s >= perimeter - quarter)
        {
            var (ny, nx) = SinCos((s < quarter ? s : s - perimeter) / r);
            return Particle.Launch(a + nx * r, ny * r, nx, ny, Face.Right, p);
        }
        if (s < quarter + 2 * a)
            return Particle.Launch(quarter + a - s, r, 0, 1, Face.Top, p);
        if (s < 3 * quarter + 2 * a)
        {
            var (ny, nx) = SinCos((s - 2 * a) / r);
            return Particle.Launch(-a + nx * r, ny * r, nx, ny, Face.Left, p);
        }
        return Particle.Launch(s - 3 * quarter - 3 * a, -r, 0, -1, Face.Bottom, p);
    }

    public double Position(in Particle b) => (b.Face switch
    {
        Face.Top => PI * r / 2 + a - b.X,
        Face.Left => (PI + Atan2(-b.Ny, -b.Nx)) * r + 2 * a,
        Face.Bottom => 1.5 * PI * r + 3 * a + b.X,
        _ => Atan2(b.Ny, b.Nx) * r + (b.Ny < 0 ? perimeter : 0)
    }) / perimeter;

    public void Hit(ref Particle b)
    {
        // Test the horizontal wall without dividing by a near-zero vertical velocity.
        double side = CopySign(1, b.V);
        double crossing = b.X * Abs(b.V) + (r - side * b.Y) * b.U;
        if (b.V != 0 && Abs(crossing) <= a * Abs(b.V))
        {
            b.Reflect((side * r - b.Y) / b.V, 0, side, side > 0 ? Face.Top : Face.Bottom);
            return;
        }

        double centre = CopySign(a, crossing == 0 ? b.U : crossing);
        double x = b.X - centre;
        double h = x * b.V - b.Y * b.U;
        double chord = Sqrt(Max(0, r * r - h * h));
        double t = chord - (x * b.U + b.Y * b.V);
        double nx = (chord * b.U + h * b.V) / r;
        double ny = (chord * b.V - h * b.U) / r;
        b.Reflect(t, nx, ny, double.IsNegative(centre) ? Face.Left : Face.Right);
        // Keep grazing collisions on the analytical boundary.
        b.X = centre + nx * r;
        b.Y = ny * r;
    }
}
