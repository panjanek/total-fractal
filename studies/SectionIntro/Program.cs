using System.Diagnostics;
using System.Globalization;
using TotalFractal.Infrastructure;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 2)
{
    Console.WriteLine("SectionIntro <1|2|3|4|all|opening> <folder> [--height 720] [--fps 60] [--ss 2] [--stills 3,7,18,35] [--music path] [--duration seconds]");
    return 0;
}
string? Option(string name)
{
    int i = Array.IndexOf(args, name);
    return i < 0 ? null : args[i + 1];
}
bool opening = args[0] == "opening";
string? music = Option("--music") is string path ? Path.GetFullPath(path) : null;
if (music != null)
{
    if (!opening) throw new ArgumentException("--music applies to the opening only.");
    if (!File.Exists(music)) throw new FileNotFoundException("Music file not found.", music);
}
int height = int.Parse(Option("--height") ?? (opening ? "1080" : "720")), width = height * 16 / 9;
int fps = int.Parse(Option("--fps") ?? "60");
string dir = Path.GetFullPath(args[1]);
double[]? stills = Option("--stills")?.Split(',').Select(double.Parse).ToArray();
int ss = int.Parse(Option("--ss") ?? "2");
if (height < 180 || height % 18 != 0 || fps < 1 || ss is not (1 or 2))
    throw new ArgumentException("Use a height divisible by 18, a positive frame rate and --ss 1 or 2.");
Directory.CreateDirectory(dir);
using var render = new Raster(width, height, ss);
foreach (int i in args[0] == "all" ? new[] { 1, 2, 3, 4 } : new[] { opening ? 2 : int.Parse(args[0]) })
{
    Study s = Study.Choose(i, opening);
    if (!opening && Option("--duration") != null) throw new ArgumentException("--duration applies to the opening only.");
    double requested = Option("--duration") is string length ? double.Parse(length) : s.Duration;
    if (!(requested >= 1 && requested * fps <= int.MaxValue)) throw new ArgumentException("Invalid movie duration.");
    int frames = (int)Math.Round(requested * fps);
    double duration = (double)frames / fps;
    double rate = s.Duration / duration;
    if (stills?.Any(t => !(t >= 0 && t <= duration)) == true)
        throw new ArgumentException($"Still times must be between 0 and {duration} seconds.");
    var watch = Stopwatch.StartNew();
    Orbit orbit = new(s);
    var film = new Film(s, orbit);
    string file = Path.Combine(dir, s.Name);
    if (stills != null)
    {
        foreach (double t in stills)
            ScreenshotWriter.Save(film.Frame(render, t * rate), width, height, $"{file}-{t:00.000}.png");
        continue;
    }
    var ff = new ProcessStartInfo("ffmpeg")
    {
        UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true,
        WorkingDirectory = AppContext.BaseDirectory
    };
    foreach (string arg in new[]{"-v","error","-y","-f","rawvideo","-pix_fmt","bgra","-s",$"{width}x{height}",
        "-r",$"{fps}","-i","pipe:0"})
        ff.ArgumentList.Add(arg);
    if (music != null)
    {
        ff.ArgumentList.Add("-i");
        ff.ArgumentList.Add(music);
    }
    // Both versions are encoded from the original render, with no intermediate compression.
    void Output(string path, bool captions)
    {
        string title = captions ? "ass=Opening.ass," : "";
        // Evaluate captions on the original shot clock, then restore output timestamps.
        if (captions && rate != 1)
            title = $"settb=AVTB,setpts=PTS*{rate},ass=Opening.ass,setpts=N/({fps}*TB),";
        ff.ArgumentList.Add("-map");
        ff.ArgumentList.Add("0:v:0");
        if (captions && music != null)
        {
            // Ignore album art. Preserve the opening beat and prevent a click
            // at the edit with a 25 ms fade on the preview's audio only.
            string trim = $"atrim=duration={duration},asetpts=PTS-STARTPTS,afade=t=out:st={duration - .025}:d=0.025";
            foreach (string arg in new[] { "-map", "1:a:0", "-af", trim, "-c:a", "aac", "-b:a", "320k" })
                ff.ArgumentList.Add(arg);
        }
        foreach (string arg in new[]{"-vf",$"vflip,{title}scale=out_color_matrix=bt709,format=yuv420p",
            "-c:v","libx264","-preset","fast","-crf",opening ? "12" : "14","-colorspace","bt709","-color_primaries","bt709",
            "-color_trc","bt709","-movflags","+faststart",path+".part.mp4"})
            ff.ArgumentList.Add(arg);
    }
    Output(file, opening);
    if (opening) Output(file + "-clean", false);
    using var encoder = Process.Start(ff)!;
    double shot = i switch { 1 => 8.46, 2 => 5.96, 3 => 7.35, _ => 7.19 };
    using (var stdin = encoder.StandardInput.BaseStream)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            double t = (double)frame / fps * rate;
            byte[] data = film.Frame(render, t);
            stdin.Write(data);
            if (!opening && (frame == (int)Math.Round(shot * fps) || frame == 18 * fps || frame == frames - 1))
                ScreenshotWriter.Save(data, width, height, file + (frame == frames - 1 ? "-section" : frame == 18 * fps ? "-build" : "") + ".png");
            if (frame % (fps * 4) == 0) Console.WriteLine($"{s.Name} {t}s | {watch.Elapsed.TotalSeconds:F2}s elapsed");
        }
    }
    encoder.WaitForExit();
    if (encoder.ExitCode != 0) throw new Exception($"Encoder returned {encoder.ExitCode}.");
    File.Move(file + ".part.mp4", file + ".mp4", true);
    if (opening) File.Move(file + "-clean.part.mp4", file + "-clean.mp4", true);
    Console.WriteLine($"Ready: {file}.mp4 | {watch.Elapsed.TotalSeconds:F1}s");
}
return 0;
