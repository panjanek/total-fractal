using OpenTK.Mathematics;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Flows;

/// <summary>Validate a resolved recipe before allocating GPU resources. Frames are random-access for resume and previews.</summary>
internal sealed class FlowPlan
{
    private readonly FlowRecipe _r;
    private readonly Vector4 _u, _v;
    private readonly int _primary, _secondary, _exitMap, _direction;
    private readonly SectionSampling? _sampling;
    private readonly HoleLayout _layout;
    public int Count { get; }
    public int Width { get; }
    public int Height => _r.Height;
    public string Description => $"{_r.System}/{_r.Plot}, dt {_r.Dt}, " + (_sampling == null
        ? $"time {_r.Time}..{_r.ToTime ?? _r.Time}, ss {_r.Ss}"
        : $"{_sampling.Orbits} orbits x {_sampling.Hits} hits, warmup {_sampling.Warmup}");

    public FlowPlan(FlowRecipe r)
    {
        _r = r;
        Width = r.Width!.Value;
        if (Width is < 16 or > 8192) throw new CliException("Width must be 16..8192.");
        if (!double.IsFinite(r.Fps) || r.Fps <= 0 || (r.Frames != null && r.Duration != null))
            throw new CliException("Use positive fps and specify either frames or duration.");
        double count = r.Duration is double seconds ? Math.Round(r.Fps * seconds) : r.Frames ?? 1;
        if (!double.IsFinite(count) || count is < 1 or > int.MaxValue)
            throw new CliException("The duration and fps must yield a positive frame count within the integer range.");
        Count = (int)count;
        if (r.Motion is not ("linear" or "loop" or "cycle"))
            throw new CliException("Motion must be linear, loop or cycle.");
        if (Count == 1 && (r.To.Count > 0 || r.ToView != null || r.ToTime != null))
            throw new CliException("An animated take needs at least two frames. Use --frame 0 to preview its start.");
        if (r.View is not { Length: 3 } || r.View[2] <= 0 || !r.View.All(float.IsFinite) ||
            r.ToView != null && (r.ToView.Length != 3 || r.ToView[2] <= 0 || !r.ToView.All(float.IsFinite)))
            throw new CliException("Views need finite cx,cy,halfHeight with a positive half-height.");
        float dt = r.Dt!.Value;
        if (!(dt > 0 && float.IsFinite(dt)) || !r.Parameters.Values.Concat(r.To.Values).All(float.IsFinite))
            throw new CliException("Flow parameters must be finite and dt must be positive.");

        bool angleColours = r.Plot is "combined" or "deflection", holes = r.System == "black-holes",
             chain = r.System == "chain";
        int Ramp(string name) => (angleColours || holes || chain) && string.Equals(name, "cyclic", StringComparison.OrdinalIgnoreCase)
            ? ScatteringFrame.CyclicPalette : Palette(name);
        _primary = Ramp(r.Colormap!);
        if (holes)
        {
            _layout = ParseLayout(r.Layout!);
            if (r.Holes is < 1 or > BlackHoleFrame.MaxHoles || r.Holes != (BlackHoleFrame.FixedCount(_layout) ?? r.Holes))
                throw new CliException("Use 1 to 8 holes in a ring or line. A tetrahedron has 4, an octahedron 6 and a cube 8.");
            if (r.Sky is not ("camera" or "world"))
                throw new CliException("Sky must be camera or world.");
        }
        else if (r.Layout != null || r.Holes != null || r.Sky != null)
            throw new CliException("Only black-holes takes layout, holes or sky.");
        if (chain ? r.Atoms is < 3 or > ChainFrame.MaxAtoms : r.Atoms != null)
            throw new CliException("Only chain takes atoms, from 3 to 24.");
        if (r.Plot == "contact")
        {
            _exitMap = Palette(r.ExitMap!);
            (_u, _v) = Plane(r);
        }
        else if (r.U != null || r.V != null || r.ExitMap != null)
            throw new CliException("Only three-body takes u, v or exitMap.");
        else if (r.Axes != null && r.System != "scattering")
            throw new CliException("Only three-body and scattering take axes.");
        if (r.Plot == "ftle")
            _direction = r.Direction switch
            {
                "both" => 0, "forward" => 1, "backward" => -1,
                _ => throw new CliException("Direction must be forward, backward or both.")
            };
        else if (r.Direction != null)
            throw new CliException("Only double-gyre takes a direction.");

        if (r.Plot is "section" or "bifurcation")
        {
            if (r.Ss != null || r.Time != null || r.ToTime != null || r.Secondary != null)
                throw new CliException("Duffing density plots use orbits, hits and warmup. Omit ss, time, toTime and secondary.");
            _sampling = new SectionSampling(r.Orbits!.Value, r.Hits!.Value, r.Warmup!.Value, dt,
                _primary, r.Exposure!.Value, r.Gamma!.Value, r.Knee!.Value);
            // 256 fixed-point units per hit, even if all hits end up on a single pixel.
            if (_sampling.Orbits < 1 || _sampling.Hits < 1 || (long)_sampling.Orbits * _sampling.Hits > 16_000_000 ||
                _sampling.Warmup is < 0 or > 1000)
                throw new CliException("Use positive orbits and hits, at most 16 million samples, and warmup 0..1000.");
            if (!Positive(_sampling.Exposure) || !Positive(_sampling.Gamma) || !Positive(_sampling.Knee))
                throw new CliException("Exposure, gamma and knee must be positive finite numbers.");
        }
        else
        {
            if (r.Orbits != null || r.Hits != null || r.Warmup != null || r.Exposure != null || r.Gamma != null || r.Knee != null)
                throw new CliException("Only Duffing density plots take orbits, hits, warmup, exposure, gamma or knee.");
            bool single = angleColours || chain || r.Plot == "lens";
            if (single && r.Secondary != null)
                throw new CliException("This plot has one palette. The delay and capture plots take a secondary one.");
            if (!single) _secondary = Ramp(r.Secondary!);
            if (r.Ss is < 1 or > 8) throw new CliException("Use ss between 1 and 8.");
        }

        // All input constraints are preserved by linear interpolation, including the minimum drive frequency.
        Validate(Sample(0), dt);
        Validate(Sample(1), dt);
    }

