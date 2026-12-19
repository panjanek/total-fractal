using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Search;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Recipes;

/// <summary>A key with its coefficients looked up: label, coefficients, pinned time, camera view.</summary>
public sealed record ResolvedKey(string Id, double[] Coeffs, double? T, ResolvedView? View);

/// <summary>A view in world units, or "follow the auto camera".</summary>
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

    // orbits
    public double Speed { get; init; }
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
    public double Zoom { get; init; }
    public string Interp { get; init; } = "smooth";
    public List<ResolvedCameraKey> CameraKeys { get; init; } = new();
    public bool AutoKeysForViewless { get; init; }

    [JsonIgnore]
    public bool IsOrbits => Mode == "orbits";

    /// <summary>Frame position of the end of the timeline: the last frame, or one past it for seamless loops.</summary>
    [JsonIgnore]
    public double EndFrame => Closed || Motion == "loop" ? Frames : Frames - 1;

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
        return new CameraPlan { Zoom = Zoom, Interp = Interp, Aspect = Aspect, FrameKeys = frameKeys, KeyframeKeys = keyKeys };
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
    private static readonly Dictionary<string, string[]> MotionFields = new()
    {
        ["escape/keyframes"] = new[] { "Candidates", "Keys", "Closed", "Spline", "Pace", "Dead", "RepairPasses", "ScoreMaxIter" },
        ["escape/static"] = new[] { "Candidates", "Start", "ScoreMaxIter" },
        ["orbits/walk"] = new[] { "Candidates", "Start", "Speed", "Jitter", "MinFill", "MinLyapunov" },
        ["orbits/loop"] = new[] { "Candidates", "Start", "Planes", "Scale", "MinFill", "MinLyapunov" },
        ["orbits/tour"] = new[] { "Candidates", "Keys", "Speed", "Jitter", "MinFill", "MinLyapunov", "Xfade" },
        ["orbits/static"] = new[] { "Candidates", "Start" },
    };

    private static readonly Dictionary<string, string[]> LookFields = new()
    {
        ["escape"] = new[] { "Palette", "ColorScale" },
        ["orbits"] = new[] { "Palette", "Gamma", "Knee", "ExposureScale" },
    };

    private static readonly Dictionary<string, string[]> RenderFields = new()
    {
        ["escape"] = new[] { "MaxIter" },
        ["orbits"] = new[] { "Transient", "Plotted", "RngSeed", "Cycles" },
    };

    /// <summary>Validate and resolve. Relative candidate files are resolved against <paramref name="baseDir"/>.</summary>
    public static BakeSpec Resolve(TakeRecipe r, string baseDir)
    {
        Validate(r);
        MotionSpec m = r.Motion;
        bool orbits = r.Mode == "orbits";
        float aspect = RecipeFile.ParseAspect(r.Aspect);
        int frames = (int)Math.Round(r.Duration * r.Fps);
        var lookup = new KeyLookup(baseDir, m.Candidates);

        List<KeySpec> keySpecs = m.Keys ?? new List<KeySpec> { m.Start! };
        var keys = keySpecs.Select((k, i) => new ResolvedKey(
            k.Id ?? lookup.DefaultId(k, i),
            lookup.Coeffs(k, i),
            k.T,
            k.View is null ? null : View(k.View, aspect, $"motion key {i + 1} view"))).ToList();
        CheckPins(r, keys);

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
            Closed = m.Closed ?? false,
            Spline = m.Spline?.Type ?? "catmull-rom",
            Alpha = m.Spline?.Alpha ?? 0.5,
            Pace = m.Pace ?? 0.75,
            Dead = m.Dead ?? 0.2,
            RepairPasses = m.RepairPasses ?? 6,
            ScoreMaxIter = orbits ? 0 : m.ScoreMaxIter ?? 2000,
            Speed = m.Speed ?? 0.15,
            Jitter = m.Jitter ?? 0.08,
            MinFill = m.MinFill,
            MinLyapunov = m.MinLyapunov,
            Planes = m.Planes ?? 12,
            Scale = m.Scale ?? 0.9,
            Xfade = m.Xfade ?? 1,
            Transient = orbits ? r.Render.Transient ?? 60 : 0,
            Plotted = orbits ? r.Render.Plotted ?? 100 : 0,
            RngSeed = orbits ? r.Render.RngSeed ?? 12345 : 0,
            CamSmooth = c.Smooth,
            Zoom = c.Zoom,
            Interp = c.Interp,
            CameraKeys = camKeys,
            AutoKeysForViewless = c.Type == "auto",
        };
    }

    /// <summary>Escape view render settings (look + iterations) with defaults.</summary>
    public static RenderSettings EscapeRender(TakeRecipe r) => new()
    {
        MaxIterations = r.Render.MaxIter ?? 5000,
        ColorMap = Palette(r),
        ColorScale = (float)(r.Look.ColorScale ?? Renderer.DefaultColorScale),
    };

    /// <summary>Orbit view settings (look + sampling) with defaults and the given point budget.</summary>
    public static OrbitSettings OrbitRender(TakeRecipe r, float pointsPerPixel) => new()
    {
        PointsPerPixel = pointsPerPixel,
        Transient = r.Render.Transient ?? 60,
        Plotted = r.Render.Plotted ?? 100,
        Gamma = (float)(r.Look.Gamma ?? 1),
        Knee = (float)(r.Look.Knee ?? OrbitDensityRenderer.DefaultKnee),
        RngSeed = r.Render.RngSeed ?? 12345,
        HideCycles = r.Render.Cycles != "show",
    };

    public static int Palette(TakeRecipe r)
    {
        if (r.Look.Palette is null)
            return r.Mode == "orbits" ? 6 : 3;
        return Palettes.TryParse(r.Look.Palette, out int id)
            ? id
            : throw new CliException($"look.palette: unknown colour map '{r.Look.Palette}' ({string.Join(", ", Palettes.All.Select(p => p.Name))}).");
    }

    public static void Validate(TakeRecipe r)
    {
        if (r.Version != 1)
            throw new CliException($"version {r.Version} is not supported (this tfractal reads version 1).");
        if (!TakeRecipe.Modes.Contains(r.Mode))
            throw new CliException($"mode must be one of: {string.Join(", ", TakeRecipe.Modes)} (got '{r.Mode}').");
        if (r.Duration <= 0 || r.Fps <= 0)
            throw new CliException("duration and fps must be positive.");
        if (Math.Round(r.Duration * r.Fps) < 2)
            throw new CliException("A take needs at least 2 frames (duration x fps).");
        RecipeFile.ParseAspect(r.Aspect);

        MotionSpec m = r.Motion;
        string[] types = r.Mode == "orbits" ? MotionSpec.OrbitTypes : MotionSpec.EscapeTypes;
        if (!types.Contains(m.Type))
            throw new CliException(MotionSpec.EscapeTypes.Concat(MotionSpec.OrbitTypes).Contains(m.Type)
                ? $"motion '{m.Type}' is not available in {r.Mode} mode (escape: {string.Join(", ", MotionSpec.EscapeTypes)}; orbits: {string.Join(", ", MotionSpec.OrbitTypes)})."
                : $"motion.type must be one of: {string.Join(", ", types)} for {r.Mode} mode (got '{m.Type}').");
        OnlyFields(m, MotionFields[$"{r.Mode}/{m.Type}"], "motion", $"a {m.Type} motion in {r.Mode} mode", "Type");
        OnlyFields(r.Look, LookFields[r.Mode], "look", $"{r.Mode} mode");
        OnlyFields(r.Render, RenderFields[r.Mode], "render", $"{r.Mode} mode");

        bool many = m.Type is "keyframes" or "tour";
        if (many && (m.Keys is null || m.Keys.Count < 2))
            throw new CliException($"a {m.Type} motion needs motion.keys with at least 2 keys.");
        if (!many && m.Start is null)
            throw new CliException($"a {m.Type} motion needs motion.start.");
        if (m.Spline != null && (m.Spline.Type is not ("catmull-rom" or "linear") || m.Spline.Alpha is < 0 or > 1))
            throw new CliException("motion.spline: type catmull-rom or linear, alpha 0..1.");
        if (m.Pace is < 0 or > 1 || m.RepairPasses < 0 || m.ScoreMaxIter < 1 || m.Speed <= 0 || m.Jitter < 0 ||
            m.Planes < 1 || m.Scale is <= 0 or > 1 || m.Xfade < 0 || m.MinFill < 0)
            throw new CliException("motion: pace 0..1, repairPasses >= 0, scoreMaxIter >= 1, speed > 0, jitter >= 0, planes >= 1, scale 0..1, xfade >= 0, minFill >= 0.");

        CameraSpec c = r.Camera;
        if (c.Type is not ("auto" or "keys" or "fixed"))
            throw new CliException($"camera.type must be auto, keys or fixed (got '{c.Type}').");
        if (c.Interp is not ("smooth" or "linear" or "zoom"))
            throw new CliException($"camera.interp must be smooth, linear or zoom (got '{c.Interp}').");
        if (c.Smooth < 0 || c.Zoom <= 0)
            throw new CliException("camera.smooth must be >= 0 and camera.zoom > 0.");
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
        if (r.Render.Cycles is not (null or "hide" or "show"))
            throw new CliException("render.cycles must be hide or show.");
        if (r.Render.MaxIter < 1 || r.Render.Transient < 0 || r.Render.Plotted < 1)
            throw new CliException("render: maxIter >= 1, transient >= 0, plotted >= 1.");
        if (r.Look.ColorScale <= 0 || r.Look.Gamma <= 0 || r.Look.Knee <= 0 || r.Look.ExposureScale <= 0)
            throw new CliException("look: colorScale, gamma, knee and exposureScale must be positive.");
        if (r.Post.Dissolve < 0)
            throw new CliException("post.dissolve must be >= 0 seconds.");
        Palette(r);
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
        if (m.Type is not ("keyframes" or "tour"))
        {
            if (keys[0].T != null)
                throw new CliException("motion.start cannot have a time t (it is the start).");
            return;
        }
        if (keys[0].T is { } t0 && t0 != 0)
            throw new CliException("the first key is always at t = 0.");
        bool lastAtEnd = m.Type == "keyframes" && !(m.Closed ?? false);
        if (lastAtEnd && keys[^1].T is { } tn && Math.Abs(tn - r.Duration) > 1e-9)
            throw new CliException($"the last key of an open keyframe spline is always at the end (t = {r.Duration}); leave its t out.");
        double prev = 0;
        for (int i = 1; i < keys.Count - (lastAtEnd ? 1 : 0); i++)
        {
            if (keys[i].T is not { } t)
                continue;
            if (t <= prev || t >= r.Duration)
                throw new CliException($"key {i + 1}: t = {t} must be after the previous pinned key ({prev}) and before the end ({r.Duration}).");
            prev = t;
        }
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
    private sealed class KeyLookup(string baseDir, string? candidates)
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

        public double[] Coeffs(KeySpec k, int i)
        {
            string what = $"motion key {i + 1}";
            if ((k.Coeffs != null) == (k.Ref != null))
                throw new CliException($"{what}: give either ref or coeffs.");
            if (k.Coeffs != null)
                return k.Coeffs.Length == 12 ? k.Coeffs : throw new CliException($"{what}: coeffs needs 12 numbers (a1..a12), got {k.Coeffs.Length}.");
            string s = k.Ref!.Trim();
            int hash = s.LastIndexOf('#');
            if (hash >= 0)
                return Find(File(s[..hash], what), s[(hash + 1)..], s[..hash], what);
            if (s.Contains(',') || s.ToLowerInvariant() is "z2" or "example" or "identity")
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
