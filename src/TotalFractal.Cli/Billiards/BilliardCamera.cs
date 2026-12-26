using static System.Math;

namespace TotalFractal.Cli.Billiards;

// The base camera selects the projection. A missing distance on a path or end key
// inherits the base distance, even when the previous key specified a different one.
internal sealed record CameraKey(double? At = null, double? Yaw = null, double? Pitch = null,
    double? Roll = null, double? Zoom = null, double? Distance = null, double? Lens = null,
    double? TargetX = null, double? TargetY = null, double? TargetZ = null)
{
    public void Validate()
    {
        if (Zoom is <= 0 or > 1e6 || Distance is <= .024 or > 1e6 || Lens is <= 0 or > 1e6 ||
            new[] { Yaw, Pitch, Roll, TargetX, TargetY, TargetZ }.Any(x => x is < -1e6 or > 1e6))
            throw new CliException("Invalid camera pose, zoom, distance or lens.");
    }
}

internal readonly struct BilliardCamera
{
    private readonly double sy, cy, sp, cp, sr, cr, zoom, distance, lens, tx, ty, tz;

    private readonly double perspectiveWeight;

    public BilliardCamera(BilliardRecipe r, double t, double approach = 0, double focal = 1)
    {
        CameraKey left = r.Camera, right = r.To.Camera ?? left;
        if (r.Path is { } keys)
        {
            int k = 0;
            while (k < keys.Length - 2 && keys[k + 1].At < t) k++;
            left = keys[k];
            right = keys[k + 1];
            t = (t - left.At!.Value) / (right.At!.Value - left.At.Value);
        }

        double Value(Func<CameraKey, double?> select, double fallback = 0)
        {
            double initial = select(r.Camera) ?? fallback;
            return (1 - t) * (select(left) ?? initial) + t * (select(right) ?? initial);
        }

        (sy, cy) = SinCos(Value(p => p.Yaw) * PI / 180);
        (sp, cp) = SinCos(Value(p => p.Pitch) * PI / 180);
        (sr, cr) = SinCos(Value(p => p.Roll) * PI / 180);
        zoom = Value(p => p.Zoom, 1);
        distance = Value(p => p.Distance);
        lens = Value(p => p.Lens, 1.75);
        tx = Value(p => p.TargetX);
        ty = Value(p => p.TargetY);
        tz = Value(p => p.TargetZ);
        perspectiveWeight = distance > 0 ? 1 : approach;
        if (approach > 0)
        {
            // Interpolate the projection denominator. This also handles a dolly
            // from an orthographic view (infinite distance) to the target itself.
            double q = (distance > 0 ? (1 - approach) / lens : 0) + approach / focal;
            double offset = distance > 0 ? distance / lens : 1;
            distance = (1 - approach) * offset / q;
            lens = 1 / q;
        }
    }

    public void Deposit(BilliardDensity image, float[] layer, double x, double y, double z)
    {
        x -= tx;
        y -= ty;
        z -= tz;
        double right = x * cy + z * sy;
        double rotated = z * cy - x * sy;
        double up = y * cp - rotated * sp;
        double depth = rotated * cp + y * sp;
        double scale = zoom, weight = Max(0, 1 + .38 * depth);
        if (perspectiveWeight > 0)
        {
            double gap = distance - depth;
            if (gap <= .024) return;
            double perspective = lens / gap;
            scale *= perspective;
            double w = Min(5, .64 + .92 * perspective);
            weight = (perspectiveWeight * w + (1 - perspectiveWeight) * weight) * Min(1, (gap - .024) * 9);
        }
        image.Deposit(layer, .48 * image.Height * scale * (cr * right - sr * up),
            .47 * image.Height * scale * (sr * right + cr * up), weight);
    }
}
