using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TotalFractal.Cli.Recipes;

/// <summary>
/// A reel (*.reel.json): takes in order, each given a length in bars of a piece of music (or in seconds),
/// stretched to fill it, joined by cross-fades centred on the cuts, with the music as the soundtrack.
/// 'tfractal reel' writes each stretched take as a recipe of its own into the work folder, bakes and renders
/// it there with a quality profile (reusing what is up to date), then joins the clips with ffmpeg.
/// </summary>
[Description("tfractal reel: takes in order, cut on the bars of a piece of music (or at given lengths), each stretched to its slot, cross-faded, with the music as the soundtrack.")]
public sealed class ReelRecipe
{
    [JsonPropertyName("$schema")]
    [Description("Optional path or URL of the JSON schema, for editor completion ('tfractal recipe schema').")]
    public string? SchemaRef { get; set; }

    [Description("Reel format version. Currently 1.")]
    public int Version { get; set; } = 1;

    [Description("Optional label; names the output video (<name>_<profile>.mp4).")]
    public string? Name { get; set; }

    [Description("Optional free text.")]
    public string? Description { get; set; }

    [Description("The soundtrack and the bar grid the cuts fall on. Without it, give every take in seconds.")]
    public MusicSpec? Music { get; set; }

    [Description("Frames per second of every take and of the reel. Default 30.")]
    public double Fps { get; set; } = 30;

    [Description("Aspect ratio of every take (it replaces the takes' own): \"16:9\" or a number.")]
    [JsonConverter(typeof(NumberOrStringConverter))]
    public string Aspect { get; set; } = "16:9";

    [Description("Cross-fade at every cut, in seconds, centred on the cut (each take runs half of it past its slot at either end). 0 = hard cuts. Default 0.5.")]
    public double Xfade { get; set; } = 0.5;

    [Description("Fade in from black at the start, seconds. Default 1.")]
    public double FadeIn { get; set; } = 1;

    [Description("Fade out to black at the end, seconds. Default 3.")]
    public double FadeOut { get; set; } = 3;

    [Description("Folder for the stretched take recipes, their bakes and clips, and the reel video: absolute, or relative to the reel file. Default: <reel>_work next to it. --work overrides it.")]
    public string? Work { get; set; }

    [Description("The takes in order.")]
    public List<ReelEntry> Takes { get; set; } = new();
}

[Description("The soundtrack and its bar grid.")]
public sealed class MusicSpec
{
    [Description("Audio file (mp3, wav, flac, ...): absolute, or relative to the reel file.")]
    public string File { get; set; } = "";

    [Description("Tempo in beats per minute.")]
    public double Bpm { get; set; }

    [Description("Beats per bar: the unit takes' 'bars' count in. Default 4.")]
    public int BeatsPerBar { get; set; } = 4;

    [Description("Time of the first bar line, seconds into the music (a pickup before it goes to the first take). Default 0.")]
    public double Offset { get; set; }

    [Description("Where the reel ends, seconds into the music (it fades the music out there). Default: the end of the file.")]
    public double? End { get; set; }
}

[Description("One take of the reel: its recipe and how long it runs. Give exactly one of bars, seconds and toEnd.")]
public sealed class ReelEntry
{
    [Description("The take recipe (*.take.json), relative to the reel file.")]
    public string Take { get; set; } = "";

    [Description("Length in bars of the music (music.bpm and music.beatsPerBar); may be fractional. Cuts stay on the bar grid.")]
    public double? Bars { get; set; }

    [Description("Length in seconds (reels without music, or no bar grid).")]
    public double? Seconds { get; set; }

    [Description("Last take only: run to the end of the reel (music.end, or the end of the music file).")]
    public bool? ToEnd { get; set; }
}

/// <summary>One take's place in the reel: its slot between two cuts, and the frames its clip covers (slot plus half a cross-fade at each inner cut).</summary>
public sealed record ReelSlot(int Index, ReelEntry Entry, string TakePath, double Cut0, double Cut1, int Frame0, int Frame1)
{
    public int Frames => Frame1 - Frame0;
    public string Stem => Path.GetFileName(RecipeFile.Stem(TakePath));
}

/// <summary>Where every cut falls, in seconds and frames. Cuts are rounded to whole frames from their exact times, so they never drift.</summary>
public sealed class ReelTimeline
{
    public required List<ReelSlot> Slots { get; init; }
    public required double Fps { get; init; }
    public required int TotalFrames { get; init; }
    public required int OverlapFrames { get; init; }
    public double BarSeconds { get; init; } = double.NaN;
    public double Seconds => TotalFrames / Fps;

