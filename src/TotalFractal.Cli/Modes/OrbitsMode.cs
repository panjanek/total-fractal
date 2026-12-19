using System.Diagnostics;
using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Modes;

/// <summary>The orbit (point-cloud) view of strange attractors: splat, many seeds into a density, log tone-mapped.</summary>
public sealed class OrbitsMode : ViewMode
{
    public override string Name => PathFile.PanelOrbits;
    public override RenderStyle Style => RenderStyle.Splat;
    public override MotionFamily Motions { get; } = new AttractorMotions();
    public override string[] LookFields { get; } = { "Palette", "Gamma", "Knee", "ExposureScale", "ColorBy" };
    public override string[] RenderFields { get; } = { "Transient", "Plotted", "RngSeed", "Cycles" };

    /// <summary>look.colorBy / --color-by values, in OrbitColorBy order.</summary>
    public static readonly string[] ColorByNames = { "density", "speed", "direction", "stretch" };

    public static OrbitColorBy ColorBy(string? name) => name is null ? OrbitColorBy.Density
        : (OrbitColorBy)Math.Max(0, Array.IndexOf(ColorByNames, name));

    /// <summary>ice for the plain view; spectral (no dark end) for speed and stretch; classic, a hue wheel, for direction.</summary>
    public static int DefaultPaletteFor(OrbitColorBy by) => by switch
    {
        OrbitColorBy.Speed or OrbitColorBy.Stretch => 10,
        OrbitColorBy.Direction => 4,
        _ => 6,
    };

    public override int DefaultPalette(TakeRecipe r) => DefaultPaletteFor(ColorBy(r.Look.ColorBy));

    public override void Validate(TakeRecipe r)
    {
        if (r.Look.ColorBy is { } cb && !ColorByNames.Contains(cb))
            throw new CliException($"look.colorBy must be one of {string.Join(", ", ColorByNames)} (got '{cb}').");
        if (r.Render.Cycles is not (null or "hide" or "show"))
            throw new CliException("render.cycles must be hide or show.");
        if (r.Render.Transient < 0 || r.Render.Plotted < 1)
            throw new CliException("render: transient >= 0, plotted >= 1.");
    }

    public override void ApplyLook(PathFile path, TakeRecipe r, float pointsPerPixel)
    {
        path.Render = TakeResolver.EscapeRender(r); // carries the colour map
        path.Render.MaxIterations = new RenderSettings().MaxIterations;
        path.Orbits = TakeResolver.OrbitRender(r, pointsPerPixel);
    }

    public override void Prepare(PathFile path) => path.Orbits ??= new OrbitSettings();

    public override string? ReadFrameOptions(CliArgs a, PathFile path, FrameJob job)
    {
        bool escapeOnly = a.Has("ss") || a.Has("maxiter") || a.Has("color-scale");
        job.Orbits = OrbitOutput.ReadOverrides(a, path.Orbits!);
        job.Seeds = OrbitOutput.SeedsOverride(a);
        job.ExposureScale = a.Float("exposure-scale", 1f);
        return escapeOnly ? "note: --ss, --maxiter and --color-scale are not used for orbit paths (raise --ppp for less grain)." : null;
    }

    public override IReadOnlyList<string> WriteDiagnostics(BakeResult b, string stem)
    {
        PathStrips.Orbits(b.Path, stem + "_strip.png");
        return new[] { stem + "_strip.png" };
    }

    public override float[]? AutoFrame(double[] coeffs, float aspect, out string note)
    {
        AttractorStats st = AttractorAnalysis.Analyze(coeffs, aspect, 1000, 20000, true, 4000);
        note = OrbitOutput.Describe(st);
        return st.Bounded && st.Frame.HalfHeight > 0 ? OrbitOutput.ViewArray(st.Frame) : null;
    }

    public override IModeRenderer CreateRenderer(PathFile path, FrameJob job) => new Renderer(path, job);

    public override List<Dissolves.Jump> DetectFlashes(PathFile path, FrameJob job, out int candidates)
        => Dissolves.DetectOrbits(path, job.Orbits ?? path.Orbits!, out candidates);

    public override string DescribeQuality(RenderProfile p, PathFile path) => $"{p.Ppp:G4} points per pixel";

