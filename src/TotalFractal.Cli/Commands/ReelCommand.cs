using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TotalFractal.Cli.Output;
using TotalFractal.Cli.Paths;
using TotalFractal.Cli.Recipes;

namespace TotalFractal.Cli.Commands;

/// <summary>
/// tfractal reel FILE.reel.json: every take stretched to its slot on the music's bar grid, written as a recipe
/// of its own into the work folder, baked and rendered there with a profile, then joined by ffmpeg with
/// cross-fades centred on the cuts and the music as the soundtrack. Bakes and clips that are up to date
/// (same stretched recipe, same profile) are reused, so changing one take re-renders only that one.
/// </summary>
public static class ReelCommand
{
    private static string F(double v, string format = "0.######") => v.ToString(format, CultureInfo.InvariantCulture);

    public static int Run(CliArgs a)
    {
        string reelPath = a.RequiredPositional("reel file (tfractal reel x.reel.json)");
        string profileName = a.Str("profile", Profiles.Default);
        string? profilesFile = a.Str("profiles");
        bool check = a.Flag("check"), rebake = a.Flag("rebake"), rerender = a.Flag("rerender");
        string? workArg = a.Str("work"), videoArg = a.Str("video");
        string ffmpeg = a.Str("ffmpeg", "ffmpeg");

        ReelRecipe reel = ReelFile.Load(reelPath);
        string reelDir = Path.GetDirectoryName(Path.GetFullPath(reelPath)) ?? ".";
        var (profiles, source) = Profiles.Load(profilesFile, reelDir);
        RenderProfile p = Profiles.Get(profiles, profileName);
        p.Width = a.Int("width", p.Width);
        if (a.Has("height"))
            p.Height = a.Int("height", 0);
        p.Ss = a.Int("ss", p.Ss);
        p.Ppp = a.Float("ppp", p.Ppp);
        p.Codec = a.Str("codec", p.Codec);
        p.Crf = a.Int("crf", p.Crf);
        p.MaxIterScale = a.Double("maxiter-scale", p.MaxIterScale);
        if (a.Has("fps"))
            p.Fps = a.Double("fps", reel.Fps);
        a.EnsureAllUsed();
        // Another rate than the screenplay's: the same cuts, with work files of their own (name_60fps).
        string rateTag = "";
        if (p.Fps is double fps && fps != reel.Fps)
        {
            if (!(fps > 0))
                throw new CliException("fps must be positive.");
            reel.Fps = fps;
            rateTag = $"_{F(fps, "0.###")}fps";
        }

        string? music = reel.Music is { } m ? Path.GetFullPath(Path.Combine(reelDir, m.File)) : null;
        if (music != null && !File.Exists(music))
            throw new CliException($"reel: music file not found: {music}");
        double? musicLength = music != null ? ProbeSeconds(music, ffmpeg) : null;
        ReelTimeline tl = ReelTimeline.Build(reel, reelDir, musicLength);
        if (musicLength is { } ml && tl.Seconds > ml + 0.01)
            Console.WriteLine($"warning: the takes run {tl.Seconds - ml:0.##} s past the end of the music ({ml:0.##} s); the end is silent.");

        // Every take stretched to its clip (slot plus the cross-fade halves), as a recipe of its own.
        var takes = tl.Slots.Select(s =>
        {
            TakeRecipe src = RecipeFile.Load(s.TakePath);
            TakeRecipe d = Retime.Stretch(src, s.Frames / tl.Fps, tl.Fps, reel.Aspect);
            Retime.AbsolutePaths(d, Path.GetDirectoryName(s.TakePath)!);
            d.SchemaRef = null;
            d.Name = $"{s.Index + 1:00}-{s.Stem}{rateTag}";
            d.Description = $"{s.Stem} stretched x{s.Frames / tl.Fps / src.Duration:0.###} ({F(src.Duration, "0.###")} s -> {F(s.Frames / tl.Fps, "0.###")} s) " +
                            $"for reel {reel.Name ?? Path.GetFileName(reelPath)}, from {s.TakePath}." + (src.Description is { } sd ? " " + sd : "");
            TakeResolver.Validate(d);
            return (slot: s, src, take: d);
        }).ToList();

        PrintTimeline(reel, reelPath, tl, music, musicLength, takes.Select(t => t.src.Duration).ToList());
        if (check)
            return 0;

        string work = Path.GetFullPath(workArg ?? (reel.Work is { } w ? Path.Combine(reelDir, w) : ReelFile.Stem(reelPath) + "_work"));
        Directory.CreateDirectory(work);
        string label = $"{profileName}{(source != null ? $" ({source})" : "")}";
        string profileJson = JsonSerializer.Serialize(p, RecipeFile.Json);
        var clips = new List<string>();
        var total = Stopwatch.StartNew();
        foreach (var (slot, _, take) in takes)
        {
            string stem = Path.Combine(work, take.Name!);
            string recipePath = stem + ".take.json", bakePath = stem + ".bake.json", clip = $"{stem}_{profileName}.mp4", stampPath = clip + ".stamp";
            RecipeFile.Save(take, recipePath);
            Console.WriteLine();
            Console.WriteLine($"== take {slot.Index + 1}/{tl.Slots.Count}: {take.Name}, {slot.Frames} frames");
            PathFile path = TakeCommand.EnsureBake(take, recipePath, bakePath, rebake, frozen: false);
            string stamp = Hash(File.ReadAllText(recipePath) + "\n" + profileJson + "\n" + path.Source?.Hash);
            if (!rerender && File.Exists(clip) && File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == stamp)
            {
                Console.WriteLine($"clip {clip} is up to date");
                clips.Add(clip);
                continue;
            }
            if (path.Frames.Count != slot.Frames)
                throw new CliException($"{bakePath}: {path.Frames.Count} frames, the slot needs {slot.Frames}.");
            File.Delete(stampPath);
            int rc = TakeCommand.Render(take, path, bakePath, p, label, new FrameJob { Video = clip, Ffmpeg = ffmpeg });
            if (rc != 0)
                return rc;
            File.WriteAllText(stampPath, stamp + Environment.NewLine);
            clips.Add(clip);
        }

        string output = Path.GetFullPath(videoArg ?? Path.Combine(work, $"{reel.Name ?? Path.GetFileName(ReelFile.Stem(reelPath))}_{profileName}.mp4"));
        Console.WriteLine();
        Console.WriteLine($"joining {clips.Count} clips{(music != null ? " with the music" : "")} -> {output}");
        var sw = Stopwatch.StartNew();
        Join(tl, reel, clips, music, musicLength, p, output, ffmpeg);
        Console.WriteLine($"joined in {sw.Elapsed.TotalSeconds:F1}s; reel done in {total.Elapsed.TotalMinutes:F1} min: {output} ({ReelFile.Clock(tl.Seconds)}, {tl.TotalFrames} frames)");
        return 0;
    }

