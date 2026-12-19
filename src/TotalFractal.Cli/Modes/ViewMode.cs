using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;

namespace TotalFractal.Cli.Modes;

/// <summary>
/// How a mode draws. Gather: one value per pixel, computed independently (escape time), so supersampling
/// sets the quality. Splat: points are scattered into a histogram that is then tone-mapped (orbit
/// density), so the point budget (points per pixel) sets the quality.
/// </summary>
public enum RenderStyle { Gather, Splat }

/// <summary>
/// How one set of coefficients rates in a mode: whether the mode's motions can use it, a score for
/// summaries (escape score, Lyapunov exponent) and a one-line verdict for logs.
/// </summary>
public readonly record struct KeyRating(bool Usable, double Score, string Verdict);

/// <summary>
/// One path state to draw: coefficients, camera view, and the per-frame extras some modes need (the
/// orbit exposure, the turn of a parameter plane).
/// </summary>
public readonly record struct FrameState(float[] Coeffs, float[] View, float? Exposure = null, float Turn = 0f, float[]? Seeds = null,
                                        FrameAttractors? Attractors = null)
{
    /// <summary>A path frame's own state.</summary>
    public static FrameState Of(PathFrame f) => new(f.Coeffs, f.View, f.Exposure, f.Turn ?? 0f, f.Seeds, f.Attractors);

    /// <summary>The state a path frame cross-dissolves towards (its mix must be set).</summary>
    public static FrameState MixOf(PathFrame f) => new(f.Mix!.Coeffs, f.Mix.View, f.Mix.Exposure, f.Turn ?? 0f, f.Mix.Seeds, f.Mix.Attractors);
}

/// <summary>
/// Draws frames of one mode. Created once per render (it owns the GPU resources) and called for every
/// path state; the look of a frame (palette cross-fades included) is applied inside.
/// </summary>
public interface IModeRenderer : IDisposable
{
    /// <summary>What is drawn and at what quality, for the log line before rendering.</summary>
    string Describe();

    /// <summary>
    /// Render one state into <paramref name="bgra"/> (rows bottom-up) with the frame's look, or with the
    /// path file's own settings when <paramref name="look"/> is null.
    /// </summary>
    void Render(FrameState state, FrameLook? look, byte[] bgra);

    /// <summary>Numbers measured by the last render worth reporting for a still ("exposure 18.1"), or null.</summary>
    string? Stats => null;
}

/// <summary>
/// A view mode: how a frame is drawn from a map and a view, and everything recipes, bakes, checks and
/// renders need to know about that. A mode draws with its own renderer and moves with one family of
/// motions (<see cref="Motions"/>: the path builders and the usable test they steer by).
/// To add a mode: subclass this, register it in <see cref="ViewModes"/>, and list its name in the
/// SchemaEnum of <see cref="TakeRecipe.Mode"/>.
/// </summary>
public abstract class ViewMode
{
    /// <summary>The name used in recipes ("mode") and path files ("panel").</summary>
    public abstract string Name { get; }

    public abstract RenderStyle Style { get; }

    /// <summary>The motions this mode moves with, their bake and their usable test.</summary>
    public abstract MotionFamily Motions { get; }

    /// <summary>LookSpec properties this mode reads (anything else set in look is an error).</summary>
    public abstract string[] LookFields { get; }

    /// <summary>RenderSpec properties this mode reads.</summary>
    public abstract string[] RenderFields { get; }

    /// <summary>Colour map when the recipe names none.</summary>
    public abstract int DefaultPalette(TakeRecipe r);

    /// <summary>look.colorScale when the recipe gives none.</summary>
    public virtual double DefaultColorScale => TotalFractal.Rendering.Renderer.DefaultColorScale;

    /// <summary>render.maxIter when the recipe gives none.</summary>
    public virtual int DefaultMaxIter => 5000;

    /// <summary>Checks of the mode's own look and render settings, beyond which fields are allowed.</summary>
    public virtual void Validate(TakeRecipe r) { }

    /// <summary>The recipe's look and render settings, stored in the path file so 'frames' can render it alone.</summary>
    public abstract void ApplyLook(PathFile path, TakeRecipe r, float pointsPerPixel);

    /// <summary>Fill in settings an older or hand-written path file may lack (called on load).</summary>
    public virtual void Prepare(PathFile path) { }

    /// <summary>Command-line overrides of 'frames' that only this mode understands; returns a note for the user, or null.</summary>
    public virtual string? ReadFrameOptions(CliArgs a, PathFile path, FrameJob job) => null;

    /// <summary>Diagnostics written next to a bake (a thumbnail strip, sample tables); returns the files written.</summary>
    public abstract IReadOnlyList<string> WriteDiagnostics(BakeResult b, string stem);

    /// <summary>A view that frames the picture of these coefficients well, or null (with a note) when there is none.</summary>
    public abstract float[]? AutoFrame(double[] coeffs, float aspect, out string note);

    public abstract IModeRenderer CreateRenderer(PathFile path, FrameJob job);

    /// <summary>Frame steps that jump (bifurcations, orbits escaping for a frame), for cross-dissolves.</summary>
    public abstract List<Dissolves.Jump> DetectFlashes(PathFile path, FrameJob job, out int candidates);

    /// <summary>The quality part of the take's profile line ("ss 2, maxiter 5000").</summary>
    public abstract string DescribeQuality(RenderProfile p, PathFile path);

    /// <summary>'recipe check': the look settings after the palette name.</summary>
    public abstract string DescribeLook(TakeRecipe r);

    /// <summary>'recipe check': the render settings.</summary>
    public abstract string DescribeRender(BakeSpec spec, TakeRecipe r);
}

/// <summary>The registered modes.</summary>
public static class ViewModes
{
    public static readonly EscapeMode Escape = new();
    public static readonly OrbitsMode Orbits = new();
    public static readonly SliceMode Slice = new();
    public static readonly LyapunovMode Lyapunov = new();

    public static readonly GhostMode Ghost = new();
    public static readonly BasinsMode Basins = new();

    public static readonly IReadOnlyList<ViewMode> All = new ViewMode[] { Escape, Orbits, Slice, Lyapunov, Ghost, Basins };

    public static IEnumerable<string> Names => All.Select(m => m.Name);

    public static ViewMode? Find(string? name) => All.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

    public static ViewMode Get(string? name)
        => Find(name) ?? throw new CliException($"unknown mode '{name}' ({string.Join(", ", Names)}).");
}
