using System.Text.Json;
using System.Text.Json.Serialization;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Flows;

/// <summary>A self-contained flow take. Physical time is independent of movie length and frame rate.</summary>
internal sealed class FlowRecipe
{
    public int Version { get; set; } = 1;
    public string System { get; set; } = "";
    public string? Plot { get; set; }
    public Dictionary<string, float> Parameters { get; set; } = new();
    public Dictionary<string, float> To { get; set; } = new();
    public float[]? View { get; set; }
    public float[]? ToView { get; set; }
    public float? Time { get; set; }
    public float? ToTime { get; set; }
    public float? Dt { get; set; }
    public string? Direction { get; set; }
    public string? Axes { get; set; }
    public float[]? U { get; set; }
    public float[]? V { get; set; }
    public string? Layout { get; set; }
    public int? Holes { get; set; }
    public string? Sky { get; set; }
    public int? Atoms { get; set; }

    public int? Frames { get; set; }
    public double? Duration { get; set; }
    public double Fps { get; set; } = 30;
    public string Motion { get; set; } = "linear";
    public int? Width { get; set; }
    public int Height { get; set; } = 480;
    public int? Ss { get; set; }
    public string? Colormap { get; set; }
    public string? Secondary { get; set; }
    public string? ExitMap { get; set; }
    public int? Orbits { get; set; }
    public int? Hits { get; set; }
    public int? Warmup { get; set; }
    public float? Exposure { get; set; }
    public float? Knee { get; set; }
    public float? Gamma { get; set; }

