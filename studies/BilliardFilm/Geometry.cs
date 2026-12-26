using static System.Math;

// The film adds one centred rounded insert or four rounded outer corners.
// Work in the insert frame for entry, and the world frame for the next exit.

// Wall = half width, half height, corner radii X and Y.
// Obstacles = centre X and Y, half size, corner radius, rotation in degrees.
internal sealed record TableOutline(double[] Wall, double[][] Obstacles);

internal struct Ray
{
    public double x, y, u, v, p, L, k, speedIn;
    public bool inner;
    public Ray(double x, double y, double u, double v)
    {
        this.x = x;
        this.y = y;
        this.u = u;
        this.v = v;
    }

    public void Reflect(double t, double nx, double ny, double curvature, bool hole)
    {
        double dot = u * nx + v * ny;
        speedIn = dot;
        x += t * u;
        y += t * v;
        p = nx * v - ny * u;
        L = t;
        k = curvature;
        inner = hole;
        u -= 2 * dot * nx;
        v -= 2 * dot * ny;
        double scale = 1 / Sqrt(u * u + v * v);
        u *= scale;
        v *= scale;
    }
}

// The rounded-table experiments link this file and add boundary diagnostics.
internal readonly partial struct RoundBox
{
    // a,b are the offsets of the arc centres. E scales the arc horizontally.
    // The boundary coordinate uses the angle of the unstretched quarter circle.
    private readonly double a, b, r, W, H, P, J, E;
    public readonly double C, S;
    public double[] Wall => [W, H, r * E, r];
    public double[] Insert => [0, 0, W, r, Atan2(S, C) * 180 / PI];

    public RoundBox(double w, double h, double f, double angle = 0, double stretch = 1)
    {
        W = w;
        H = h;
        E = stretch;
        r = f * Min(w / E, h);
        a = w - r * E;
        b = h - r;
        P = 4 * (a + b) + Tau * r;
        J = b + PI / 2 * r;
        (S, C) = SinCos(angle * PI / 180);
    }

    public Ray Launch(double s, double p, bool hole = false)
    {
        double z = 4 * (s - Floor(s));
        double sx = z >= 1 && z < 3 ? -1 : 1, sy = z >= 2 ? -1 : 1;
        double l = (z < 1 ? z : z < 2 ? 2 - z : z < 3 ? z - 2 : 4 - z) * P / 4;
        double x, y, nx, ny;
        if (l < b)
        {
            x = W;
            y = l;
            nx = 1;
            ny = 0;
        }
        else if (l < J)
        {
            (ny, nx) = SinCos((l - b) / r);
            x = a + nx * r * E;
            y = b + ny * r;
            if (E != 1)
            {
                nx /= E;
                double scale = 1 / Sqrt(nx * nx + ny * ny);
                nx *= scale;
                ny *= scale;
            }
        }
        else
        {
            x = a - (l - J);
            y = H;
            nx = 0;
            ny = 1;
        }
        x *= sx;
        y *= sy;
        nx *= sx;
        ny *= sy;
        if (hole)
        {
            nx = -nx;
            ny = -ny;
        }
        double co = -Sqrt(Max(0, 1 - p * p)), u = co * nx - p * ny, v = co * ny + p * nx;
        return new Ray(x * C - y * S, y * C + x * S, u * C - v * S, v * C + u * S) { p = p, inner = hole };
    }

    public void Outer(ref Ray q)
    {
        double nx = CopySign(1, q.u), ny = CopySign(1, q.v);
        double tx = q.u == 0 ? double.PositiveInfinity : (nx * W - q.x) / q.u;
        double ty = q.v == 0 ? double.PositiveInfinity : (ny * H - q.y) / q.v;
        if (tx < ty)
        {
            double y = q.y + tx * q.v;
            if (r == 0 || Abs(y) <= b)
            {
                q.Reflect(tx, nx, 0, 0, false);
                q.x = nx * W;
                return;
            }
            ny = CopySign(1, y);
        }
        else
        {
            double x = q.x + ty * q.u;
            if (r == 0 || Abs(x) <= a)
            {
                q.Reflect(ty, 0, ny, 0, false);
                q.y = ny * H;
                if (tx == ty)
                {
                    q.u = -q.u;
                    q.p = -q.p;
                }
                return;
            }
            nx = CopySign(1, x);
        }
        // A ray leaving through the corner zone hits the far root of its quarter ellipse.
        double cx = nx * a, cy = ny * b;
        if (E != 1)
        {
            double ex = (q.x - cx) / E, ey = q.y - cy, du = q.u / E, vel2 = du * du + q.v * q.v;
            double cross = ex * q.v - ey * du, chord = Sqrt(Max(0, vel2 * r * r - cross * cross));
            double distance = (chord - ex * du - ey * q.v) / vel2;
            double gx = (chord * du + cross * q.v) / (vel2 * E), gy = (chord * q.v - cross * du) / vel2;
            double len = Sqrt(gx * gx + gy * gy);
            q.Reflect(distance, gx / len, gy / len, r * r / (E * E * len * len * len), false);
            q.x = cx + gx * E * E;
            q.y = cy + gy;
            return;
        }
        double X = q.x - cx, Y = q.y - cy, h = X * q.v - Y * q.u, d = Sqrt(Max(0, r * r - h * h));
        double t = d - (X * q.u + Y * q.v);
        nx = (d * q.u + h * q.v) / r;
        ny = (d * q.v - h * q.u) / r;
        q.Reflect(t, nx, ny, 1 / r, false);
        q.x = cx + r * nx;
        q.y = cy + r * ny;
    }

    public bool Obstacle(ref Ray q)
    {
        // First intersect the supporting square. A corner needs the near root of its arc.
        double x = q.x * C + q.y * S, y = q.y * C - q.x * S, u = q.u * C + q.v * S, v = q.v * C - q.u * S;
        double nx = -CopySign(1, u), ny = -CopySign(1, v);
        if ((u == 0 && Abs(x) >= W) || (v == 0 && Abs(y) >= H)) return false;
        double tx = u == 0 ? double.NegativeInfinity : (nx * W - x) / u, ty = v == 0 ? double.NegativeInfinity : (ny * H - y) / v;
        double t = Max(tx, ty);
        if (t <= 0) return false;
        double X = x + t * u, Y = y + t * v;
        if (tx > ty)
        {
            if (Abs(Y) >= H) return false;
            if (r == 0 || Abs(Y) <= b)
            {
                q.Reflect(t, -C * nx, -S * nx, 0, true);
                return true;
            }
            ny = CopySign(1, Y);
        }
        else
        {
            if (Abs(X) >= W) return false;
            if (r == 0 || Abs(X) <= a)
            {
                q.Reflect(t, S * ny, -C * ny, 0, true);
                return true;
            }
            nx = CopySign(1, X);
        }
        x -= nx * a;
        y -= ny * b;
        double h = x * v - y * u, ds = r * r - h * h;
        if (ds <= 0) return false;
        double d = -Sqrt(ds);
        t = d - (x * u + y * v);
        if (t <= 0) return false;
        nx = -(d * u + h * v) / r;
        ny = -(d * v - h * u) / r;
        q.Reflect(t, nx * C - ny * S, nx * S + ny * C, -1 / r, true);
        return true;
    }
}

internal readonly partial struct Arena
{
    private readonly RoundBox A, B;
    private readonly bool hole;
    public TableOutline Outline => new(A.Wall, hole ? [B.Insert] : []);

    public Arena(double aspect, double round, double size = 0, double inside = 0, double turn = 0, double stretch = 1)
    {
        A = new(aspect, 1, round, 0, stretch);
        hole = size > 0;
        B = new(size, size, inside, turn);
        if (hole && size * (1 - inside) * (Abs(B.C) + Abs(B.S)) + size * inside >= Min(aspect, 1))
            throw new ArgumentException("Obstacle must fit inside the square table.");
    }

    public void Hit(ref Ray q)
    {
        if (!hole || q.inner || !B.Obstacle(ref q)) A.Outer(ref q);
    }

    public Ray Launch(double s, double p)
    {
        return hole ? B.Launch(s, p, true) : A.Launch(s, p);
    }
}
