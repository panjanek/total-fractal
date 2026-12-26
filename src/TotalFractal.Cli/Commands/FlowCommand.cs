using TotalFractal.Cli.Flows;
using TotalFractal.Cli.Output;
using TotalFractal.Infrastructure;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Commands;

internal static class FlowCommand
{
    public static int Run(CliArgs args)
    {
        string? input = args.Positional();
        if (args.Flag("help") || input == "help")
        {
            Console.WriteLine(Help);
            return 0;
        }
        try
        {
            return Render(args, input ?? throw new CliException("Give a system or a .flow.json file. See 'tfractal flow --help'."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            throw new CliException($"flow: {ex.Message}");
        }
    }

    private static int Render(CliArgs a, string input)
    {
        var recipe = input.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? FlowRecipe.Load(input) : new FlowRecipe { System = input };
        recipe.Apply(a);
        var plan = new FlowPlan(recipe);
        bool check = a.Flag("check");
        string? save = a.Str("save-recipe");
        string? output = a.Str("out");
        int? frame = a.Has("frame") ? a.Int("frame", 0) : null;
        var job = new FrameJob
        {
            Width = plan.Width, Height = plan.Height, Video = a.Str("video"), Fps = recipe.Fps,
            Ffmpeg = a.Str("ffmpeg", "ffmpeg"), Codec = a.Str("codec", "libx264"), Crf = a.Int("crf", 18),
            Start = a.Int("start", 0), End = a.Int("end", plan.Count), Every = a.Int("every", 1),
            Overwrite = a.Flag("overwrite")
        };
        a.EnsureAllUsed();
        if (output == null && job.Video == null && !check && save == null)
        {
            if (plan.Count > 1 && frame == null)
                throw new CliException("Give --video FILE.mp4, --out DIR or --frame N --out FILE.png.");
            output = $"{recipe.System}-{recipe.Plot}.png";
        }
        bool still = output?.EndsWith(".png", StringComparison.OrdinalIgnoreCase) == true;
        if (!still) job.OutDir = output;
        if (output?.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) == true)
            throw new CliException("Use --video FILE.mp4 for a movie.");
        if (frame.HasValue && !still && !check)
            throw new CliException("Use --frame with --out FILE.png.");
        if (still && (job.Video != null || a.Has("start") || a.Has("end") || a.Has("every")))
            throw new CliException("For a sequence use --out DIR. A single PNG takes --frame N.");
        if (job.Start < 0 || job.Start >= job.End || job.End > plan.Count || job.Every < 1)
            throw new CliException($"Use 0 <= start < end <= {plan.Count} and every >= 1.");
        if (job.Video != null && ((plan.Width | plan.Height) & 1) != 0)
            throw new CliException("Video needs an even width and height.");
        if (job.Crf is < 0 or > 51) throw new CliException("Use crf in 0..51.");
        if (frame != null) plan.At(frame.Value);
        if (save != null && !save.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new CliException("Use --save-recipe FILE.flow.json.");

        Console.WriteLine($"{plan.Description}, {plan.Width}x{plan.Height}, {plan.Count} frame(s) at {recipe.Fps} fps ({recipe.Motion})");
        if (save != null)
        {
            recipe.Save(save);
            Console.WriteLine($"wrote {save}");
        }
        if (check || (output == null && job.Video == null))
        {
            Console.WriteLine($"frame {frame ?? 0}: {plan.At(frame ?? 0)}");
            if (frame == null && plan.Count > 1) Console.WriteLine($"frame {plan.Count - 1}: {plan.At(plan.Count - 1)}");
            return 0;
        }

        using var context = new OffscreenContext(64, 64);
        using IFlowRenderer renderer = plan.CreateRenderer();
        if (still)
        {
            var pixels = new byte[plan.Width * plan.Height * 4];
            renderer.Render(plan.At(frame ?? 0), pixels);
            ScreenshotWriter.Save(pixels, plan.Width, plan.Height, output!);
            Console.WriteLine($"wrote {output} (frame {frame ?? 0})");
            return 0;
        }
        return FrameOutput.Write(job, plan.Count, recipe.Fps, plan.Description,
            (index, buffer, _) => renderer.Render(plan.At(index), buffer));
    }

    private const string Help = """
tfractal flow SYSTEM|FILE.flow.json [options]

  double-gyre (gyre)      --plot ftle   --direction both|forward|backward
      --excursion .25 --amplitude .1 --period 10 --phase 0 --time 17 --dt .08
  three-body (binary)     --plot contact   --axes x,y  (choose two of x,y,vx,vy)
      --mu .5 --radius .05 --exit-radius 4 --x 0 --y 0 --vx 0 --vy 0 --time 10 --dt .012
      Or give both plane directions --u 1,0,0,0 --v 0,1,0,0 in x,y,vx,vy order.
  scattering              --plot combined|deflection|delay   --mu .31 --softening .05
      --axes angle,impact --speed .84  or  --axes angle,speed --impact -.19
      --exit-radius 4 --time 26 --dt .023   (entry angle in radians)
      Angles use --colormap cyclic. Delay uses --colormap ember --secondary ice.
  duffing                 --plot section|bifurcation|stability
      section (default)   --amplitude .39 --omega 1.2 --damping .15 --phase 0
      bifurcation         --half-range .19 --omega 1.2 --damping .2 --phase 0
      Both use --orbits 65536 --hits 64 --warmup 110 --dt .05 --gamma .86 --knee .22
      --exposure 145 (section) or 28 (bifurcation)
      stability           --damping .2 --x 1 --velocity 0 --discard .4 --time 360 --dt .06

  black-holes (holes)     --plot capture|lens   --layout ring|line|tetrahedron|octahedron|cube --holes 5
      --mass .32 --radius 2 --spin 0 --distance 14 --yaw 35 --pitch 30 --roll 0 (degrees)
      --sky camera|world --exit-radius 100 --time 180 (ray length) --dt .1 (step / distance to a hole)
      capture colours each hole with --secondary NAME. lens leaves them black.
  chain                   --plot snap|stretch   --atoms 10 --mode 3 --mixing 0 --damping .1 --break-length 2.6
      A row of atoms pulled apart from one end. Across: base-2 log of the pulling speed.
      Up: strength of the shake at the start. --time 160 --dt .02
      snap colours the bond that breaks first. stretch shows how far the chain got, with --gain 4.

  View      --view cx,cy,halfHeight --width W --height H --colormap NAME
            Fields use --ss 2. Two-palette plots take --secondary NAME. Three-body takes --exit-map NAME.
  Motion    --frames N or --duration SECONDS, --fps 30. Prefix a physical parameter with
            --to- to animate it, e.g. --to-phase 1, --to-mu .4, --to-time 20 or --to-view X,Y,H.
            Linear by default. --cycle excludes the last endpoint. --loop goes out and back.
  Output    --out FILE.png [--frame N] or --out DIR and/or --video FILE.mp4
            Sequences accept --start N --end N (exclusive) --every N --overwrite
            Video accepts --ffmpeg PATH --codec libx264 --crf 18.
  Recipes   --check (no GPU) --save-recipe FILE.flow.json. See examples/flows.

  tfractal flow double-gyre --phase .12 --out runs/gyre.png
  tfractal flow three-body --mu .35 --axes vx,vy --out runs/launch.png
  tfractal flow examples/flows/scattering.flow.json --video runs/scattering.mp4
  tfractal flow duffing --to-phase 1 --cycle --frames 180 --video runs/strobe.mp4
""";
}
