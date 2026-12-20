using OpenTK.Mathematics;
using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;
using TotalFractal.Cli.Search;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Modes;

/// <summary>The escape-time view of the map (Julia-like): gather, one escape count per sample.</summary>
public sealed class EscapeMode : ViewMode
{
    public override string Name => PathFile.PanelEscape;
    public override RenderStyle Style => RenderStyle.Gather;
    public override MotionFamily Motions { get; } = new EscapeMotions();
    public override string[] LookFields { get; } = { "Palette", "ColorScale", "Edge" };
    public override string[] RenderFields { get; } = { "MaxIter" };

    public override int DefaultPalette(TakeRecipe r) => 3; // magma

    public override void Validate(TakeRecipe r) => TakeResolver.EscapeEdge(r.Look.Edge, "look.edge");

    public override void ApplyLook(PathFile path, TakeRecipe r, float pointsPerPixel) => path.Render = TakeResolver.EscapeRender(r);

    public override IReadOnlyList<string> WriteDiagnostics(BakeResult b, string stem)
    {
        using var scorer = new Scorer(b.Spec.Aspect, maxIterations: b.Spec.ScoreMaxIter);
        PathStrips.Escape(scorer, b.Path, stem + "_strip.png");
        if (b.Dense is null)
            return new[] { stem + "_strip.png" };
        PathBuilder.WriteDenseCsv(stem + "_dense.csv", b.Dense);
        return new[] { stem + "_strip.png", stem + "_dense.csv" };
    }

    public override float[]? AutoFrame(double[] coeffs, float aspect, out string note)
    {
        using var scorer = new Scorer(aspect);
        ScoredView sv = scorer.Evaluate(new[] { PolyMap.FromArray(coeffs.Select(v => (float)v).ToArray()) })[0];
        note = sv.Metrics.ToString() ?? "";
        return new[] { sv.Center.X, sv.Center.Y, sv.HalfHeight };
    }

    public override IModeRenderer CreateRenderer(PathFile path, FrameJob job) => new Renderer(path.Render, job);

    public override List<Dissolves.Jump> DetectFlashes(PathFile path, FrameJob job, out int candidates)
        => Dissolves.Detect(path, path.Render.MaxIterations, out candidates);

    public override string DescribeQuality(RenderProfile p, PathFile path) => $"ss {p.Ss}, maxiter {path.Render.MaxIterations}";

    public override string DescribeLook(TakeRecipe r) => $", colour scale {V(r.Look.ColorScale, TotalFractal.Rendering.Renderer.DefaultColorScale)}" +
                                                         (TakeResolver.EscapeEdge(r.Look.Edge, "look.edge") is { } e ? $", edges {e}" : "");

    public override string DescribeRender(BakeSpec spec, TakeRecipe r) => $"maxiter {V(r.Render.MaxIter, 5000)}";

    internal static string V(ValueCurve? v, double def) => v?.ToString() ?? def.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Escape frames through the GUI renderer; a palette cross-fade renders the state twice.</summary>
    private sealed class Renderer : IModeRenderer
    {
        private readonly FrameRenderer _r;
        private readonly RenderSettings _s;
        private readonly int _ss;
        private byte[]? _scratch;

        public Renderer(RenderSettings s, FrameJob job)
        {
            _s = s;
            _ss = job.Ss;
            _r = new FrameRenderer(job.Width, job.Height);
            _r.Configure(s, job.Ss);
        }

        public string Describe() => $"ss {_ss}, maxiter {_s.MaxIterations}" + (_s.Edge is { } e ? $", edges {e}" : "");

        public void Render(FrameState state, FrameLook? look, byte[] bgra)
        {
            var map = PolyMap.FromArray(state.Coeffs);
            float[] view = state.View;
            var center = new Vector2(view[0], view[1]);
            if (look is not { } l)
            {
                _r.Render(map, center, view[2], bgra);
                return;
            }
            _r.SetLook(l.MaxIter, l.ColorMap, l.ColorScale);
            _r.Render(map, center, view[2], bgra);
            if (l.Mix > 0f)
            {
                _scratch ??= new byte[bgra.Length];
                _r.SetLook(l.MaxIter, l.ColorMap2, l.ColorScale);
                _r.Render(map, center, view[2], _scratch);
                Dissolves.Blend(bgra, _scratch, bgra.Length, l.Mix);
            }
        }

        public void Dispose() => _r.Dispose();
    }
}
