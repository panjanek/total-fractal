using System.Text.Json;
using System.Text.Json.Serialization;

namespace TotalFractal.Cli.Sections;

internal sealed record SectionRecipe
{
    public int Version { get; set; } = 1;
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string System { get; set; } = "binary";
    public int Dimensions { get; set; } = 2;
    public double? Mu { get; set; }
    public double? Third { get; set; }
    public double Jacobi { get; set; } = 3.235;
    public double Time { get; set; } = 12000;
    public double Step { get; set; } = .13;
    public double Guard { get; set; } = .000005;
    public double Tolerance { get; set; } = 1e-6;
    public int Seed { get; set; } = 100;
    public int Orbits { get; set; } = 1;
    public string Launch { get; set; } = "section";
    public double[]? Initial { get; set; }
    public double? InitialSpeed { get; set; }
    public double LaunchYaw { get; set; }
    public double LaunchPitch { get; set; }
    public double Fan { get; set; }
    public int Window { get; set; }
    public int Samples { get; set; }
    public bool Interlace { get; set; }
    public int Retries { get; set; }

    public string Event { get; set; } = "x";
    public string Direction { get; set; } = "both";
    public double Level { get; set; }
    public double Heading { get; set; }
    public double? MaxSpeed { get; set; }
    public string Axes { get; set; } = "dx,dy";
    public string Color { get; set; } = "y";
    public double[] Range { get; set; } = [.625, -.625];
    public string Palette { get; set; } = "prism";
    public string Blend { get; set; } = "additive";
    public bool NormalizeVelocity { get; set; }
    public double[] View { get; set; } = [-7.65, 7.65, -3.2, 5.4];
    public double DepthCenter { get; set; }
    public double DepthScale { get; set; } = 1;
    public bool FitAxes { get; set; }
    public CameraFlight? Flight { get; set; }
    public double Yaw { get; set; }
    public double Pitch { get; set; }
    public double Rock { get; set; }
    public double Roll { get; set; }
    public double Zoom { get; set; } = 1;
    public double Gain { get; set; } = 2;
    public double Size { get; set; } = 1;
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public int Frames { get; set; } = 1;
    public double Fps { get; set; } = 30;
    public int Poster { get; set; }
    public string Motion { get; set; } = "linear";
    public Dictionary<string, double> To { get; set; } = new();

