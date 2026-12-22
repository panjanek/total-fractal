namespace TotalFractal.Cli.Sections;

/// <summary>Camera positions in units of one unzoomed view height. In this
/// coordinate system the image plane is XY and the eye looks down -Z.</summary>
internal sealed class CameraFlight
{
    public double[] From { get; set; } = [0, 0, 1.3];
    public double[] To { get; set; } = [0, 0, 0];
    public double Arrive { get; set; } = .6;
    public double Fov { get; set; } = 60;
    public double Fade { get; set; }

    public void Validate()
    {
        if (From is not { Length: 3 } || To is not { Length: 3 })
            throw new CliException("Flight endpoints need three coordinates each.");
        if (!(Arrive > 0 && Arrive <= 1 && Fov > 0 && Fov < 180 && Fade >= 0))
            throw new CliException("Use an arrival fraction in (0,1], a field of view between 0 and 180 degrees and nonnegative fade.");
    }

    public Perspective At(int index, int frames)
    {
        // Absolute playback time, independent of the mesh's sample grid and motion.
        double t = frames == 1 ? 0 : Math.Min(1, (double)index / (frames - 1) / Arrive);
        double s = t * t * (3 - 2 * t);
        double Eye(int axis) => (1 - s) * From[axis] + s * To[axis];
        return new Perspective(Eye(0), Eye(1), Eye(2), .5 / Math.Tan(Fov * Math.PI / 360),
            Fade == 0 ? 0 : 1 / (Fade * Fade));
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