    internal bool ScanSpeed => Axes == "angle,speed";
    internal string FixedLaunchParameter => ScanSpeed ? "impact" : "speed";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    public static FlowRecipe Load(string file)
    {
        try
        {
            var r = JsonSerializer.Deserialize<FlowRecipe>(File.ReadAllText(file), Json);
            if (r == null || string.IsNullOrWhiteSpace(r.System) || r.Parameters == null || r.To == null)
                throw new CliException($"{file}: expected a system and non-null parameter objects.");
            if (r.Version != 1)
                throw new CliException($"{file}: unsupported flow recipe version {r.Version}.");
            return r;
        }
        catch (JsonException ex)
        {
            throw new CliException($"{file}: invalid flow recipe ({ex.Message}).");
        }
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, JsonSerializer.Serialize(this, Json));
    }

    // Only read options that apply to this plot. EnsureAllUsed catches misspelled or misplaced flags.
    public void Apply(CliArgs a)
    {
        System = System.ToLowerInvariant() switch
        {
            "gyre" or "double-gyre" => "double-gyre",
            "binary" or "cr3bp" or "restricted-three-body" or "three-body" => "three-body",
            "scattering" or "gravitational-scattering" => "scattering",
            "duffing" => "duffing",
            "black-holes" or "holes" => "black-holes",
            "chain" => "chain",
            _ => throw new CliException($"Unknown flow system '{System}'. Use double-gyre, three-body, scattering, duffing, black-holes or chain.")
        };
        string? previousPlot = Plot?.ToLowerInvariant();
        Plot = (a.Str("plot") ?? previousPlot ?? (System switch
        {
            "double-gyre" => "ftle", "three-body" => "contact", "scattering" => "combined", "black-holes" => "capture",
            "chain" => "snap", _ => "section"
        })).ToLowerInvariant();

        if (System == "scattering")
        {
            // A plot override can change the quantity represented by the palettes.
            if (previousPlot != null && (previousPlot == "delay") != (Plot == "delay"))
                Colormap = Secondary = null;
            string? axes = a.Str("axes");
            if (axes != null && axes != (Axes ?? "angle,impact"))
            {
                // This value and its animation are now supplied by the vertical axis.
                Parameters.Remove(FixedLaunchParameter);
                To.Remove(FixedLaunchParameter);
            }
            Axes = axes ?? Axes ?? "angle,impact";
            if (Axes is not ("angle,impact" or "angle,speed"))
                throw new CliException("Scattering axes must be angle,impact or angle,speed.");
        }

        if (System == "chain" && previousPlot != null && previousPlot != Plot)
        {
            // The palette shows another quantity, and only the stretch plot has a gain.
            Colormap = null;
            Parameters.Remove("gain");
            To.Remove("gain");
        }

        // Define the named parameters and defaults once, for both JSON and direct invocations.
        Dictionary<string, float> defaults = (System, Plot) switch
        {
            ("double-gyre", "ftle") => new() { ["excursion"] = .25f, ["amplitude"] = .1f, ["period"] = 10, ["phase"] = 0 },
            ("three-body", "contact") => new() { ["mu"] = .5f, ["radius"] = .05f, ["exitRadius"] = 4,
                                                 ["x"] = 0, ["y"] = 0, ["vx"] = 0, ["vy"] = 0 },
            ("scattering", "combined" or "deflection" or "delay") => new()
                { ["mu"] = .31f, ["softening"] = .05f, ["exitRadius"] = 4, [FixedLaunchParameter] = ScanSpeed ? -.19f : .84f },
            ("black-holes", "capture" or "lens") => new()
                { ["mass"] = .32f, ["radius"] = 2, ["spin"] = 0, ["distance"] = 14, ["yaw"] = 35, ["pitch"] = 30, ["roll"] = 0,
                  ["exitRadius"] = 100 },
            ("chain", "snap") => new() { ["mode"] = 3, ["mixing"] = 0, ["damping"] = .1f, ["breakLength"] = 2.6f },
            ("chain", "stretch") => new() { ["mode"] = 3, ["mixing"] = 0, ["damping"] = .1f, ["breakLength"] = 2.6f, ["gain"] = 4 },
            ("duffing", "section") => new() { ["amplitude"] = .39f, ["omega"] = 1.2f, ["damping"] = .15f, ["phase"] = 0 },
            ("duffing", "bifurcation") => new() { ["halfRange"] = .19f, ["omega"] = 1.2f, ["damping"] = .2f, ["phase"] = 0 },
            ("duffing", "stability") => new() { ["damping"] = .2f, ["x"] = 1, ["velocity"] = 0, ["discard"] = .4f },
            _ => throw new CliException($"Unsupported plot '{Plot}' for {System}. See 'tfractal flow --help'.")
        };
        foreach (string key in Parameters.Keys.Concat(To.Keys))
            if (!defaults.ContainsKey(key))
                throw new CliException($"Unknown {Plot} parameter '{key}'. Choose from {string.Join(", ", defaults.Keys)}.");
        foreach (var (key, value) in defaults)
        {
            string flag = JsonNamingPolicy.KebabCaseLower.ConvertName(key);
            Parameters[key] = a.Float(flag, Parameters.GetValueOrDefault(key, value));
            if (a.Has("to-" + flag))
                To[key] = a.Float("to-" + flag, 0);
        }

        View = a.Floats("view", 3) ?? View ?? (Plot switch
        {
            "ftle" => [1, .5f, .5f], "contact" => [0, 0, 1.2f], "section" => [0, 0, 1.4f],
            "bifurcation" => [.371f, 0, 1.73f], "stability" => [1.15f, .428f, .352f],
            "capture" or "lens" => [0, 0, .45f], "snap" or "stretch" => [-1.8f, .9f, 1.3f],
            _ => ScanSpeed ? [1.05f, 1.09f, .86f] : [-.36f, -.24f, 1.38f]
        });
        ToView = a.Floats("to-view", 3) ?? ToView;
        Fps = a.Double("fps", Fps);
        if (a.Has("frames") && a.Has("duration"))
            throw new CliException("Choose --frames or --duration.");
        if (a.Has("frames")) { Frames = a.Int("frames", 0); Duration = null; }
        if (a.Has("duration")) { Duration = a.Double("duration", 0); Frames = null; }
        bool loop = a.Flag("loop"), cycle = a.Flag("cycle");
        if (loop && cycle) throw new CliException("Choose --loop or --cycle.");
        if (loop || cycle) Motion = loop ? "loop" : "cycle";
        Height = a.Int("height", Height);
        if (Height is < 16 or > 8192) throw new CliException("Height must be 16..8192.");
        Width = a.Int("width", Width ?? (Plot == "ftle" ? 2 * Height : 2 * (int)Math.Round(Height * 8.0 / 9)));
        Dt = a.Float("dt", Dt ?? (System switch
        {
            "double-gyre" => .08f, "three-body" => .012f, "scattering" => .023f, "black-holes" => .1f, "chain" => .02f,
            _ => Plot == "stability" ? .06f : .05f
        }));
        Colormap = a.Str("colormap") ?? Colormap ?? (Plot switch
        {
            "contact" or "delay" => "ember", "combined" or "deflection" or "capture" or "lens" or "snap" => "cyclic", "section" => "magma", _ => "ice"
        });

        if (Plot is "section" or "bifurcation")
        {
            Orbits = a.Int("orbits", Orbits ?? 65536);
            Hits = a.Int("hits", Hits ?? 64);
            Warmup = a.Int("warmup", Warmup ?? 110);
            Exposure = a.Float("exposure", Exposure ?? (Plot == "section" ? 145 : 28));
            Gamma = a.Float("gamma", Gamma ?? .86f);
            Knee = a.Float("knee", Knee ?? .22f);
        }
        else
        {
            Ss = a.Int("ss", Ss ?? 2);
            Time = a.Float("time", Time ?? (System switch
            {
                "double-gyre" => 17, "three-body" => 10, "scattering" => 26, "black-holes" => 180, "chain" => 160, _ => 360
            }));
            if (a.Has("to-time")) ToTime = a.Float("to-time", 0);
            if (Plot is not ("combined" or "deflection" or "lens" or "snap" or "stretch"))
                Secondary = a.Str("secondary") ?? Secondary ?? (Plot switch
                {
                    "contact" or "delay" => "ice", "capture" => "spectral", _ => "ember"
                });
        }
        if (Plot == "ftle")
            Direction = a.Str("direction") ?? Direction ?? "both";
        if (System == "chain")
            Atoms = a.Int("atoms", Atoms ?? 10);
        if (System == "black-holes")
        {
            string? layout = a.Str("layout");
            // A new arrangement brings its own number of holes.
            if (layout != null && layout != Layout) Holes = null;
            Layout = layout ?? Layout ?? "ring";
            if (a.Has("holes")) Holes = a.Int("holes", 0);
            Holes ??= BlackHoleFrame.FixedCount(FlowPlan.ParseLayout(Layout)) ?? 5;
            Sky = a.Str("sky") ?? Sky ?? "camera";
            if (Plot == "lens" && previousPlot is not (null or "lens")) Secondary = null;
        }
        if (Plot == "contact")
        {
            ExitMap = a.Str("exit-map") ?? ExitMap ?? "neon";
            if (a.Has("axes")) { Axes = a.Required("axes"); U = V = null; }
            if (a.Has("u") || a.Has("v"))
            {
                if (a.Has("axes")) throw new CliException("Choose --axes or --u and --v.");
                Axes = null;
                U = a.Floats("u", 4);
                V = a.Floats("v", 4);
            }
            if (U == null && V == null) Axes ??= "x,y";
        }
    }
}