    public static ReelTimeline Build(ReelRecipe r, string reelDir, double? musicLength)
    {
        if (r.Takes.Count == 0)
            throw new CliException("reel: takes is empty.");
        if (!(r.Fps > 0))
            throw new CliException("reel: fps must be positive.");
        if (r.Xfade < 0 || r.FadeIn < 0 || r.FadeOut < 0)
            throw new CliException("reel: xfade, fadeIn and fadeOut must not be negative.");
        RecipeFile.ParseAspect(r.Aspect, "reel aspect");
        MusicSpec? m = r.Music;
        double bar = double.NaN;
        if (m != null)
        {
            if (!(m.Bpm > 0))
                throw new CliException("reel: music.bpm must be positive.");
            if (m.BeatsPerBar < 1)
                throw new CliException("reel: music.beatsPerBar must be at least 1.");
            bar = 60 / m.Bpm * m.BeatsPerBar;
        }
        bool anyBars = r.Takes.Any(e => e.Bars != null), anySeconds = r.Takes.Any(e => e.Seconds != null);
        if (anyBars && anySeconds)
            throw new CliException("reel: give the takes' lengths either all in bars or all in seconds (bars keep every cut on the music's bar grid).");
        if (anyBars && m is null)
            throw new CliException("reel: lengths in bars need music (bpm, beatsPerBar).");

        double? end = m?.End ?? musicLength;
        var cuts = new List<double> { 0 };
        double bars = 0;
        for (int i = 0; i < r.Takes.Count; i++)
        {
            ReelEntry e = r.Takes[i];
            string what = $"reel take {i + 1} ({e.Take})";
            int given = (e.Bars != null ? 1 : 0) + (e.Seconds != null ? 1 : 0) + (e.ToEnd == true ? 1 : 0);
            if (given != 1)
                throw new CliException($"{what}: give exactly one of bars, seconds and toEnd.");
            double cut;
            if (e.ToEnd == true)
            {
                if (i != r.Takes.Count - 1)
                    throw new CliException($"{what}: only the last take can run to the end.");
                cut = end ?? throw new CliException($"{what}: toEnd needs music (or music.end).");
            }
            else if (e.Bars is { } b)
            {
                if (!(b > 0))
                    throw new CliException($"{what}: bars must be positive.");
                bars += b;
                cut = m!.Offset + bars * bar;
            }
            else
            {
                if (!(e.Seconds > 0))
                    throw new CliException($"{what}: seconds must be positive.");
                cut = cuts[^1] + e.Seconds!.Value;
            }
            if (cut <= cuts[^1])
                throw new CliException($"{what}: ends at {cut:0.###} s, not after it starts ({cuts[^1]:0.###} s).");
            cuts.Add(cut);
        }

        int h = (int)Math.Round(r.Xfade * r.Fps / 2);
        int[] at = cuts.Select(t => (int)Math.Round(t * r.Fps)).ToArray();
        var slots = new List<ReelSlot>();
        for (int i = 0; i < r.Takes.Count; i++)
        {
            int f0 = i == 0 ? 0 : at[i] - h, f1 = i == r.Takes.Count - 1 ? at[^1] : at[i + 1] + h;
            if (at[i + 1] - at[i] < 2 * h + 2)
                throw new CliException($"reel take {i + 1} ({r.Takes[i].Take}): its slot ({(at[i + 1] - at[i]) / r.Fps:0.###} s) is too short for {r.Xfade:G3} s cross-fades.");
            string take = Path.GetFullPath(Path.Combine(reelDir, r.Takes[i].Take));
            if (!File.Exists(take))
                throw new CliException($"reel take {i + 1}: recipe not found: {take}");
            slots.Add(new ReelSlot(i, r.Takes[i], take, cuts[i], cuts[i + 1], f0, f1));
        }
        return new ReelTimeline { Slots = slots, Fps = r.Fps, TotalFrames = at[^1], OverlapFrames = 2 * h, BarSeconds = bar };
    }
}

/// <summary>Reading reel files.</summary>
public static class ReelFile
{
    public static ReelRecipe Load(string path)
    {
        if (!File.Exists(path))
            throw new CliException($"Reel not found: {path}");
        try
        {
            return JsonSerializer.Deserialize<ReelRecipe>(File.ReadAllText(path), RecipeFile.Json)
                   ?? throw new CliException($"{path}: empty reel.");
        }
        catch (JsonException e)
        {
            throw new CliException($"{path}: {RecipeFile.Explain(e)}");
        }
    }

    /// <summary>"dir/x.reel.json" -> "dir/x".</summary>
    public static string Stem(string reelPath)
    {
        string full = Path.GetFullPath(reelPath);
        string name = Path.GetFileName(full);
        foreach (string ext in new[] { ".reel.json", ".json" })
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                name = name[..^ext.Length];
                break;
            }
        return Path.Combine(Path.GetDirectoryName(full) ?? ".", name);
    }

    public static string Clock(double seconds)
        => $"{(int)(seconds / 60)}:{(seconds % 60).ToString("00.00", CultureInfo.InvariantCulture)}";
}
