namespace TotalFractal.Cli.Sections;

internal sealed record CameraKey(double At, double[] Eye, double Yaw, double Pitch, double Roll);

/// <summary>Camera positions in units of one unzoomed view height. In this
/// coordinate system the image plane is XY and the eye looks down -Z.</summary>
internal sealed class CameraFlight
{
    public double[] From { get; set; } = [0, 0, 1.3];
    public double[] To { get; set; } = [0, 0, 0];
    public double Arrive { get; set; } = .6;
    public double Fov { get; set; } = 60;
    public double Fade { get; set; }
    public CameraKey[]? Path { get; set; }

    public void Validate()
    {
        if (From is not { Length: 3 } || To is not { Length: 3 })
            throw new CliException("Flight endpoints need three coordinates each.");
        if (!(Arrive > 0 && Arrive <= 1 && Fov > 0 && Fov < 180 && Fade >= 0))
            throw new CliException("Use an arrival fraction in (0,1], a field of view between 0 and 180 degrees and nonnegative fade.");
        if (Path == null) return;
        if (Path.Length < 2 || Path.Any(k => k?.Eye is not { Length: 3 }) ||
            Path[0].At != 0 || Path[^1].At != 1 || Path.Zip(Path.Skip(1)).Any(p => p.First.At >= p.Second.At))
            throw new CliException("Flight path needs three eye coordinates per key and strictly increasing times from 0 to 1.");
    }

    public Perspective At(int index, int frames, ref FrameState view)
    {
        // Absolute playback time, independent of the mesh's sample grid and motion.
        double u = frames == 1 ? 0 : (double)index / (frames - 1);
        double focal = .5 / Math.Tan(Fov * Math.PI / 360);
        double falloff = Fade == 0 ? 0 : 1 / (Fade * Fade);
        if (Path is { } keys)
        {
            int i = 0;
            while (i < keys.Length - 2 && u > keys[i + 1].At) i++;
            double Read(Func<CameraKey, double> f) => Interpolate(keys, i, u, f);
            view = view with { Yaw = Read(k => k.Yaw), Pitch = Read(k => k.Pitch), Roll = Read(k => k.Roll) };
            return new Perspective(Read(k => k.Eye[0]), Read(k => k.Eye[1]), Read(k => k.Eye[2]), focal, falloff);
        }
        double t = Math.Min(1, u / Arrive);
        double s = t * t * (3 - 2 * t);
        double Eye(int axis) => (1 - s) * From[axis] + s * To[axis];
        return new Perspective(Eye(0), Eye(1), Eye(2), focal, falloff);
    }

    // Shape-preserving Hermite curves. The two segments at each knot have
    // the same velocity. No overshoot when banking or approaching a surface.
    private static double Interpolate(CameraKey[] path, int i, double u, Func<CameraKey, double> f)
    {
        double Span(int j) => path[j + 1].At - path[j].At;
        double Slope(int j) => (f(path[j + 1]) - f(path[j])) / Span(j);
        double Tangent(int j)
        {
            if (j == 0) return Slope(0);
            if (j == path.Length - 1) return Slope(j - 1);
            double left = Slope(j - 1), right = Slope(j);
            if (left * right <= 0) return 0;
            double a = 2 * Span(j) + Span(j - 1), b = Span(j) + 2 * Span(j - 1);
            return (a + b) / (a / left + b / right);
        }
        double h = Span(i), t = (u - path[i].At) / h, s = 1 - t;
        return s * s * ((1 + 2 * t) * f(path[i]) + t * h * Tangent(i))
             + t * t * ((1 + 2 * s) * f(path[i + 1]) - s * h * Tangent(i + 1));
    }
}

internal readonly record struct Perspective(double X, double Y, double Z, double Focal, double Falloff)
{
    public bool Project(ref double x, ref double y, double z, ref double weight)
    {
        double depth = Z - z;
        if (!(depth > .005)) return false;
        x -= X;
        y -= Y;
        if (Falloff > 0)
            weight /= 1 + (x * x + y * y + depth * depth) * Falloff;
        // Feather the near plane so a point passing the eye cannot flash.
        if (depth < .035)
        {
            double t = (depth - .005) / .03;
            weight *= t * t * (3 - 2 * t);
        }
        double scale = Focal / depth;
        x *= scale;
        y *= scale;
        return true;
    }
}