    private bool MovingStart => To.ContainsKey("initialX") || To.ContainsKey("initialY") || To.ContainsKey("initialZ");
    [JsonIgnore] public bool MovingField => MovingStart || To.ContainsKey("jacobi") || To.ContainsKey("mu") || To.ContainsKey("third") ||
        To.ContainsKey("launchYaw") || To.ContainsKey("launchPitch");
    [JsonIgnore] public bool MovingCut => To.ContainsKey("heading") || To.ContainsKey("level");
    [JsonIgnore] public bool Plane => Event is "x" or "y" or "z";
    [JsonIgnore] public bool Peak => Event is "x-min" or "x-max";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };
    public static SectionRecipe Load(string file) =>
        JsonSerializer.Deserialize<SectionRecipe>(File.ReadAllText(file), Json)
        ?? throw new CliException("Empty section recipe.");

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, JsonSerializer.Serialize(this, Json));
    }

    public void Apply(CliArgs a)
    {
        if (To == null) throw new CliException("Expected an object for to.");
        System = a.Str("system", System);
        Dimensions = a.Int("dimensions", Dimensions);
        Time = a.Double("time", Time); Step = a.Double("step", Step);
        Guard = a.Double("guard", Guard); Tolerance = a.Double("tolerance", Tolerance);
        Seed = a.Int("seed", Seed); Orbits = a.Int("orbits", Orbits);
        Launch = a.Str("launch", Launch);
        Fan = a.Double("fan", Fan);
        Window = a.Int("window", Window);
        Samples = a.Int("samples", Samples);
        Retries = a.Int("retries", Retries);
        if (a.Has("interlace")) Interlace = a.Flag("interlace");
        Event = a.Str("event", Event); Direction = a.Str("direction", Direction);
        Axes = a.Str("axes", Axes); Color = a.Str("color", Color); Palette = a.Str("palette", Palette);
        Blend = a.Str("blend", Blend);
        if (a.Has("normalize-velocity")) NormalizeVelocity = a.Flag("normalize-velocity");
        double[] ArrayOption(string key, int length, double[] previous)
        {
            if (a.Str(key) is not string raw) return previous;
            string[] parts = raw.Split(',');
            if (parts.Length != length) throw new CliException($"Expected {length} numbers for --{key}.");
            return parts.Select(p => double.TryParse(p, global::System.Globalization.NumberStyles.Float,
                global::System.Globalization.CultureInfo.InvariantCulture, out double v) ? v :
                throw new CliException($"Expected a number in --{key}.")).ToArray();
        }
        View = ArrayOption("view", 4, View); Range = ArrayOption("range", 2, Range);
        if (a.Has("initial")) Initial = ArrayOption("initial", 6, []);
        if (a.Has("initial-speed")) InitialSpeed = a.Double("initial-speed", 0);
        foreach (string axis in new[] { "x", "y", "z" })
            if (a.Has("to-initial-" + axis))
                To["initial" + axis.ToUpperInvariant()] = a.Double("to-initial-" + axis, 0);
        DepthCenter = a.Double("depth-center", DepthCenter); DepthScale = a.Double("depth-scale", DepthScale);
        if (a.Has("fit-axes")) FitAxes = a.Flag("fit-axes");
        if (a.Has("flight")) Flight = a.Flag("flight") ? Flight ?? new CameraFlight() : null;
        if (a.Has("eye") || a.Has("stop-at") || a.Has("arrive") || a.Has("fov") || a.Has("fade"))
        {
            Flight ??= new CameraFlight();
            Flight.From = ArrayOption("eye", 3, Flight.From);
            Flight.To = ArrayOption("stop-at", 3, Flight.To);
            Flight.Arrive = a.Double("arrive", Flight.Arrive);
            Flight.Fov = a.Double("fov", Flight.Fov);
            Flight.Fade = a.Double("fade", Flight.Fade);
        }
        Rock = a.Double("rock", Rock); Size = a.Double("size", Size);
        Width = a.Int("width", Width); Height = a.Int("height", Height);
        Fps = a.Double("fps", Fps);
        if (a.Has("frames") && a.Has("duration")) throw new CliException("Choose frames or duration.");
        if (a.Has("duration") || a.Has("frames"))
        {
            int old = Frames;
            Frames = a.Has("duration") ? (int)Math.Round(a.Double("duration", 0) * Fps) : a.Int("frames", Frames);
            if (old > 1) Poster = (int)Math.Round((double)Poster / (old - 1) * (Frames - 1));
        }
        Poster = a.Int("poster-frame", Poster);
        Motion = a.Str("motion", Motion);
        double? Value(string name, double? previous)
        {
            string key = name switch
            {
                "maxSpeed" => "max-speed", "launchYaw" => "launch-yaw", "launchPitch" => "launch-pitch", _ => name
            };
            if (a.Has("to-" + key)) To[name] = a.Double("to-" + key, 0);
            return a.Has(key) ? a.Double(key, 0) : previous;
        }
        Mu = Value("mu", Mu); Third = Value("third", Third); MaxSpeed = Value("maxSpeed", MaxSpeed);
        LaunchYaw = Value("launchYaw", LaunchYaw)!.Value; LaunchPitch = Value("launchPitch", LaunchPitch)!.Value;
        Jacobi = Value("jacobi", Jacobi)!.Value; Level = Value("level", Level)!.Value;
        Heading = Value("heading", Heading)!.Value; Yaw = Value("yaw", Yaw)!.Value;
        Pitch = Value("pitch", Pitch)!.Value; Roll = Value("roll", Roll)!.Value;
        Zoom = Value("zoom", Zoom)!.Value; Gain = Value("gain", Gain)!.Value;
    }

    public FrameState At(int index)
    {
        double u = Frames == 1 ? 0 : (double)index / (Motion is "loop" or "cycle" ? Frames : Frames - 1);
        double p = Motion switch
        {
            "loop" => .5 - .5 * Math.Cos(Math.Tau * u),
            "ease" => .5 - .5 * Math.Cos(Math.PI * u),
            _ => u
        };
        double Mix(string key, double start) => To.TryGetValue(key, out double target)
            ? start + (target - start) * (key == "yaw" && Motion == "loop" ? u : p) : start;
        double third = System == "triangle" ? Mix("third", Third ?? 1.0 / 3) : 0;
        double mu = Mix("mu", Mu ?? (System == "binary" ? .02 : (1 - third) / 2));
        double[]? initial = Initial;
        if (MovingStart && Initial is { } q)
            initial = [Mix("initialX", q[0]), Mix("initialY", q[1]), Mix("initialZ", q[2]), q[3], q[4], q[5]];
        double jacobi = Mix("jacobi", Jacobi);
        if (InitialSpeed is double speed && initial is { } pos)
        {
            // Moving the start at fixed speed gives each integration its own C.
            var field = new Gravity(this, mu, third);
            jacobi = field.TwicePotential(new(pos[0], pos[1], pos[2])) - speed * speed;
            if (!double.IsFinite(jacobi)) throw new CliException("Invalid potential at the launch position.");
        }
        return new FrameState(jacobi, mu, third, Mix("level", Level), Mix("heading", Heading),
            Mix("maxSpeed", MaxSpeed ?? double.PositiveInfinity), Mix("yaw", Yaw),
            Mix("pitch", Pitch) + Rock * Math.Sin(Math.Tau * u), Mix("roll", Roll), Mix("zoom", Zoom), Mix("gain", Gain),
            Mix("launchYaw", LaunchYaw), Mix("launchPitch", LaunchPitch), initial);
    }

    public void Validate()
    {
        if (Version != 1) throw new CliException("Expected a version 1 section recipe.");
        if (Launch is not ("section" or "volume" or "corners"))
            throw new CliException("Use launch section, volume or corners.");
        if (Launch == "corners" && (System != "square" || Initial == null || Fan <= 0 || Orbits % 4 != 0 || Orbits < 8))
            throw new CliException("Corners needs a square, an explicit initial state, a positive fan and a multiple of four orbits (at least eight).");
        if (System is not ("binary" or "triangle" or "square") || Dimensions is not (2 or 3))
            throw new CliException("Use binary, triangle or square in 2 or 3 dimensions.");
        if (System != "triangle" && (Third.HasValue || To.ContainsKey("third")) ||
            System == "square" && (Mu.HasValue || To.ContainsKey("mu")))
            throw new CliException("third requires triangle. Square masses are fixed.");
        if (!(Time > 0 && Time <= 1e8 && Step > 0 && Step <= .25 && Guard >= 1e-7 && Guard < .5 &&
             Tolerance > 0 && Tolerance <= .01 && Orbits > 0 && Orbits <= 1000000 && Seed > 0 && Seed <= int.MaxValue - Orbits))
            throw new CliException("Check integration time, step, guard, tolerance, seed and orbit count.");
        if (Window is < 0 or > 60 || Window > 0 && !MovingField)
            throw new CliException("Use a window radius of 0 to 60 frames. Smoothing requires a physical sweep.");
        if (Samples != 0 && (Samples < 2 || Samples > 1000000 || Frames < 2 || Window == 0 || Motion is "cycle" or "loop"))
            throw new CliException("Use 2 to 1000000 samples with a window and a linear or eased multi-frame sweep.");
        if (Interlace && (Window == 0 || Fan == 0 && Initial != null))
            throw new CliException("Interlacing requires a window and either generated launches or a fan.");
        if (Retries is < 0 or > 64 || Retries > 0 && Initial != null && Fan == 0)
            throw new CliException("Use up to 64 retries with a launch fan or generated starts.");
        int groups = Interlace ? (Samples == 0 ? Frames : Samples) : 1;
        if (Fan == 0 && Seed + (long)groups * Orbits * (Retries + 1) > int.MaxValue)
            throw new CliException("Too many launch IDs for the requested samples and retries.");
        if (!(Fan >= 0 && Fan <= 360) || Fan > 0 && Orbits < 2)
            throw new CliException("Use a fan width of 0 to 360 degrees with multiple orbits.");
        if (Dimensions == 2 && (LaunchPitch != 0 || To.ContainsKey("launchPitch")))
            throw new CliException("Launch pitch requires three dimensions.");
        if (InitialSpeed is double speed && (!(speed > 0) || Initial == null || To.ContainsKey("jacobi")))
            throw new CliException("A positive initial speed requires an explicit initial state and cannot be combined with a Jacobi sweep.");
        if (MovingStart && Initial == null)
            throw new CliException("Animating the launch position requires an explicit initial state.");
        if (Initial is { } q && (q.Length != 6 || Orbits != 1 && Fan == 0))
            throw new CliException("Use one initial x,y,z,dx,dy,dz or specify a fan for multiple orbits.");
        if (!Plane && !Peak && Event is not ("y-max" or "y-min" or "z-max" or "z-min" or "speed-max" or "speed-min"
            or "radius-max" or "radius-min" or "periapsis" or "apoapsis"))
            throw new CliException("Unknown section event.");
        if (Dimensions == 2 && Event.StartsWith('z')) throw new CliException("A z section needs three dimensions.");
        if (Direction is not ("up" or "down" or "both") || !Plane && Direction != "both")
            throw new CliException("Use up, down or both for plane crossings only.");
        if (!Plane && (Level != 0 || To.ContainsKey("level")) || !Peak && (Heading != 0 || To.ContainsKey("heading")))
            throw new CliException("Level needs a plane. Heading needs x-max or x-min.");
        if (NormalizeVelocity && (Event != "x" || System != "binary"))
            throw new CliException("Velocity normalization requires the binary x plane.");
        if (Width is < 2 or > 16384 || Height is < 2 or > 16384 || (long)Width * Height > 64000000 ||
            Frames is < 1 or > 1000000 || Poster < 0 || Poster >= Frames || !(Fps > 0 && Fps <= 1000))
            throw new CliException("Check width, height, frame count, poster index and fps.");
        if (Motion is not ("linear" or "cycle" or "ease" or "loop"))
            throw new CliException("Use linear, cycle, ease or loop motion.");
        if (Blend is not ("additive" or "density" or "heat"))
            throw new CliException("Use blend additive, density or heat.");
        Flight?.Validate();
        if (View is not { Length: 4 } || !(View[1] > View[0] && View[3] > View[2]) ||
           Range is not { Length: 2 } || Range[0] == Range[1] || string.IsNullOrEmpty(Axes) ||
           string.IsNullOrEmpty(Color) || string.IsNullOrEmpty(Palette) || !(Size >= .5 && Size <= 4))
            throw new CliException("Specify axes, color, palette, range, size and an ordered left,right,bottom,top view.");
        if (To.ContainsKey("maxSpeed") && !MaxSpeed.HasValue) throw new CliException("Set maxSpeed before animating it.");
        foreach (var key in To.Keys)
            if (key is not ("jacobi" or "mu" or "third" or "launchYaw" or "launchPitch" or "initialX" or "initialY" or "initialZ" or
                "level" or "heading" or "maxSpeed" or "yaw" or "pitch" or "roll" or "zoom" or "gain"))
                throw new CliException($"Unknown animation parameter '{key}'.");
        try { _ = JsonSerializer.Serialize(this, Json); }
        catch (ArgumentException) { throw new CliException("All parameters must be finite."); }
        // Check endpoints even for cyclic playback and single-frame previews.
        var ends = this with { Motion = "linear", Frames = 2, Rock = 0 };
        foreach (var f in new[] { ends.At(0), ends.At(1) })
        {
            if (!(f.Zoom > 0 && f.Gain > 0 && f.MaxSpeed > 0 && Math.Abs(f.Heading) < 90 && f.Jacobi > 0) ||
               System == "triangle" && f.Third <= 0)
                throw new CliException("Use positive zoom, gain, speed cutoff, masses and Jacobi constant. Keep heading strictly within ±90 degrees.");
            Gravity g = Field(f);
            if (f.Initial is { } p)
            {
                if (!(p[0] * p[0] + p[1] * p[1] < Gravity.Radius * Gravity.Radius && Math.Abs(p[2]) < Gravity.Radius) ||
                    Dimensions == 2 && (p[2] != 0 || p[5] != 0))
                    throw new CliException("Keep the initial position inside the cylinder, with z=dz=0 for planar runs.");
                g.Launch(this, Seed, f);
            }
            if (NormalizeVelocity) f.VelocityScale(g);
        }
    }

    public Gravity Field(FrameState f)
    {
        var g = new Gravity(this, f.Mu, f.Third);
        double limit = g.BoundaryUpperBound();
        if (!(f.Jacobi > limit + Tolerance))
            throw new CliException($"Jacobi constant {f.Jacobi:G8} must exceed the escape barrier {limit:G8} plus tolerance.");
        return g;
    }
}

internal readonly record struct FrameState(double Jacobi, double Mu, double Third, double Level, double Heading,
    double MaxSpeed, double Yaw, double Pitch, double Roll, double Zoom, double Gain, double LaunchYaw, double LaunchPitch,
    double[]? Initial)
{
    public double Slope => Math.Tan(Heading * Math.PI / 180);
    public double VelocityScale(Gravity g)
    {
        double v2 = g.TwicePotential(new(Level, 0, 0)) - Jacobi;
        if (!double.IsFinite(v2) || v2 <= 0) throw new CliException("Cannot normalize at a primary or forbidden point.");
        return 1 / Math.Sqrt(v2);
    }
}
