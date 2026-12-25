using static System.Math;

namespace TotalFractal.Cli.Billiards;

internal sealed record TableSpec
{
    public string Shape { get; init; } = "stadium";
    public double? CapX { get; init; }
    public ObstacleSpec[] Obstacles { get; init; } = [];
    public double HalfLength { get; init; } = 1;
    public double Radius { get; init; } = 1;

    public void Validate()
    {
        if (!(HalfLength is >= 0 and <= 1e4 && Radius is >= 1e-4 and <= 1e4))
            throw new ArgumentException("Invalid billiard halfLength or radius.");
        if (Shape is not ("stadium" or "rectangle") || CapX is < 1e-4 or > 1e4 ||
            Shape == "rectangle" && (HalfLength < 1e-4 || CapX != null))
            throw new ArgumentException("Use stadium or rectangle with positive dimensions. Only stadiums have capX.");
        if (Obstacles == null || Obstacles.Length > 64)
            throw new ArgumentException("Use an array of at most 64 obstacles.");
        for (int i = 0; i < Obstacles.Length; i++)
        {
            var o = Obstacles[i];
            if (o == null || o.Radius < 1e-4 || o.Vertical() < 1e-4)
                throw new ArgumentException("Each obstacle needs positive radii.");
            // Conservative clearance test for ellipses, exact for circular obstacles in a standard stadium.
            double dx = Max(0, Abs(o.X) - HalfLength);
            if (Shape == "rectangle"
                ? Abs(o.X) + o.Radius >= HalfLength || Abs(o.Y) + o.Vertical() >= Radius
                : Sqrt(dx * dx + o.Y * o.Y) + o.Bound() >= Min(Radius, CapX ?? Radius))
                throw new ArgumentException($"Obstacle {i} must fit strictly inside the table.");
            for (int j = 0; j < i; j++)
            {
                var other = Obstacles[j];
                if (Pow(o.X - other.X, 2) + Pow(o.Y - other.Y, 2) <= Pow(o.Bound() + other.Bound(), 2))
                    throw new ArgumentException($"Obstacles {i} and {j} need disjoint bounding circles.");
            }
        }
    }
}

internal enum Face { Right, Top, Left, Bottom, Obstacle }

/// <summary>Unit speed. At a wall, velocity is outgoing, the normal points out of
/// the playable domain, P is signed tangential speed and Length is the incoming flight.</summary>
internal struct Particle
{
    public double X, Y, U, V, Nx, Ny, P, Length;
    public Face Face;
    public int ObstacleIndex;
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
    public readonly Particle Reverse()
    {
        var reverse = Launch(X, Y, Nx, Ny, Face, -P);
        reverse.ObstacleIndex = ObstacleIndex;
        return reverse;
    }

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
    private readonly double a, r, cap, perimeter, total;
    private readonly bool rectangle;
    private readonly Obstacle[] obstacles;
    public double HalfWidth => rectangle ? a : a + cap;
    public double HalfHeight => r;
    public double Diameter => rectangle ? 2 * Sqrt(a * a + r * r) : 2 * Max(HalfWidth, r);

    public BilliardTable(TableSpec spec)
    {
        spec.Validate();
        a = spec.HalfLength;
        r = spec.Radius;
        cap = spec.CapX ?? r;
        rectangle = spec.Shape == "rectangle";
        perimeter = 4 * a + (rectangle ? 4 : Tau) * r;
        obstacles = spec.Obstacles.Select(o => new Obstacle(o)).ToArray();
        total = perimeter + obstacles.Sum(o => o.Perimeter);
    }

    public bool Inside(double x, double y)
    {
        foreach (var o in obstacles) if (o.Contains(x, y)) return false;
        if (rectangle) return Abs(x) < a && Abs(y) < r;
        double dx = Max(0, Abs(x) - a) * r / cap;
        return dx * dx + y * y < r * r;
    }

    // -2 selects the outer wall, -1 selects all boundaries, nonnegative selects one obstacle.
    public Particle Sample(double s, double p, int boundary)
    {
        if (boundary == -2 || obstacles.Length == 0) return Launch(s, p);
        s -= Floor(s);
        if (boundary >= 0) return obstacles[boundary].Launch(s, p, boundary);
        double length = s * total;
        if (length < perimeter) return Launch(length / perimeter, p);
        length -= perimeter;
        for (int i = 0; i < obstacles.Length; i++)
        {
            var o = obstacles[i];
            if (length < o.Perimeter || i == obstacles.Length - 1)
                return o.Launch(length / o.Perimeter, p, i);
            length -= o.Perimeter;
        }
        throw new InvalidOperationException();
    }

    private Particle CapLaunch(double centre, double nx, double ny, Face face, double p)
    {
        double dx = nx * r / cap;
        double scale = cap == r ? 1 : 1 / Sqrt(dx * dx + ny * ny);
        return Particle.Launch(centre + nx * cap, ny * r, dx * scale, ny * scale, face, p);
    }

