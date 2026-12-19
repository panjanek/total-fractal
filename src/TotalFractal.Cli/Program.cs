using System.Globalization;
using TotalFractal.Cli.Commands;
using TotalFractal.Infrastructure;

namespace TotalFractal.Cli;

internal static class Program
{
    private static int Main(string[] argv)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        if (argv.Length == 0 || argv[0] is "help" or "--help" or "-h" or "/?")
        {
            Console.WriteLine(Help.Text);
            return argv.Length == 0 ? 1 : 0;
        }

        try
        {
            CliArgs args = CliArgs.Parse(argv);
            if (args.Flag("help"))
            {
                Console.WriteLine(Help.Text);
                return 0;
            }

            // One hidden GL 4.5 context for the whole run; every command renders offscreen into FBOs/buffers.
            using var gl = new OffscreenContext(64, 64);
            return args.Command switch
            {
                "render" => RenderCommand.Run(args),
                "score" => ScoreCommand.Run(args),
                "search" => SearchCommand.Run(args),
                "path" => PathCommand.Run(args),
                "frames" => FramesCommand.Run(args),
                "bench" => BenchCommand.Run(args),
                _ => throw new CliException($"Unknown command '{args.Command}'."),
            };
        }
        catch (CliException e)
        {
            Console.Error.WriteLine("error: " + e.Message);
            Console.Error.WriteLine("Run 'tfractal help' for usage.");
            return 2;
        }
    }
}

internal static class Help
{
    public const string Text = """
tfractal - headless renderer, parameter search and trajectory builder for TotalFractal

Workflow for a video:
  1. tfractal search --prior sprott --n 20000 --out runs/s1      (look at runs/s1/sheet.png)
  2. tfractal path --candidates runs/s1/candidates.csv --keys sprott-1-124,nearz2-1-77,... --out runs/p1/path.json
  3. tfractal frames --path runs/p1/path.json --width 1920 --height 1080 --ss 3 --out runs/p1/frames
     (or --video runs/p1/video.mp4 to pipe straight into ffmpeg)

Coefficients are 12 comma-separated numbers a1..a12 for
  x' = a1 + a2 x + a3 y + a4 x^2 + a5 xy + a6 y^2
  y' = a7 + a8 x + a9 y + a10 x^2 + a11 xy + a12 y^2
or the preset "z2" (z^2 + c with c = 0).

Commands:
  render   One still image.
           --coeffs LIST|z2  --panel escape|coeffs|grid  --width 1920 --height 1080  --ss 1
           --view cx,cy,halfHeight (default: auto-framed for escape, 0,0,2.5 otherwise)
           --maxiter 5000  --colormap magma|inferno|ice|ember|neon|ink|viridis|gradient|monochrome|classic  --color-scale 0.12  --pair 1,7 (coeffs panel)
           --thumbnails  grid: --axis 20 --points 1000 --iterations 1 --plotall --splat 1 --intensity 0.5
           --out render.png

  score    Metrics + auto-framed --view for given coefficient sets.
           --coeffs LIST and/or --keyfile FILE (one set per line, optional "label " prefix)
           --maxiter 2000  --aspect 16:9  --sheet thumbs.png

  search   Random sampling of the coefficient space, scored on the GPU.
           --prior sprott|nearz2|norm|wide (comma list mixes them; default sprott)
           --n 5000  --seed 1  --maxiter 2000  --aspect 16:9  --sheet 64 (top N on sheet.png)
           --thumb 256 (thumbnail width)  --out DIR (required; writes candidates.csv, sheet.png)

  path     Trajectory through keyframes -> path.json (per-frame coefficients + camera).
           Keyframes, one of:
             --keys ID,ID,...  with --candidates FILE[,FILE...] (IDs from search)
             --keyfile FILE    (coefficient sets, one per line)
             --auto --k 8      with --candidates (greedy chain of nearby high scorers; --seed, --min-score 0.6, --min-hop 0.6)
           --frames N or --duration 60 (seconds)  --fps 30  --loop (seamless loop back to the first key)
           --dead 0.2 (score treated as dead)  --repair-passes 6 (max; 0 = no waypoint repair)
           --pace 0.75 (share of visual vs. parameter speed)  --cam-smooth 0.5 (seconds)
           --eval-maxiter 2000  --aspect 16:9   render defaults stored in the file: --maxiter 5000 --colormap magma --color-scale 0.12
           --out path.json (also writes <name>_strip.png and <name>_dense.csv diagnostics)

  frames   Render a path to a PNG sequence and/or a video (ffmpeg on PATH or --ffmpeg).
           --path path.json  --width 1920 --height 1080  --ss 2 (supersampling per axis; 3 for final quality)
           --out DIR (frame_00000.png ...; existing frames are skipped unless --overwrite)
           --video out.mp4  --codec libx264|libx265  --crf 18  --ffmpeg PATH
           --start 0 --end N --every 1  --maxiter/--colormap/--color-scale override the path file
           --dissolve 0.5 (seconds of cross-dissolve over bifurcation flashes; 0 = off)

  bench    Render timings at 1080p and 4K.
""";
}
