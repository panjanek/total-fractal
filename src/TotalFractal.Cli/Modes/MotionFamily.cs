using TotalFractal.Cli.Output;
using TotalFractal.Cli.Recipes;
using TotalFractal.Cli.Search;
using TotalFractal.Model;

namespace TotalFractal.Cli.Modes;

/// <summary>
/// Inputs of a bake that a motion family owns; they go into the bake hash. Pace and RepairPasses are the
/// keyframe defaults (share of visual vs. parameter speed, waypoint repair passes).
/// </summary>
public readonly record struct BakeInputs(int ScoreMaxIter, int Transient, int Plotted, uint RngSeed, double Pace = 0.75, int RepairPasses = 6);

/// <summary>
/// A family of motions: the motion types a mode offers, the path builders that bake them, and the test
/// those builders steer by (what counts as usable, how a key rates). Escape-like views move with the
/// escape family (spline through keys, paced and repaired by the escape score); attractor views with the
/// attractor family (walks, loops and tours that keep a strange attractor alive).
/// </summary>
public abstract class MotionFamily
{
    /// <summary>Motion type -> the MotionSpec properties it reads (anything else set is an error).</summary>
    public abstract IReadOnlyDictionary<string, string[]> Types { get; }

    /// <summary>The coefficients a curve is drawn over when the recipe gives no motion.base (null = required).</summary>
    public virtual KeySpec? DefaultCurveBase => null;

    /// <summary>Points per turn a curve is sampled into (0 = evaluated exactly at every frame).</summary>
    public virtual int CurveSamples(ShapeSpec shape) => 0;

    /// <summary>Family-specific motion checks.</summary>
    public virtual void Validate(TakeRecipe r) { }

    public abstract BakeInputs Inputs(TakeRecipe r);

    public abstract BakeResult Bake(BakeSpec spec, Action<string> log);

    /// <summary>Rate coefficient sets the way the bake will (keys, points along a curve).</summary>
    public abstract IReadOnlyList<KeyRating> Rate(IReadOnlyList<double[]> coeffs, BakeSpec spec);

    /// <summary>'recipe check': one line on the points along a curve.</summary>
    public abstract string ShapeSummary(IReadOnlyList<KeyRating> ratings, BakeSpec spec);

    /// <summary>'recipe check': a warning when keys are not usable, or null when this family does not need them to be.</summary>
    public virtual string? UnusableKeysHint(int count, BakeSpec spec) => null;
}

/// <summary>Keyframe splines, curves and static views, paced and repaired by the escape score.</summary>
public sealed class EscapeMotions : MotionFamily
{
    public override IReadOnlyDictionary<string, string[]> Types { get; } = new Dictionary<string, string[]>
    {
        ["keyframes"] = new[] { "Candidates", "Base", "Keys", "Closed", "Spline", "Pace", "Dead", "RepairPasses", "ScoreMaxIter", "Ease", "EaseTime", "Dims" },
        ["curve"] = new[] { "Candidates", "Base", "Dims", "Shape", "Pace", "ScoreMaxIter" },
        ["static"] = new[] { "Candidates", "Base", "Start", "ScoreMaxIter" },
        ["morph"] = new[] { "Blend", "Radius", "Angle", "ScoreMaxIter" },
    };

    public override KeySpec? DefaultCurveBase => new() { Ref = "z2" };

    public override int CurveSamples(ShapeSpec shape) => shape.Samples ?? 48;

    public override BakeInputs Inputs(TakeRecipe r) => new(r.Motion.ScoreMaxIter ?? 2000, 0, 0, 0);

    public override BakeResult Bake(BakeSpec spec, Action<string> log) => Baker.BakeEscape(spec, log);

    public override IReadOnlyList<KeyRating> Rate(IReadOnlyList<double[]> coeffs, BakeSpec spec)
    {
        using var scorer = new Scorer(spec.Aspect, maxIterations: spec.ScoreMaxIter);
        var ev = scorer.Evaluate(coeffs.Select(c => PolyMap.FromArray(c.Select(v => (float)v).ToArray())).ToList());
        return ev.Select(e => new KeyRating(e.Score >= spec.Dead, e.Score,
            $"score {e.Score:F2} ({e.Metrics.Family}){(e.Score < spec.Dead ? " - below the dead threshold" : "")}")).ToList();
    }

    public override string ShapeSummary(IReadOnlyList<KeyRating> ratings, BakeSpec spec)
        => $"score min {ratings.Min(e => e.Score):F2}, mean {ratings.Average(e => e.Score):F2} at {ratings.Count} points" +
           (ratings.Count(e => !e.Usable) is int dead and > 0 ? $" ({dead} below the dead threshold)" : "");
}

/// <summary>Walks, loops, tours, curves and static views that keep a strange attractor alive.</summary>
public sealed class AttractorMotions : MotionFamily
{
    public override IReadOnlyDictionary<string, string[]> Types { get; } = new Dictionary<string, string[]>
    {
        ["walk"] = new[] { "Candidates", "Base", "Start", "Speed", "Jitter", "MinFill", "MinLyapunov", "Dims" },
        ["loop"] = new[] { "Candidates", "Base", "Start", "Planes", "Scale", "MinFill", "MinLyapunov", "Dims" },
        ["tour"] = new[] { "Candidates", "Base", "Keys", "Speed", "Jitter", "MinFill", "MinLyapunov", "Xfade", "Dims" },
        ["curve"] = new[] { "Candidates", "Base", "Dims", "Shape", "MinFill", "MinLyapunov" },
        ["static"] = new[] { "Candidates", "Base", "Start" },
    };

    public override void Validate(TakeRecipe r)
    {
        MotionSpec m = r.Motion;
        if (m.Type != "curve")
            return;
        if (m.Shape is null)
            throw new CliException($"an {r.Mode} curve needs motion.shape (e.g. {{\"type\": \"circle\", \"radius\": 0.05}}).");
        if (m.Shape.Samples != null)
            throw new CliException($"motion.shape.samples is for escape mode (curves in {r.Mode} mode are computed every frame).");
    }

    public override BakeInputs Inputs(TakeRecipe r) => new(0, r.Render.Transient ?? 60, r.Render.Plotted ?? 100, r.Render.RngSeed ?? 12345);

    public override BakeResult Bake(BakeSpec spec, Action<string> log) => Baker.BakeOrbits(spec, log);

    public override IReadOnlyList<KeyRating> Rate(IReadOnlyList<double[]> coeffs, BakeSpec spec)
        => coeffs.Select(c =>
        {
            AttractorStats st = AttractorAnalysis.Quick(c, spec.Aspect);
            return new KeyRating(st.Bounded && st.Chaotic, st.Lyapunov, OrbitOutput.Describe(st));
        }).ToList();

    public override string ShapeSummary(IReadOnlyList<KeyRating> ratings, BakeSpec spec)
    {
        int chaotic = ratings.Count(r => r.Usable);
        return $"{chaotic} of {ratings.Count} points along it are strange attractors" +
               (chaotic < ratings.Count ? " (the rest render as dots or cycles; dissolves cover sudden pops)" : "");
    }

    public override string? UnusableKeysHint(int count, BakeSpec spec)
        => spec.Motion == "static" ? null
            : $"  ! {count} key(s) are not strange attractors: walks, loops and tours need chaotic keys (search --mode attractor).";
}