    private static bool Positive(float value) => value > 0 && float.IsFinite(value);

    private void Validate(FlowFrame f, float dt)
    {
        if (f is FieldFrame field && (!Positive(field.Time) || field.Time / dt > 30000))
            throw new CliException("Use a positive integration time and at most 30000 nominal steps (time/dt).");
        switch (f)
        {
            case GyreFrame g when g.Period <= 0:
                throw new CliException("Gyre period must be positive.");
            case ThreeBodyFrame b when b.Mu is <= 0 or >= 1 || b.Radius is < .04f or >= .5f ||
                                       b.ExitRadius <= 1 + b.Radius || dt > .02f:
                throw new CliException("Use 0 < mu < 1, .04 <= radius < .5, exitRadius > 1 + radius and dt <= .02.");
            case ScatteringFrame s:
                if (s.Mu is <= 0 or >= 1 || s.Softening < .02f || s.ExitRadius <= 1 || dt > .04f)
                    throw new CliException("Use 0 < mu < 1, softening >= .02, exitRadius > 1 and dt <= .04.");
                if (s.ScanSpeed && Math.Abs(s.FixedLaunch) >= s.ExitRadius)
                    throw new CliException("Use an impact parameter strictly inside the exit circle.");
                if (!s.ScanSpeed && s.FixedLaunch <= 0)
                    throw new CliException("Entry speed must be positive.");
                break;
            case BlackHoleFrame h:
                if (h.Mass is < .001f or > 10 || h.Radius is <= 0 or > 100 || dt is < .005f or > .25f)
                    throw new CliException("Use mass .001..10, a positive radius up to 100 and dt .005..0.25.");
                if (h.ExitRadius <= Math.Max(Math.Abs(h.Distance), 2 * h.Radius))
                    throw new CliException("Use an exitRadius greater than the camera distance and twice the group radius.");
                if (h.Time <= h.ExitRadius + Math.Abs(h.Distance))
                    throw new CliException("Use a time (ray length) greater than exitRadius + distance, or no ray reaches the sky.");
                break;
            case ChainFrame c:
                if (c.Damping is < 0 or > 10 || c.BreakLength is < 1.5f or > 10 || c.Gain <= 0 || dt is < .001f or > .04f)
                    throw new CliException("Use damping 0..10, breakLength 1.5..10, a positive gain and dt .001..0.04.");
                break;
            case DuffingStabilityFrame d when d.Damping <= 0 || d.Discard is < 0 or >= 1:
                throw new CliException("Use positive damping and a discard fraction in [0,1).");
            case DuffingSectionFrame s:
                if (s.Omega <= 0 || s.Damping < 0 || s.Phase is < 0 or > 1 || (s.Bifurcation && s.Amplitude <= 0))
                    throw new CliException("Use positive omega and halfRange, non-negative damping and phase in [0,1].");
                double steps = s.StepsPerPeriod(dt);
                if (steps is < 8 or > 1024 || steps * (_sampling!.Hits + _sampling.Warmup) > 100000)
                    throw new CliException("Choose dt for 8..1024 steps per drive period and at most 100000 steps per orbit.");
                break;
        }
    }

    private static int Palette(string value) => Palettes.TryParse(value, out int id) ? id
        : throw new CliException($"Unknown palette '{value}'. Choose from {string.Join(", ", Palettes.All.Select(p => p.Name))}.");