    public override string DescribeLook(TakeRecipe r)
        => (r.Look.ColorBy is { } cb and not "density" ? $", colour by {cb}" : "") + $", gamma {EscapeMode.V(r.Look.Gamma, 1)}, knee {EscapeMode.V(r.Look.Knee, OrbitDensityRenderer.DefaultKnee)}, exposure x{EscapeMode.V(r.Look.ExposureScale, 1)}";

    public override string DescribeRender(BakeSpec spec, TakeRecipe r)
        => $"transient {spec.Transient}, plotted {spec.Plotted}, rng {spec.RngSeed}, cycles {r.Render.Cycles ?? "hide"}";

    /// <summary>
    /// Orbit frames: accumulate the density once per state; a palette cross-fade only tone-maps it again.
    /// The exposure is the bake's (smoothed along the path) times the exposure scale, or measured per
    /// frame when the path has none.
    /// </summary>
    private sealed class Renderer : IModeRenderer
    {
        private readonly OrbitDensityRenderer _r;
        private readonly OrbitSampling _s;
        private readonly OrbitSettings _os;
        private readonly int _colorMap;
        private readonly float _exposureScale;
        private byte[]? _scratch;
        private double _exposure = double.NaN;
        private readonly string _coloring = "";

        public Renderer(PathFile path, FrameJob job)
        {
            _os = job.Orbits ?? path.Orbits!;
            _colorMap = path.Render.ColorMap;
            _exposureScale = job.ExposureScale;
            _r = new OrbitDensityRenderer(job.Width, job.Height);
            _s = _os.Sampling(job.Width, job.Height, job.Seeds);

            OrbitColorBy by = ColorBy(_os.ColorBy);
            if (by == OrbitColorBy.Density)
                return;
            // One equalisation for the whole path (every chunk of a split render gets the same one), so
            // colours stay put from frame to frame. States are spread evenly over the path, mixes included.
            var sw = Stopwatch.StartNew();
            int n = path.Frames.Count, k = Math.Min(n, StatesForCalibration);
            var states = new List<(QuadraticMap, OrbitView)>();
            for (int i = 0; i < k; i++)
            {
                PathFrame f = path.Frames[(int)Math.Round(i * (n - 1) / (double)Math.Max(1, k - 1))];
                states.Add((QuadraticMap.FromArray(f.Coeffs), OrbitOutput.View(f.View)));
                if (f.Mix is { W: > 0f } m)
                    states.Add((QuadraticMap.FromArray(m.Coeffs), OrbitOutput.View(m.View)));
            }
            _r.Coloring = OrbitColoring.Calibrate(by, states, (double)job.Width / job.Height, _s);
            _coloring = _r.Coloring.Equalised
                ? $", colour by {_os.ColorBy} (equalised over {states.Count} state{(states.Count == 1 ? "" : "s")}, {_r.Coloring.Samples / 1e3:F0}k points, {sw.ElapsedMilliseconds} ms)"
                : $", colour by {_os.ColorBy}";
        }

        /// <summary>Path states the equalisation of speed and stretch is measured over.</summary>
        private const int StatesForCalibration = 16;

        public string Describe()
            => $"orbits, {_s.Seeds} seeds x {_s.Plotted} = {_s.PlottedTotal / 1e6:F0}M points, colormap {Palettes.NameOf(_colorMap)}{_coloring}";

        public void Render(FrameState state, FrameLook? look, byte[] bgra)
        {
            var (coeffs, view, exposure) = (state.Coeffs, state.View, state.Exposure);
            var map = QuadraticMap.FromArray(coeffs);
            if (look is not { } l)
            {
                _exposure = _r.Render(map, OrbitOutput.View(view), _s, (exposure ?? double.NaN) * _exposureScale, _colorMap, _os.Gamma, _os.Knee, bgra);
                return;
            }
            double used = _exposure = _r.Render(map, OrbitOutput.View(view), _s, (exposure ?? double.NaN) * l.ExposureScale, l.ColorMap, l.Gamma, l.Knee, bgra);
            if (l.Mix > 0f)
            {
                _scratch ??= new byte[bgra.Length];
                _r.Resolve(used, l.ColorMap2, l.Gamma, l.Knee, _scratch);
                Dissolves.Blend(bgra, _scratch, bgra.Length, l.Mix);
            }
        }

        public string? Stats => double.IsNaN(_exposure) ? null : $"exposure {_exposure:F1}";

        public void Dispose() => _r.Dispose();
    }
}
