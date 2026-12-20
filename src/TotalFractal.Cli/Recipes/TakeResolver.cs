using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TotalFractal.Cli.Modes;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Recipes;

/// <summary>
/// A key with its coefficients looked up: label, coefficients, pinned time, camera view, and (keyframes)
/// hold seconds and ease. Hold and ease are left out of the JSON when unset, so recipes without them
/// keep the hash they had before these existed.
/// </summary>
public sealed record ResolvedKey(string Id, double[] Coeffs, double? T, ResolvedView? View,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Hold = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Ease = null);

/// <summary>A curve motion: a shape in two coefficients over fixed base coefficients.</summary>
public sealed record ResolvedCurve(string Type, double Scale, double Cx, double Cy, double Radius, double Turns,
                                   double Start, int Samples, double[] Base)
{
    /// <summary>Whole turns make a seamless loop.</summary>
    [JsonIgnore]
    public bool Closed => Math.Abs(Turns) >= 1 && Math.Abs(Turns - Math.Round(Turns)) < 1e-9;

    /// <summary>The shape at angle theta (radians) in its two coefficients.</summary>
    public (double u, double v) At(double theta) => Type == "circle"
        ? (Cx + Radius * Math.Cos(theta), Cy + Radius * Math.Sin(theta))
        : (Scale * (Math.Cos(theta) / 2 - Math.Cos(2 * theta) / 4), Scale * (Math.Sin(theta) / 2 - Math.Sin(2 * theta) / 4));

    /// <summary>Angle at fraction s (0..1) of the take.</summary>
    public double Theta(double s) => (Start + 360 * Turns * s) * Math.PI / 180;

    public double[] Coeffs(int[] dims, double theta)
    {
        var c = (double[])Base.Clone();
        (c[dims[0]], c[dims[1]]) = At(theta);
        return c;
    }

    public string Describe(int[] dims)
        => (Type == "circle" ? $"circle r {Radius:G3} around ({Cx:G4}, {Cy:G4})" : $"cardioid x{Scale:G3}") +
           $" in a{dims[0] + 1}/a{dims[1] + 1}, {Turns:G3} turn{(Math.Abs(Turns) == 1 ? "" : "s")} from {Start:G3} deg";
}