    public static HoleLayout ParseLayout(string value) => value switch
    {
        "ring" => HoleLayout.Ring, "line" => HoleLayout.Line, "tetrahedron" => HoleLayout.Tetrahedron,
        "octahedron" => HoleLayout.Octahedron, "cube" => HoleLayout.Cube,
        _ => throw new CliException($"Unknown layout '{value}'. Choose ring, line, tetrahedron, octahedron or cube.")
    };

    private static (Vector4, Vector4) Plane(FlowRecipe r)
    {
        static Vector4 Axis(string name) => name switch
        {
            "x" => Vector4.UnitX, "y" => Vector4.UnitY, "vx" => Vector4.UnitZ, "vy" => Vector4.UnitW,
            _ => throw new CliException("Axes must be a pair from x,y,vx,vy.")
        };
        if (r.Axes != null)
        {
            string[] names = r.Axes.Split(',', StringSplitOptions.TrimEntries);
            if (r.U != null || r.V != null || names.Length != 2 || names[0] == names[1])
                throw new CliException("Give two distinct axes or two plane vectors u and v.");
            return (Axis(names[0]), Axis(names[1]));
        }
        if (r.U is not { Length: 4 } a || r.V is not { Length: 4 } b || !a.Concat(b).All(float.IsFinite))
            throw new CliException("Plane vectors u and v each need four finite values in x,y,vx,vy order.");
        var u = new Vector4(a[0], a[1], a[2], a[3]);
        var v = new Vector4(b[0], b[1], b[2], b[3]);
        if (!Positive(u.Length) || !Positive(v.Length) || Math.Abs(Vector4.Dot(u.Normalized(), v.Normalized())) >= .999999f)
            throw new CliException("Plane vectors must be nonzero and linearly independent.");
        return (u, v);
    }

    public IFlowRenderer CreateRenderer() => _sampling == null
        ? new FlowFieldRenderer(Width, Height, (FieldFrame)Sample(0), _r.Dt!.Value, _r.Ss!.Value, _primary, _secondary)
        : new DuffingSectionRenderer(Width, Height, _sampling);

    public FlowFrame At(int index)
    {
        if (index < 0 || index >= Count) throw new CliException($"Frame must be in 0..{Count - 1}.");
        return Sample(Count == 1 ? 0 : _r.Motion switch
        {
            "loop" => .5 - .5 * Math.Cos(Math.Tau * index / Count),
            "cycle" => index / (double)Count,
            _ => index / (Count - 1.0)
        });
    }

    private FlowFrame Sample(double t)
    {
        float Mix(float a, float b) => (float)((1 - t) * a + t * b);
        float P(string key) => Mix(_r.Parameters[key], _r.To.GetValueOrDefault(key, _r.Parameters[key]));
        float[] a = _r.View!, b = _r.ToView ?? a;
        var view = new Vector3(Mix(a[0], b[0]), Mix(a[1], b[1]), Mix(a[2], b[2]));
        float time = Mix(_r.Time ?? 0, _r.ToTime ?? _r.Time ?? 0);
        return _r.Plot switch
        {
            "ftle" => new GyreFrame(view, time, P("excursion"), P("amplitude"), P("period"), P("phase"), _direction),
            "contact" => new ThreeBodyFrame(view, time, P("mu"), P("radius"), P("exitRadius"),
                new Vector4(P("x"), P("y"), P("vx"), P("vy")), _u, _v, _exitMap),
            "combined" or "deflection" or "delay" => new ScatteringFrame(view, time, P("mu"), P("softening"),
                P("exitRadius"), _r.ScanSpeed, P(_r.FixedLaunchParameter), _r.Plot switch
                {
                    "delay" => ScatteringPlot.Delay, "deflection" => ScatteringPlot.Deflection, _ => ScatteringPlot.Combined
                }),
            "capture" or "lens" => new BlackHoleFrame(view, time, _layout, _r.Holes!.Value, P("mass"), P("radius"), P("spin"),
                P("distance"), P("yaw"), P("pitch"), P("roll"), P("exitRadius"), _r.Sky == "world", _r.Plot == "capture"),
            "snap" or "stretch" => new ChainFrame(view, time, _r.Atoms!.Value, P("mode"), P("mixing"), P("damping"),
                P("breakLength"), _r.Plot == "stretch" ? P("gain") : 1, _r.Plot == "stretch"),
            "stability" => new DuffingStabilityFrame(view, time, P("damping"), P("x"), P("velocity"), P("discard")),
            "section" or "bifurcation" => new DuffingSectionFrame(view,
                P(_r.Plot == "section" ? "amplitude" : "halfRange"), P("omega"), P("damping"), P("phase"), _r.Plot == "bifurcation"),
            _ => throw new InvalidOperationException("Unresolved flow recipe.")
        };
    }
}
