using System.Text.Json;
using System.Text.Json.Serialization;

namespace TotalFractal.Cli.Billiards;

internal sealed record SamplingSpec
{
    public int Points { get; set; } = 3_000_000;
    public string Boundary { get; init; } = "outer";
    public int? Obstacle { get; init; }
    public int Seed { get; init; }
    public string Pattern { get; init; } = "r2";
}

internal sealed record PlotSpec
{
    public string Type { get; init; } = "surface";
    public required string Study { get; init; }
    public string Palette { get; set; } = "ultra";
    public double Gain { get; set; } = 1;
    public double Blur { get; init; } = .19;
    public double? SplatSigma { get; init; }
}

internal sealed record ObstacleChange(double? Radius = null, double? RadiusY = null);
internal sealed record TableChange(double? HalfLength = null, double? Radius = null,
    double? CapX = null, ObstacleChange[]? Obstacles = null);

internal sealed record BilliardTarget
{
    public double? PortraitZoom { get; init; }
    public MapChange? Map { get; init; }
    public TableChange? Table { get; init; }
    public CameraKey? Camera { get; init; }
    public double? Gain { get; init; }
}

internal sealed record BilliardRecipe
{
    public int Version { get; init; } = 1;
    public string? Name { get; init; }
    public PortraitSpec? Portrait { get; init; }
    public MapView? Map { get; init; }
    public TableSpec Table { get; init; } = new();
    public SamplingSpec Sampling { get; init; } = new();
    public required PlotSpec Plot { get; init; }
    public CameraKey Camera { get; init; } = new();
    public CameraKey[]? Path { get; init; }
    public BilliardTarget To { get; init; } = new();
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public double Fps { get; set; } = 30;
    public int Frames { get; set; } = 1;
    public int? Poster { get; set; }
    public string Motion { get; init; } = "linear";
    public double Ease { get; init; } = .48;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static BilliardRecipe Load(string file) =>
        JsonSerializer.Deserialize<BilliardRecipe>(File.ReadAllText(file), Json)
        ?? throw new CliException("Empty billiard recipe.");

    public void Save(string file)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file))!);
        File.WriteAllText(file, JsonSerializer.Serialize(this, Json));
    }

    public void Apply(CliArgs a)
    {
        if (Version != 1 || Table == null || Sampling == null || Camera == null || Plot == null || To == null)
            throw new CliException("Expected version 1 and non-null billiard settings.");
        Width = a.Int("width", Width);
        Height = a.Int("height", Height);
        Fps = a.Double("fps", Fps);
        int oldFrames = Frames;
        Frames = a.Int("frames", Frames);
        if (a.Has("duration"))
        {
            double count = a.Double("duration", 0) * Fps;
            if (a.Has("frames") || !(count >= .5 && count <= 1_000_000))
                throw new CliException("Give either --frames or a valid --duration in seconds.");
            Frames = (int)Math.Round(count);
        }
        if (Poster is int p && oldFrames > 1 && Frames != oldFrames)
            Poster = (int)Math.Round(p * (Frames - 1d) / (oldFrames - 1));
        Poster = a.Int("poster-frame", Poster ?? Frames / 2);
        Plot.Palette = a.Str("palette", Plot.Palette);
        Plot.Gain = a.Double("gain", Plot.Gain);
        if (Map != null) Map.Ss = a.Int("ss", Map.Ss);
        else Sampling.Points = a.Int("points", Sampling.Points);
    }
}
