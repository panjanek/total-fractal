using TotalFractal.Cli.Recipes;

namespace TotalFractal.Cli.Paths;

/// <summary>A camera view in world units: centre and half-height.</summary>
public readonly record struct CamView(double Cx, double Cy, double Hh);

/// <summary>
/// What a recipe says about the camera, before the bake knows when keyframes are reached: keys at fixed
/// frames, keys attached to keyframes (placed once pacing has decided their frames), the auto camera's
/// zoom and the interpolation. A null view means "follow the auto camera".
/// </summary>
public sealed class CameraPlan
{
    /// <summary>Auto camera zoom over the take (seconds; frames are converted with Fps).</summary>
    public ValueCurve Zoom { get; init; } = 1.0;
    public double Fps { get; init; } = 30;
    public string Interp { get; init; } = "smooth";
    public double Aspect { get; init; } = 16.0 / 9.0;
    public List<(double frame, CamView? view)> FrameKeys { get; init; } = new();
    public List<(int key, CamView? view)> KeyframeKeys { get; init; } = new();

    public bool IsIdentity => Zoom.IsConstant && Zoom.V[0] == 1 && FrameKeys.Count == 0 && KeyframeKeys.Count == 0;

    /// <param name="keyFrames">Frame position of every keyframe, from the path builder.</param>
    /// <param name="departFrames">Where each keyframe's hold ends (null = no holds): its view is held until then.</param>
    public CameraTrack Build(IReadOnlyList<double> keyFrames, IReadOnlyList<double>? departFrames = null)
    {
        var keys = new List<(double frame, CamView? view)>(FrameKeys);
        foreach (var (k, v) in KeyframeKeys)
        {
            if (k < 0 || k >= keyFrames.Count)
                throw new CliException($"camera: keyframe {k + 1} does not exist.");
            keys.Add((keyFrames[k], v));
            if (departFrames != null && departFrames[k] > keyFrames[k] + 1e-6)
                keys.Add((departFrames[k], v));
        }
        keys.Sort((a, b) => a.frame.CompareTo(b.frame));
        for (int i = 1; i < keys.Count; i++)
            if (keys[i].frame - keys[i - 1].frame < 1e-6)
                throw new CliException($"camera: two keys land on frame {keys[i].frame:F1} (a keyframe view and a camera key at the same time?).");
        return new CameraTrack(keys, Zoom, Fps, Interp, Aspect);
    }
}

/// <summary>
/// Evaluates the camera at a frame, given that frame's auto-framed view. Between two keys the views are
/// blended in (centre, log half-height); "auto" keys contribute the current auto view, so a take can drift
/// from following the attractor to a fixed close-up and back. Between two explicit views 'zoom' uses the
/// van Wijk-Nuij path (pans zoom out on the way, so the apparent speed stays even).
/// </summary>
public sealed class CameraTrack
{
    private const double Rho = 1.4142135623730951;

    private readonly List<(double frame, CamView? view)> _keys;
    private readonly ValueCurve _zoom;
    private readonly double _fps;
    private readonly string _interp;
    private readonly double _aspect;

    public CameraTrack(List<(double frame, CamView? view)> keys, ValueCurve zoom, double fps, string interp, double aspect)
    {
        _keys = keys;
        _zoom = zoom;
        _fps = fps;
        _interp = interp;
        _aspect = aspect;
    }

    public CamView Evaluate(double frame, CamView auto)
    {
        auto = auto with { Hh = auto.Hh / _zoom.At(frame / _fps) };
        if (_keys.Count == 0)
            return auto;
        if (frame <= _keys[0].frame)
            return _keys[0].view ?? auto;
        if (frame >= _keys[^1].frame)
            return _keys[^1].view ?? auto;
        int k = 0;
        while (_keys[k + 1].frame < frame)
            k++;
        var (fa, va) = _keys[k];
        var (fb, vb) = _keys[k + 1];
        double t = (frame - fa) / (fb - fa);
        if (va is null && vb is null)
            return auto;
        double s = _interp == "linear" ? t : t * t * (3 - 2 * t);
        if (_interp == "zoom" && va.HasValue && vb.HasValue)
            return ZoomPath(va.Value, vb.Value, s, _aspect);
        CamView a = va ?? auto, b = vb ?? auto;
        return new CamView(a.Cx + (b.Cx - a.Cx) * s, a.Cy + (b.Cy - a.Cy) * s, Math.Exp(Math.Log(a.Hh) + (Math.Log(b.Hh) - Math.Log(a.Hh)) * s));
    }

    /// <summary>
    /// van Wijk &amp; Nuij (2003) optimal pan-and-zoom path from a to b, at fraction s of its length.
    /// w is the view width in world units; rho = sqrt(2) balances zooming against panning.
    /// </summary>
    public static CamView ZoomPath(CamView a, CamView b, double s, double aspect)
    {
        double w0 = 2 * a.Hh * aspect, w1 = 2 * b.Hh * aspect;
        double dx = b.Cx - a.Cx, dy = b.Cy - a.Cy, u1 = Math.Sqrt(dx * dx + dy * dy);
        if (u1 < 1e-9 * Math.Max(w0, w1))
        {
            double h = a.Hh * Math.Pow(b.Hh / a.Hh, s);
            return new CamView(a.Cx + dx * s, a.Cy + dy * s, h);
        }
        double r2 = Rho * Rho, r4 = r2 * r2;
        double b0 = (w1 * w1 - w0 * w0 + r4 * u1 * u1) / (2 * w0 * r2 * u1);
        double b1 = (w1 * w1 - w0 * w0 - r4 * u1 * u1) / (2 * w1 * r2 * u1);
        double q0 = Math.Log(-b0 + Math.Sqrt(b0 * b0 + 1));
        double q1 = Math.Log(-b1 + Math.Sqrt(b1 * b1 + 1));
        double S = (q1 - q0) / Rho, x = s * S;
        double u = w0 / r2 * (Math.Cosh(q0) * Math.Tanh(Rho * x + q0) - Math.Sinh(q0));
        double w = w0 * Math.Cosh(q0) / Math.Cosh(Rho * x + q0);
        return new CamView(a.Cx + dx * u / u1, a.Cy + dy * u / u1, w / (2 * aspect));
    }
}