/// <summary>A view in world units, or "follow the auto camera".</summary>
/// <summary>
/// The plane of a slice or lyapunov take: the directions of u and v (and where they turn to), the turn over
/// the take in degrees, the auto camera's half-height and the orbit start (null = each map's critical point).
/// </summary>
public sealed record ResolvedPlane(string Label, double[] U, double[] V, double[]? TowardU, double[]? TowardV,
                                   ValueCurve Turn, double Span, double[]? Start,
                                   [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Critical = null)
{
    public TotalFractal.Model.CoefficientPlane Geometry() => new(U, V, TowardU, TowardV);
}

/// <summary>
/// The ghost push of a take: the direction ("auto" is chosen at the bake), the median escape to push to
/// (or a fixed push), and the orbits drawn (they set the bake's framing and exposure).
/// </summary>
public sealed record ResolvedGhost(string Along, ValueCurve Escape, ValueCurve? Push, int MaxIter, int MinEscape);

public sealed record ResolvedView(bool Auto, double Cx, double Cy, double Hh)
{
    public CamView? ToCam() => Auto ? null : new CamView(Cx, Cy, Hh);
}

public sealed record ResolvedCameraKey(double T, ResolvedView View);

/// <summary>
/// Everything that shapes a bake, resolved and with every default filled in. Its JSON hash decides
/// whether an existing bake is still current, so writing a default out explicitly, reformatting the
/// recipe or changing the look never re-bakes, while changing a key's coefficients (even through a
/// regenerated candidates file) does.
/// </summary>
public sealed class BakeSpec
{
    public int Format { get; init; } = 1;
    public string Mode { get; init; } = "";
    public string Motion { get; init; } = "";
    public double Duration { get; init; }
    public int Frames { get; init; }
    public double Fps { get; init; }
    public float Aspect { get; init; }
    public int Seed { get; init; }
    public List<ResolvedKey> Keys { get; init; } = new();

    // escape keyframes / static
    public bool Closed { get; init; }
    public string Spline { get; init; } = "catmull-rom";
    public double Alpha { get; init; }
    public double Pace { get; init; }
    public double Dead { get; init; }
    public int RepairPasses { get; init; }
    public int ScoreMaxIter { get; init; }

    // orbits (attractor motions and their sampling)
    public ValueCurve Speed { get; init; } = 0.15;
    public double Jitter { get; init; }
    public double? MinFill { get; init; }
    public double? MinLyapunov { get; init; }
    public int Planes { get; init; }
    public double Scale { get; init; }
    public double Xfade { get; init; }
    public int Transient { get; init; }
    public int Plotted { get; init; }
    public uint RngSeed { get; init; }

    // camera
    public double CamSmooth { get; init; }
    public ValueCurve Zoom { get; init; } = 1.0;
    public string Interp { get; init; } = "smooth";
    public List<ResolvedCameraKey> CameraKeys { get; init; } = new();
    public bool AutoKeysForViewless { get; init; }

    // phase-2 additions: left out of the JSON when unused so older recipes keep their hash
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? EaseTime { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? Dims { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ResolvedCurve? Curve { get; init; }

    // phase-4 additions, likewise
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ResolvedPlane? Plane { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ResolvedGhost? Ghost { get; init; }

    // phase C (cubic maps), likewise
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ResolvedMorph? Morph { get; init; }

    /// <summary>Frame position of the end of the timeline: the last frame, or one past it for seamless loops.</summary>
    [JsonIgnore]
    public double EndFrame => Closed || Motion == "loop" ? Frames : Frames - 1;

    /// <summary>The curve's coefficient pair (default a1, a7: the c of z^2 + c).</summary>
    [JsonIgnore]
    public int[] CurveDims => Dims ?? new[] { 0, 6 };

    /// <summary>Seconds -> frame position: frame f shows time f / fps (t = duration clamps to the end of the timeline).</summary>
    public double FrameOf(double t) => Math.Min(t * Fps, EndFrame);

    public CameraPlan CameraPlan()
    {
        var frameKeys = CameraKeys.Select(k => (FrameOf(k.T), k.View.ToCam())).ToList();
        var keyKeys = new List<(int, CamView?)>();
        bool anyKeyView = Keys.Any(k => k.View != null);
        for (int i = 0; i < Keys.Count; i++)
            if (Keys[i].View != null)
                keyKeys.Add((i, Keys[i].View!.ToCam()));
            else if (anyKeyView && AutoKeysForViewless)
                keyKeys.Add((i, null));
        return new CameraPlan { Zoom = Zoom, Fps = Fps, Interp = Interp, Aspect = Aspect, FrameKeys = frameKeys, KeyframeKeys = keyKeys };
    }

    private static readonly JsonSerializerOptions HashJson = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public string Hash()
    {
        byte[] h = SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, HashJson)));
        return Convert.ToHexString(h, 0, 8).ToLowerInvariant();
    }
}

/// <summary>Checks a recipe, looks up its keys and fills in defaults (<see cref="BakeSpec"/>, look settings).</summary>
public static class TakeResolver
{
    /// <summary>Validate and resolve. Relative candidate files are resolved against <paramref name="baseDir"/>.</summary>
    public static BakeSpec Resolve(TakeRecipe r, string baseDir)
    {
        Validate(r);
        MotionSpec m = r.Motion;
        ViewMode mode = ViewModes.Get(r.Mode);
        BakeInputs inputs = mode.Motions.Inputs(r);
        float aspect = RecipeFile.ParseAspect(r.Aspect);
        int frames = (int)Math.Round(r.Duration * r.Fps);
        var lookup = new KeyLookup(baseDir, m.Candidates, MapFamily.TryByName(r.Family));
        bool curve = m.Type == "curve";
        KeySpec? baseSpec = m.Base ?? (curve ? mode.Motions.DefaultCurveBase : null);
        double[]? baseCoeffs = baseSpec is null ? null : lookup.Coeffs(baseSpec, "motion.base", null);
        int[]? dims = m.Dims is null ? null : Dims(m.Dims);

        List<KeySpec> keySpecs = m.Keys ?? (m.Start is null ? new List<KeySpec>() : new List<KeySpec> { m.Start });
        var keys = keySpecs.Select((k, i) =>
        {
            string? ease = k.Ease ?? (k.Hold > 0 ? "inout" : m.Ease);
            return new ResolvedKey(
                k.Id ?? lookup.DefaultId(k, i),
                lookup.Coeffs(k, $"motion key {i + 1}", baseCoeffs),
                k.T,
                k.View is null ? null : View(k.View, aspect, $"motion key {i + 1} view"),
                k.Hold is > 0 ? k.Hold : null,
                ease is null or "none" ? null : ease);
        }).ToList();
        CheckPins(r, keys);

        // A morph has no keys: its first frame stands in for one (recipe check rates it, the path names it).
        ResolvedMorph? morph = m.Type != "morph" ? null : new ResolvedMorph(
            m.Blend ?? new ValueCurve { T = new[] { 0, (frames - 1) / r.Fps }, V = new[] { 0.0, 1.0 } },
            m.Radius ?? 0.97, m.Angle ?? 90.0);
        if (morph != null)
            keys.Add(new ResolvedKey("morph start", morph.Coeffs(1, r.Fps)[0], null, null));

        // One map family per take: the keys and the base have the same number of coefficients (with a
        // recipe family, the lookup has lifted them to it). Lifted keys are longer, so a cubic take's bake
        // hash differs from its quadratic twin's without a family field in the spec.
        IEnumerable<int> counts = keys.Select(k => k.Coeffs.Length);
        if (baseCoeffs is not null)
            counts = counts.Append(baseCoeffs.Length);
        if (counts.Distinct().Count() > 1)
            throw new CliException($"motion: the keys mix map families ({string.Join(" and ", counts.Distinct().Select(n => MapFamily.ForCount(n).Name))}); " +
                                   $"set the family to {MapFamily.ForCount(counts.Max()).Name} (\"family\" in a recipe, --family for path) to lift the others to it.");
        int count = Coeffs.SameCount(counts, "motion", MapFamily.TryByName(r.Family)?.Count ?? MapFamily.Quadratic.Count);
        if (dims?.FirstOrDefault(i => i >= count, -1) is int bad and >= 0)
            throw new CliException($"motion.dims: a{bad + 1}, but the take's maps have only {count} coefficients (a1..a{count}).");

        ResolvedCurve? rc = null;
        if (curve)
        {
            if (baseCoeffs is null)
                throw new CliException($"a curve motion in {r.Mode} mode needs motion.base (the attractor the shape is drawn around).");
            ShapeSpec sh = m.Shape ?? new ShapeSpec();
            int[] cd = dims ?? new[] { 0, 6 };
            double[] center = sh.Center ?? new[] { baseCoeffs[cd[0]], baseCoeffs[cd[1]] };
            rc = new ResolvedCurve(sh.Type, sh.Type == "cardioid" ? sh.Scale ?? 0.98 : 0, sh.Type == "circle" ? center[0] : 0,
                sh.Type == "circle" ? center[1] : 0, sh.Radius ?? 0, sh.Turns, sh.Start, mode.Motions.CurveSamples(sh), baseCoeffs);
        }

        var camKeys = new List<ResolvedCameraKey>();
        CameraSpec c = r.Camera;
        if (c.Type == "fixed")
            camKeys.Add(new ResolvedCameraKey(0, View(c.View!, aspect, "camera.view")));
        foreach (var (k, i) in (c.Keys ?? new List<CameraKey>()).Select((k, i) => (k, i)))
        {
            if (k.T < 0 || k.T > r.Duration)
                throw new CliException($"camera key {i + 1}: t must be within 0..{r.Duration} s.");
            camKeys.Add(new ResolvedCameraKey(k.T, View(k.View, aspect, $"camera key {i + 1} view")));
        }

        return new BakeSpec
        {
            Mode = r.Mode,
            Motion = m.Type,
            Duration = r.Duration,
            Frames = frames,
            Fps = r.Fps,
            Aspect = aspect,
            Seed = r.Seed,
            Keys = keys,
            Closed = rc?.Closed ?? m.Closed ?? false,
            Spline = m.Spline?.Type ?? "catmull-rom",
            Alpha = m.Spline?.Alpha ?? 0.5,
            Pace = m.Pace ?? inputs.Pace,
            Dead = m.Dead ?? 0.2,
            RepairPasses = curve ? 0 : m.RepairPasses ?? inputs.RepairPasses,
            ScoreMaxIter = inputs.ScoreMaxIter,
            Speed = m.Speed ?? 0.15,
            EaseTime = keys.Any(k => k.Ease != null) ? m.EaseTime ?? 1 : null,
            Dims = dims,
            Curve = rc,
            Jitter = m.Jitter ?? 0.08,
            MinFill = m.MinFill,
            MinLyapunov = m.MinLyapunov,
            Planes = m.Planes ?? 12,
            Scale = m.Scale ?? 0.9,
            Xfade = m.Xfade ?? 1,
            Transient = inputs.Transient,
            Plotted = inputs.Plotted,
            RngSeed = inputs.RngSeed,
            CamSmooth = c.Smooth,
            Zoom = c.Zoom,
            Interp = c.Interp,
            CameraKeys = camKeys,
            AutoKeysForViewless = c.Type == "auto",
            Plane = mode is PlaneMode pm ? pm.ResolvePlane(r, count) : null,
            Ghost = mode is GhostMode gm ? gm.ResolveGhost(r) : null,
            Morph = morph,
        };
    }

    /// <summary>Escape view render settings (look + iterations) with defaults.</summary>
    public static RenderSettings EscapeRender(TakeRecipe r) => new()
    {
        MaxIterations = (int)Math.Round(r.Render.MaxIter?.At(0) ?? 5000),
        ColorMap = Palette(r),
        ColorScale = (float)(r.Look.ColorScale?.At(0) ?? Renderer.DefaultColorScale),
        Edge = EscapeEdge(r.Look.Edge, "look.edge"),
    };

    /// <summary>Escape edges: "sharp" (or null) -> null, "soft" -> "soft".</summary>
    public static string? EscapeEdge(string? name, string what) => name?.Trim().ToLowerInvariant() switch
    {
        null or "sharp" => null,
        "soft" => "soft",
        _ => throw new CliException($"{what} in escape mode must be sharp or soft (got '{name}')."),
    };

    /// <summary>Orbit view settings (look + sampling) with defaults and the given point budget.</summary>
    public static OrbitSettings OrbitRender(TakeRecipe r, float pointsPerPixel) => new()
    {
        PointsPerPixel = pointsPerPixel,
        Transient = r.Render.Transient ?? 60,
        Plotted = r.Render.Plotted ?? 100,
        Gamma = (float)(r.Look.Gamma?.At(0) ?? 1),
        Knee = (float)(r.Look.Knee?.At(0) ?? OrbitDensityRenderer.DefaultKnee),
        RngSeed = r.Render.RngSeed ?? 12345,
        HideCycles = r.Render.Cycles != "show",
        ColorBy = r.Look.ColorBy is null or "density" ? null : r.Look.ColorBy,
    };

    /// <summary>The colour map at the start of the take.</summary>
    public static int Palette(TakeRecipe r) => r.Look.Palette is null ? DefaultPalette(r) : r.Look.Palette.Ids()[0];

    public static int DefaultPalette(TakeRecipe r) => ViewModes.Get(r.Mode).DefaultPalette(r);

    /// <summary>"a1".."aN" -> coefficient indices (N = the most coefficients of any family; checked against the take's maps later).</summary>
    public static int[] Dims(List<string> names)
    {
        int max = MapFamily.MaxCount;
        var d = names.Select(n => n.Length >= 2 && (n[0] is 'a' or 'A') && int.TryParse(n[1..], out int i) && i >= 1 && i <= max
            ? i - 1 : throw new CliException($"motion.dims: '{n}' is not a coefficient name (a1..a{max}).")).ToArray();
        if (d.Distinct().Count() != d.Length)
            throw new CliException("motion.dims: a coefficient is listed twice.");
        if (d.Length == 0)
            throw new CliException("motion.dims: list at least one coefficient.");
        return d;
    }

    public static void Validate(TakeRecipe r)
    {
        if (r.Version != 1)
            throw new CliException($"version {r.Version} is not supported (this tfractal reads version 1).");
        if (ViewModes.All.FirstOrDefault(v => v.Name == r.Mode) is not { } mode)
            throw new CliException($"mode must be one of: {string.Join(", ", ViewModes.Names)} (got '{r.Mode}').");
        if (r.Duration <= 0 || r.Fps <= 0)
            throw new CliException("duration and fps must be positive.");
        if (Math.Round(r.Duration * r.Fps) < 2)
            throw new CliException("A take needs at least 2 frames (duration x fps).");
        RecipeFile.ParseAspect(r.Aspect);
        if (r.Family != null && MapFamily.TryByName(r.Family) is null)
            throw new CliException($"family must be one of: {MapFamily.NamesText} (got '{r.Family}').");

        MotionSpec m = r.Motion;
        IReadOnlyDictionary<string, string[]> types = mode.Motions.Types;
        if (!types.ContainsKey(m.Type))
            throw new CliException(ViewModes.All.Any(v => v.Motions.Types.ContainsKey(m.Type))
                ? $"motion '{m.Type}' is not available in {r.Mode} mode (" +
                  string.Join("; ", ViewModes.All.Select(v => $"{v.Name}: {string.Join(", ", v.Motions.Types.Keys)}")) + ")."
                : $"motion.type must be one of: {string.Join(", ", types.Keys)} for {r.Mode} mode (got '{m.Type}').");
        OnlyFields(m, types[m.Type], "motion", $"a {m.Type} motion in {r.Mode} mode", "Type");
        OnlyFields(r.Look, mode.LookFields, "look", $"{r.Mode} mode");
        OnlyFields(r.Render, mode.RenderFields, "render", $"{r.Mode} mode");
        if (r.Plane != null && mode is not PlaneMode)
            throw new CliException($"plane is for the slice and lyapunov modes, not {r.Mode}.");
        if (r.Ghost != null && mode is not GhostMode)
            throw new CliException($"ghost is for the ghost mode, not {r.Mode}.");

        bool many = m.Type is "keyframes" or "tour";
        if (many && (m.Keys is null || m.Keys.Count < 2))
            throw new CliException($"a {m.Type} motion needs motion.keys with at least 2 keys.");
        if (!many && m.Type is not ("curve" or "morph") && m.Start is null)
            throw new CliException($"a {m.Type} motion needs motion.start.");
        if (m.Type == "morph")
        {
            if (MapFamily.TryByName(r.Family) is { } fam && fam != MapFamily.Cubic)
                throw new CliException($"a morph turns z^2 + c into z^3 + c: its maps are cubic (family {r.Family}; leave it out or set it to cubic).");
            m.Blend?.Validate("motion.blend", 0, 1);
            m.Radius?.Validate("motion.radius", 0, 1);
            m.Angle?.Validate("motion.angle", -36000, 36000);
        }
        var allKeys = (m.Keys ?? new List<KeySpec>()).Append(m.Start).Where(k => k != null).Select((k, i) => (k: k!, i)).ToList();
        foreach (var (k, i) in allKeys)
        {
            string what = m.Keys != null ? $"motion key {i + 1}" : "motion.start";
            if ((k.Hold != null || k.Ease != null) && m.Type != "keyframes")
                throw new CliException($"{what}: hold and ease are for keyframes motions (walk and tour speed can be a curve instead).");
            if (k.Hold < 0)
                throw new CliException($"{what}: hold must be >= 0 seconds.");
            if (k.Ease != null && !MotionSpec.KeyEases.Contains(k.Ease))
                throw new CliException($"{what}: ease must be one of {string.Join(", ", MotionSpec.KeyEases)} (got '{k.Ease}').");
            if (k.Set != null)
                Dims(k.Set.Keys.ToList());
        }
        if (m.Ease != null && !MotionSpec.KeyEases.Contains(m.Ease))
            throw new CliException($"motion.ease must be one of {string.Join(", ", MotionSpec.KeyEases)} (got '{m.Ease}').");
        if (m.EaseTime <= 0)
            throw new CliException("motion.easeTime must be positive.");
        int[]? dims = m.Dims is null ? null : Dims(m.Dims);
        if (m.Type == "loop" && dims?.Length < 2)
            throw new CliException("motion.dims: a loop needs at least 2 coefficients (it turns in a plane).");
        mode.Motions.Validate(r);
        if (m.Type == "curve")
        {
            if (dims != null && dims.Length != 2)
                throw new CliException("motion.dims: a curve is drawn in exactly 2 coefficients.");
            ShapeSpec sh = m.Shape ?? new ShapeSpec();
            if (sh.Type is not ("cardioid" or "circle"))
                throw new CliException($"motion.shape.type must be cardioid or circle (got '{sh.Type}').");
            if (sh.Type == "circle" && sh.Radius is not > 0)
                throw new CliException("motion.shape: a circle needs radius > 0.");
            if (sh.Type == "cardioid" && (sh.Radius != null || sh.Center != null))
                throw new CliException("motion.shape: radius and center are for circles (a cardioid has scale).");
            if (sh.Type == "circle" && sh.Scale != null)
                throw new CliException("motion.shape: scale is for cardioids (a circle has center and radius).");
            if (sh.Center is { Length: not 2 })
                throw new CliException("motion.shape.center is [u, v] in the two coefficients.");
            if (sh.Scale <= 0 || sh.Turns == 0 || sh.Samples < 4)
                throw new CliException("motion.shape: scale > 0, turns not 0, samples >= 4.");
        }
        else if (m.Shape != null)
            throw new CliException($"motion.shape is only used by curve motions (type is '{m.Type}').");
        if (m.Spline != null && (m.Spline.Type is not ("catmull-rom" or "linear") || m.Spline.Alpha is < 0 or > 1))
            throw new CliException("motion.spline: type catmull-rom or linear, alpha 0..1.");
        if (m.Pace is < 0 or > 1 || m.RepairPasses < 0 || m.ScoreMaxIter < 1 || m.Jitter < 0 ||
            m.Planes < 1 || m.Scale is <= 0 or > 1 || m.Xfade < 0 || m.MinFill < 0)
            throw new CliException("motion: pace 0..1, repairPasses >= 0, scoreMaxIter >= 1, jitter >= 0, planes >= 1, scale 0..1, xfade >= 0, minFill >= 0.");
        if (m.Speed != null)
        {
            m.Speed.Validate("motion.speed", 0, double.MaxValue);
            if (m.Speed.Max <= 0)
                throw new CliException("motion.speed must be above 0 somewhere (it is coefficient units per second).");
        }

        CameraSpec c = r.Camera;
        if (c.Type is not ("auto" or "keys" or "fixed"))
            throw new CliException($"camera.type must be auto, keys or fixed (got '{c.Type}').");
        if (c.Interp is not ("smooth" or "linear" or "zoom"))
            throw new CliException($"camera.interp must be smooth, linear or zoom (got '{c.Interp}').");
        if (c.Smooth < 0)
            throw new CliException("camera.smooth must be >= 0.");
        c.Zoom.Validate("camera.zoom", 0, double.MaxValue, minExclusive: true);
        bool keyViews = (m.Keys ?? new List<KeySpec>()).Append(m.Start).Any(k => k?.View != null);
        switch (c.Type)
        {
            case "keys" when (c.Keys is null || c.Keys.Count == 0) && !keyViews:
                throw new CliException("camera type 'keys' needs camera.keys (or views on the motion keys).");
            case "fixed" when c.View is null || c.View.Auto:
                throw new CliException("camera type 'fixed' needs camera.view (not \"auto\").");
        }
        if (c.Keys != null && c.Type != "keys")
            throw new CliException($"camera.keys is only used with camera type 'keys' (type is '{c.Type}').");
        if (c.View != null && c.Type != "fixed")
            throw new CliException($"camera.view is only used with camera type 'fixed' (type is '{c.Type}').");
        mode.Validate(r);
        r.Render.MaxIter?.Validate("render.maxIter", 1, 1_000_000);
        r.Look.ColorScale?.Validate("look.colorScale", 0, double.MaxValue, minExclusive: true);
        r.Look.Gamma?.Validate("look.gamma", 0, double.MaxValue, minExclusive: true);
        r.Look.Knee?.Validate("look.knee", 0, double.MaxValue, minExclusive: true);
        r.Look.ExposureScale?.Validate("look.exposureScale", 0, double.MaxValue, minExclusive: true);
        r.Look.Palette?.Validate();
        if (r.Post.Dissolve < 0 || r.Post.FadeIn < 0 || r.Post.FadeOut < 0)
            throw new CliException("post: dissolve, fadeIn and fadeOut must be >= 0 seconds.");
        if (r.Post.FadeIn + r.Post.FadeOut > r.Duration)
            throw new CliException($"post: fadeIn + fadeOut ({r.Post.FadeIn + r.Post.FadeOut} s) is longer than the take ({r.Duration} s).");
    }

    /// <summary>Reject fields that are set but not used by this mode/type (typos and leftovers fail loudly).</summary>
    private static void OnlyFields(object o, string[] allowed, string section, string what, params string[] always)
    {
        foreach (PropertyInfo p in o.GetType().GetProperties())
        {
            if (allowed.Contains(p.Name) || always.Contains(p.Name) || p.GetValue(o) is null)
                continue;
            throw new CliException($"{section}.{JsonNamingPolicy.CamelCase.ConvertName(p.Name)} is not used by {what}.");
        }
    }

    private static void CheckPins(TakeRecipe r, List<ResolvedKey> keys)
    {
        MotionSpec m = r.Motion;
        if (keys.Count == 0)
            return;
        if (m.Type is not ("keyframes" or "tour"))
        {
            if (keys[0].T != null)
                throw new CliException("motion.start cannot have a time t (it is the start).");
            return;
        }
        if (keys[0].T is { } t0 && t0 != 0)
            throw new CliException("the first key is always at t = 0.");
        bool lastAtEnd = m.Type == "keyframes" && !(m.Closed ?? false);
        double lastHold = lastAtEnd ? keys[^1].Hold ?? 0 : 0;
        if (lastAtEnd && keys[^1].T is { } tn && Math.Abs(tn - (r.Duration - lastHold)) > 1e-9)
            throw new CliException($"the last key of an open keyframe spline is always reached at the end (t = {r.Duration}{(lastHold > 0 ? $" minus its hold = {r.Duration - lastHold}" : "")}); leave its t out.");
        double prev = 0, held = keys[0].Hold ?? 0;
        int prevKey = 0;
        // "key 2 holds until 3 s" / "keys 1-3 hold 2.5 s in total, until 4 s"
        string Held(int a, int b) => b - 1 == a ? $"key {a + 1} (at {prev:G4} s) holds until {prev + held:G4} s"
            : $"keys {a + 1}-{b} hold {held:G4} s in total after key {a + 1} (at {prev:G4} s), until {prev + held:G4} s";
        for (int i = 1; i < keys.Count; i++)
        {
            bool last = lastAtEnd && i == keys.Count - 1;
            double? t = last ? r.Duration - lastHold : keys[i].T;
            if (t is not { } ti)
            {
                held += keys[i].Hold ?? 0;
                continue;
            }
            if (!last && ti >= r.Duration)
                throw new CliException($"key {i + 1}: t = {ti} must be before the end ({r.Duration}).");
            if (ti <= prev + held)
                throw new CliException(last
                    ? $"the holds do not fit: {Held(prevKey, i)}, but the last key must be reached by {ti:G4} s (the end minus its {lastHold:G4} s hold)."
                    : held > 0 ? $"key {i + 1}: t = {ti} is too early: {Held(prevKey, i)}."
                    : $"key {i + 1}: t = {ti} must be after the previous pinned key (key {prevKey + 1} at {prev:G4} s).");
            prev = ti;
            prevKey = i;
            held = keys[i].Hold ?? 0;
        }
        if (!lastAtEnd && m.Type == "keyframes" && prev + held >= r.Duration)
            throw new CliException($"the holds do not fit: {Held(prevKey, keys.Count)}, which leaves no time to close the loop by {r.Duration} s.");
    }

    public static ResolvedView View(ViewSpec v, float aspect, string what)
    {
        if (v.Auto)
            return new ResolvedView(true, 0, 0, 0);
        if (v.Rect != null)
        {
            if (v.Cx != null || v.Cy != null || v.Hh != null)
                throw new CliException($"{what}: give either rect or cx/cy/hh.");
            if (v.Rect.Length != 4)
                throw new CliException($"{what}: rect is [x0, y0, x1, y1].");
            double w = Math.Abs(v.Rect[2] - v.Rect[0]), h = Math.Abs(v.Rect[3] - v.Rect[1]);
            if (w <= 0 || h <= 0)
                throw new CliException($"{what}: rect has no area.");
            string fit = v.Fit ?? "contain";
            if (fit is not ("contain" or "cover"))
                throw new CliException($"{what}: fit must be contain (whole rect visible) or cover (rect fills the frame).");
            double hh = fit == "contain" ? Math.Max(h / 2, w / 2 / aspect) : Math.Min(h / 2, w / 2 / aspect);
            return new ResolvedView(false, (v.Rect[0] + v.Rect[2]) / 2, (v.Rect[1] + v.Rect[3]) / 2, hh);
        }
        if (v.Fit != null)
            throw new CliException($"{what}: fit is only used with rect.");
        if (v.Cx is null || v.Cy is null || v.Hh is null)
            throw new CliException($"{what}: needs cx, cy and hh (or rect, or \"auto\").");
        if (v.Hh <= 0)
            throw new CliException($"{what}: hh (half-height) must be positive.");
        return new ResolvedView(false, v.Cx.Value, v.Cy.Value, v.Hh.Value);
    }

    /// <summary>Key references: "file#id", bare ids (motion.candidates), presets and coefficient lists.</summary>
    /// <summary>Looks up keys; with a <paramref name="family"/>, lifts each to it (a quadratic key in a cubic take).</summary>
    private sealed class KeyLookup(string baseDir, string? candidates, MapFamily? family)
    {
        private readonly Dictionary<string, Dictionary<string, double[]>> _files = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, double[]>? _default;

        public string DefaultId(KeySpec k, int i)
        {
            if (k.Ref is { } s)
            {
                int hash = s.LastIndexOf('#');
                if (hash >= 0)
                    return s[(hash + 1)..];
                if (!s.Contains(','))
                    return s;
            }
            return $"key{i + 1}";
        }

        /// <summary>The key's coefficients (ref or coeffs, else the base) with its 'set' overrides applied.</summary>
        public double[] Coeffs(KeySpec k, string what, double[]? baseCoeffs)
        {
            if (k.Coeffs != null && k.Ref != null)
                throw new CliException($"{what}: give either ref or coeffs, not both.");
            double[] c;
            if (k.Coeffs is null && k.Ref is null)
            {
                if (k.Set is null)
                    throw new CliException($"{what}: give ref, coeffs or set.");
                c = baseCoeffs ?? throw new CliException($"{what}: a key given only by 'set' needs motion.base to start from.");
            }
            else
                c = Lookup(k, what);
            if (family is not null && c.Length != family.Count)
            {
                if (c.Length > family.Count)
                    throw new CliException($"{what}: a {MapFamily.ForCount(c.Length).Name} map ({c.Length} coefficients) in a {family.Name} take; " +
                                           $"set family to {MapFamily.ForCount(c.Length).Name}.");
                c = family.Lift(c);
            }
            if (k.Set is null)
                return c;
            c = (double[])c.Clone();
            foreach (var (name, v) in k.Set)
            {
                int i = Dims(new List<string> { name })[0];
                if (i >= c.Length)
                    throw new CliException($"{what}: set {name}, but the map has only {c.Length} coefficients (a1..a{c.Length})" + (c.Length < MapFamily.MaxCount ? "; set the family to cubic (\"family\" in a recipe, --family for path) to lift it." : "."));
                c[i] = v;
            }
            return c;
        }

        private double[] Lookup(KeySpec k, string what)
        {
            if (k.Coeffs != null)
                return MapFamily.TryForCount(k.Coeffs.Length) is not null ? k.Coeffs
                    : throw new CliException($"{what}: coeffs needs {MapFamily.CountsText}, got {k.Coeffs.Length}.");
            string s = k.Ref!.Trim();
            int hash = s.LastIndexOf('#');
            if (hash >= 0)
                return Find(File(s[..hash], what), s[(hash + 1)..], s[..hash], what);
            if (s.Contains(',') || TotalFractal.Cli.Coeffs.IsPreset(s))
                return TotalFractal.Cli.Coeffs.Parse(s, what).ToArray().Select(ToDouble).ToArray();
            if (candidates is null)
                throw new CliException($"{what}: '{s}' is a bare id - set motion.candidates, or write it as \"file.csv#{s}\".");
            _default ??= candidates.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(f => File(f, "motion.candidates")).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.First().Value);
            return Find(_default, s, candidates, what);
        }

        private static double[] Find(Dictionary<string, double[]> d, string id, string file, string what)
            => d.TryGetValue(id, out double[]? c) ? c : throw new CliException($"{what}: id '{id}' not found in {file}.");

        private Dictionary<string, double[]> File(string relative, string what)
        {
            string path = Path.IsPathRooted(relative) ? relative : Path.GetFullPath(Path.Combine(baseDir, relative));
            if (_files.TryGetValue(path, out var d))
                return d;
            if (!System.IO.File.Exists(path))
                throw new CliException($"{what}: candidates file not found: {path}");
            string header = System.IO.File.ReadLines(path).FirstOrDefault() ?? "";
            d = header.Contains(",lyap,")
                ? AttractorFile.Read(new[] { path }).ToDictionary(p => p.Key, p => p.Value.Coeffs)
                : CandidateFile.Read(new[] { path }).ToDictionary(p => p.Key, p => p.Value.Map.ToArray().Select(ToDouble).ToArray());
            _files[path] = d;
            return d;
        }
    }

    /// <summary>float -> double through its shortest decimal form (0.2f -> 0.2, not 0.2000000029...); casts back exactly.</summary>
    public static double ToDouble(float f) => double.Parse(f.ToString("R", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture);
}