    // Boundary coordinate starts at the rightmost point and runs counterclockwise.
    public Particle Launch(double fraction, double p)
    {
        double s = (fraction - Floor(fraction)) * perimeter;
        if (rectangle)
        {
            if (s < r) return Particle.Launch(a, s, 1, 0, Face.Right, p);
            if (s < r + 2 * a) return Particle.Launch(a + r - s, r, 0, 1, Face.Top, p);
            if (s < 3 * r + 2 * a) return Particle.Launch(-a, 2 * r + 2 * a - s, -1, 0, Face.Left, p);
            if (s < 3 * r + 4 * a) return Particle.Launch(s - 3 * r - 3 * a, -r, 0, -1, Face.Bottom, p);
            return Particle.Launch(a, s - perimeter, 1, 0, Face.Right, p);
        }
        double quarter = PI * r / 2;
        if (s < quarter || s >= perimeter - quarter)
        {
            var (ny, nx) = SinCos((s < quarter ? s : s - perimeter) / r);
            return CapLaunch(a, nx, ny, Face.Right, p);
        }
        if (s < quarter + 2 * a)
            return Particle.Launch(quarter + a - s, r, 0, 1, Face.Top, p);
        if (s < 3 * quarter + 2 * a)
        {
            var (ny, nx) = SinCos((s - 2 * a) / r);
            return CapLaunch(-a, nx, ny, Face.Left, p);
        }
        return Particle.Launch(s - 3 * quarter - 3 * a, -r, 0, -1, Face.Bottom, p);
    }

    public double Position(in Particle b)
    {
        if (b.Face != Face.Obstacle) return OuterPosition(b) * perimeter / total;
        double length = perimeter;
        for (int i = 0; i < b.ObstacleIndex; i++) length += obstacles[i].Perimeter;
        return (length + obstacles[b.ObstacleIndex].DistanceAlong(b)) / total;
    }

    // Elliptical stadiums retain the reference circular chart as their caps stretch.
    public double OuterPosition(in Particle b)
    {
        if (rectangle) return (b.Face switch
        {
            Face.Top => r + a - b.X,
            Face.Left => 2 * r + 2 * a - b.Y,
            Face.Bottom => 3 * r + 3 * a + b.X,
            _ => b.Y < 0 ? perimeter + b.Y : b.Y
        }) / perimeter;
        double nx = b.Nx * cap / r;
        return (b.Face switch
    {
        Face.Top => PI * r / 2 + a - b.X,
        Face.Left => (PI + Atan2(-b.Ny, -nx)) * r + 2 * a,
        Face.Bottom => 1.5 * PI * r + 3 * a + b.X,
        _ => Atan2(b.Ny, nx) * r + (b.Ny < 0 ? perimeter : 0)
        }) / perimeter;
    }

    public static double EllipseCurvature(in Particle b, double x, double y)
    {
        double k = x * x * b.Nx * b.Nx + y * y * b.Ny * b.Ny;
        return k * Sqrt(k) / (x * x * y * y);
    }

    public double Curvature(in Particle b) => b.Face switch
    {
        Face.Obstacle => obstacles[b.ObstacleIndex].Curvature(b),
        Face.Left or Face.Right when !rectangle => EllipseCurvature(b, cap, r),
        _ => 0
    };

    public void Hit(ref Particle b)
    {
        // Every obstacle lies strictly inside the convex outer wall.
        double nearest = double.PositiveInfinity;
        int hit = -1;
        for (int i = 0; i < obstacles.Length; i++)
        {
            if (b.Face == Face.Obstacle && b.ObstacleIndex == i) continue;
            double distance = obstacles[i].Intersection(b);
            if (distance < nearest) (nearest, hit) = (distance, i);
        }
        if (hit >= 0)
        {
            obstacles[hit].Reflect(ref b, nearest, hit);
            return;
        }
        // Test the horizontal wall without dividing by a near-zero vertical velocity.
        double side = CopySign(1, b.V);
        double crossing = b.X * Abs(b.V) + (r - side * b.Y) * b.U;
        if (rectangle && b.V != 0 && Abs(crossing) == a * Abs(b.V))
        {
            // At an exact corner reverse both components, counting one collision.
            b.Reflect((side * r - b.Y) / b.V, 0, side, side > 0 ? Face.Top : Face.Bottom);
            b.U = -b.U;
            b.P = -b.P;
            return;
        }
        if (b.V != 0 && Abs(crossing) <= a * Abs(b.V))
        {
            b.Reflect((side * r - b.Y) / b.V, 0, side, side > 0 ? Face.Top : Face.Bottom);
            return;
        }

        double centre = CopySign(a, crossing == 0 ? b.U : crossing);
        Face face = double.IsNegative(centre) ? Face.Left : Face.Right;
        if (rectangle)
        {
            b.Reflect((centre - b.X) / b.U, CopySign(1, centre), 0, face);
            return;
        }
        double x = b.X - centre;
        if (cap != r)
        {
            double dx = x * r / cap, du = b.U * r / cap;
            double speed2 = du * du + b.V * b.V;
            double cross = dx * b.V - b.Y * du;
            double length = (Sqrt(Max(0, r * r * speed2 - cross * cross)) - dx * du - b.Y * b.V) / speed2;
            double gx = (dx + length * du) * r / cap, gy = b.Y + length * b.V;
            double scale = 1 / Sqrt(gx * gx + gy * gy);
            b.Reflect(length, gx * scale, gy * scale, face);
            return;
        }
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