    private static void PrintTimeline(ReelRecipe reel, string reelPath, ReelTimeline tl, string? music, double? musicLength, List<double> sourceDurations)
    {
        MusicSpec? m = reel.Music;
        Console.WriteLine($"reel {reel.Name ?? Path.GetFileName(reelPath)}: {tl.Slots.Count} takes, {ReelFile.Clock(tl.Seconds)} ({tl.TotalFrames} frames @ {F(tl.Fps, "0.##")} fps), " +
                          (tl.OverlapFrames > 0 ? $"{F(tl.OverlapFrames / tl.Fps, "0.###")} s cross-fades" : "hard cuts") +
                          $", fade in {F(reel.FadeIn, "0.##")} s, out {F(reel.FadeOut, "0.##")} s");
        if (m != null)
            Console.WriteLine($"music {Path.GetFileName(music)} ({F(musicLength ?? double.NaN, "0.##")} s): {F(m.Bpm, "0.###")} BPM, bars of {m.BeatsPerBar} beats = {F(tl.BarSeconds, "0.####")} s" +
                              (m.Offset != 0 ? $", first bar line at {F(m.Offset, "0.###")} s" : "") + (m.End is { } e ? $", ends at {F(e, "0.##")} s" : ""));
        Console.WriteLine("   #  take                              length        cut at    clip    stretch");
        foreach (ReelSlot s in tl.Slots)
        {
            ReelEntry e = s.Entry;
            string len = e.Bars is { } b ? $"{F(b, "0.##")} bar{(b == 1 ? "" : "s")}" : e.Seconds is { } sec ? $"{F(sec, "0.##")} s" : $"to end";
            if (e.ToEnd == true && !double.IsNaN(tl.BarSeconds))
                len += $" ({F((s.Cut1 - s.Cut0) / tl.BarSeconds, "0.##")})";
            double clip = s.Frames / tl.Fps;
            Console.WriteLine($"  {s.Index + 1,2}  {Trunc(s.Stem, 32),-32}  {len,-12}  {ReelFile.Clock(s.Cut0),8}  {F(clip, "0.00"),6} s  x{F(clip / sourceDurations[s.Index], "0.00")}");
        }
    }

    private static string Trunc(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "~";

    /// <summary>ffmpeg filter graph: the clips cross-faded at their overlaps (or concatenated), fades at both ends, the music under it.</summary>
    private static void Join(ReelTimeline tl, ReelRecipe reel, List<string> clips, string? music, double? musicLength, RenderProfile p, string output, string ffmpeg)
    {
        var args = new List<string> { "-hide_banner", "-loglevel", "error", "-stats", "-y" };
        foreach (string c in clips)
            args.AddRange(new[] { "-i", c });
        if (music != null)
            args.AddRange(new[] { "-i", music });

        double seconds = tl.Seconds, fps = tl.Fps;
        var g = new StringBuilder();
        for (int i = 0; i < clips.Count; i++)
            g.Append($"[{i}:v]settb=AVTB,setpts=PTS-STARTPTS,fps={F(fps)}[c{i}];");
        string last = "c0";
        if (tl.OverlapFrames > 0)
        {
            double d = tl.OverlapFrames / fps;
            for (int i = 1; i < clips.Count; i++)
            {
                g.Append($"[{last}][c{i}]xfade=transition=fade:duration={F(d)}:offset={F(tl.Slots[i].Frame0 / fps)}[x{i}];");
                last = $"x{i}";
            }
        }
        else if (clips.Count > 1)
        {
            g.Append(string.Concat(Enumerable.Range(0, clips.Count).Select(i => $"[c{i}]")) + $"concat=n={clips.Count}:v=1:a=0[x];");
            last = "x";
        }
        g.Append($"[{last}]");
        var post = new List<string>();
        if (reel.FadeIn > 0)
            post.Add($"fade=t=in:st=0:d={F(reel.FadeIn)}");
        if (reel.FadeOut > 0)
            post.Add($"fade=t=out:st={F(Math.Max(0, seconds - reel.FadeOut))}:d={F(reel.FadeOut)}");
        post.Add("format=yuv420p");
        g.Append(string.Join(",", post) + "[v]");
        if (music != null)
        {
            // The music runs from its start; where the reel ends before the music does, it fades out with the picture.
            bool cut = musicLength is { } ml && seconds < ml - 0.05;
            g.Append($";[{clips.Count}:a]atrim=0:{F(seconds)}" + (cut && reel.FadeOut > 0 ? $",afade=t=out:st={F(Math.Max(0, seconds - reel.FadeOut))}:d={F(reel.FadeOut)}" : "") + "[a]");
        }

        args.AddRange(new[] { "-filter_complex", g.ToString(), "-map", "[v]" });
        if (music != null)
            args.AddRange(new[] { "-map", "[a]", "-c:a", "aac", "-b:a", "192k" });
        args.AddRange(new[] { "-c:v", p.Codec, "-crf", p.Crf.ToString(CultureInfo.InvariantCulture), "-preset", "medium", "-r", F(fps), "-t", F(seconds) });
        if (p.Codec.Contains("265") || p.Codec.Contains("hevc"))
            args.AddRange(new[] { "-tag:v", "hvc1" });
        args.AddRange(new[] { "-movflags", "+faststart", output });
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        int rc = Run(ffmpeg, args, out _);
        if (rc != 0)
            throw new CliException($"ffmpeg exited with code {rc} while joining the reel (see its error above).");
    }

    /// <summary>Length of a media file in seconds (ffprobe next to ffmpeg, or on PATH).</summary>
    private static double ProbeSeconds(string file, string ffmpeg)
    {
        string dir = Path.GetDirectoryName(ffmpeg) ?? "";
        string ffprobe = dir.Length > 0 ? Path.Combine(dir, "ffprobe" + Path.GetExtension(ffmpeg)) : "ffprobe";
        int rc = Run(ffprobe, new[] { "-v", "error", "-show_entries", "format=duration", "-of", "default=noprint_wrappers=1:nokey=1", file }, out string stdout);
        if (rc != 0 || !double.TryParse(stdout.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double s))
            throw new CliException($"Could not read the length of {file} with {ffprobe} (give music.end, or pass --ffmpeg with ffprobe beside it).");
        return s;
    }

    private static int Run(string exe, IEnumerable<string> args, out string stdout)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        foreach (string arg in args)
            psi.ArgumentList.Add(arg);
        try
        {
            using Process proc = Process.Start(psi) ?? throw new CliException($"Could not start '{exe}'.");
            stdout = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();
            return proc.ExitCode;
        }
        catch (Win32Exception)
        {
            throw new CliException($"'{exe}' not found. Install ffmpeg, put it on PATH, or pass --ffmpeg C:\\path\\to\\ffmpeg.exe.");
        }
    }

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..16].ToLowerInvariant();
}
