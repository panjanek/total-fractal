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
            if (args.Command == "billiard")
                return BilliardCommand.Run(args);
            if (args.Command is "section" or "sections")
                return SectionCommand.Run(args);
            if (args.Command == "flow")
                return FlowCommand.Run(args); // recipe validation and help run without a GL context
            if (args.Flag("help"))
            {
                Console.WriteLine(Help.Text);
                return 0;
            }

            // Polynomial commands share one offscreen GL context. The CPU renderers return
            // above, and flow creates its own context only when it needs to render.
            using var gl = new OffscreenContext(64, 64);
            return args.Command switch
            {
                "render" => RenderCommand.Run(args),
                "score" => ScoreCommand.Run(args),
                "search" => SearchCommand.Run(args),
                "path" => PathCommand.Run(args),
                "frames" => FramesCommand.Run(args),
                "take" => TakeCommand.Take(args),
                "bake" => TakeCommand.Bake(args),
                "reel" => ReelCommand.Run(args),
                "recipe" => RecipeCommand.Run(args),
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

Start with a simulation recipe. Use --check to validate or --video FILE.mp4 to animate.
  tfractal billiard examples/billiards/lantern.billiard.json --frame 414 --out runs/lantern.png
  tfractal section examples/sections/03-swallowtail.section.json --frame 55 --out runs/swallowtail.png
  tfractal flow examples/flows/scattering.flow.json --out runs/flyby.png
  Billiards and gravitational sections run on the CPU. Flow rendering uses OpenGL 4.5.

Workflow for a polynomial escape video:
  1. tfractal search --prior sprott --n 20000 --out runs/s1      (look at runs/s1/sheet.png)
  2. tfractal path --candidates runs/s1/candidates.csv --keys sprott-1-124,nearz2-1-77,... --out runs/p1/path.json
  3. tfractal frames --path runs/p1/path.json --width 1920 --height 1080 --ss 3 --out runs/p1/frames
     (or --video runs/p1/video.mp4 to pipe straight into ffmpeg)

Workflow for an orbit-view (strange attractor) video:
  1. tfractal search --mode attractor --n 300000 --out runs/a1    (look at runs/a1/sheet.png)
  2. tfractal path --mode walk --candidates runs/a1/attractors.csv --key att-1-161672 --duration 20 --out runs/w1/path.json
  3. tfractal frames --path runs/w1/path.json --width 1920 --height 1080 --video runs/w1/video.mp4

Polynomial take and reel recipes (see examples/takes and README)
  tfractal recipe check x.take.json       validate, rate the keys, print the timeline
  tfractal take x.take.json --profile preview    bake if the recipe changed, then render x_preview.mp4
  (or: tfractal path ... --save-recipe x.take.json to turn a command-line experiment into a recipe)
  tfractal reel x.reel.json --profile preview    takes cut on the bars of a song, cross-faded, with the music

Coefficients are comma-separated numbers: 12 (a1..a12) for the quadratic map
  x' = a1 + a2 x + a3 y + a4 x^2 + a5 xy + a6 y^2
  y' = a7 + a8 x + a9 y + a10 x^2 + a11 xy + a12 y^2
or 20 (a1..a20) for a cubic map, which adds
  x' += a13 x^3 + a14 x^2 y + a15 x y^2 + a16 y^3
  y' += a17 x^3 + a18 x^2 y + a19 x y^2 + a20 y^3
or a preset: "z2" (z^2 + c with c = 0), "z3" (z^3 + c with c = 0), "identity".
One family per take or path; a recipe's "family": "cubic" (path --family cubic) lifts quadratic keys.

Commands:
  billiard Collision maps, return surfaces and phase portraits (tfractal billiard --help).
           tfractal billiard examples/billiards/lantern.billiard.json --video runs/lantern.mp4

  section  Poincare sections of long gravitational orbits (tfractal section --help).
           tfractal section examples/sections/01-solar-lace.section.json --video runs/lace.mp4
           tfractal section --event x --axes dx,dy --out runs/velocities.png

  flow     Continuous systems with their own *.flow.json recipes (tfractal flow --help).
           tfractal flow double-gyre --time 17 --ss 3 --out runs/gyre.png
           tfractal flow three-body --axes x,y --mu 0.4 --out runs/binary.png
           tfractal flow scattering --plot deflection --out runs/deflection.png
           tfractal flow duffing --to-phase 1 --cycle --frames 180 --video runs/duffing.mp4

  render   One still image.
           --coeffs LIST|z2  --panel escape|coeffs|grid|orbits|ghost|slice|lyapunov|basins  --width 1920 --height 1080  --ss 1
           --view cx,cy,halfHeight (default: auto-framed for escape, 0,0,2.5 otherwise)
           --maxiter 5000  --colormap magma|inferno|ice|ember|neon|ink|viridis|gradient|monochrome|classic|spectral  --color-scale 0.12  --pair 1,7 (coeffs panel)
           --thumbnails  grid: --axis 20 --points 1000 --iterations 1 --plotall --splat 1 --intensity 0.5
           orbits (auto-framed from one long orbit; default colormap ice, or spectral/classic with --color-by):
             --ppp 64 (points per pixel) or --seeds N  --transient 60 --plotted 100 --gamma 1 --knee 0.6
             --exposure Q (default: measured)  --rng 12345  --cycles hide|show
             --color-by density|speed|direction|stretch (colour by a per-point attribute; density = brightness only)
           ghost (an attractor pushed just past its crisis: every orbit escapes, after lingering; prints the pushed --coeffs):
             --along auto|-a1|a7|... (push direction; auto = nearest crisis along +-a1 or +-a7)
             --escape 300 (median escape time to push to) or --push P (a fixed push; needs --along)
             --maxiter 3000 --min-escape 20 (orbits leaving sooner are not drawn)  --ppp 64 or --seeds N
             --gamma 1 --knee 0.6 --rng 12345 --exposure Q  --color-by density|direction  --colormap ice
           slice / lyapunov (a plane of maps through --coeffs; --view is in coefficient units, default centred on the map):
             --axes a1,a7 (the plane)  --toward a4,a10|random --turn 0 (degrees towards them; random uses --seed 1)
             --span 1.2 (slice) / 0.3 (lyapunov) (half-height)  --start x,y (default: each map's critical point)
             --maxiter 4000  --colormap magma / ice  --inside-palette ice / inferno (or none)  --marker
             --color-scale 0.12 (slice: escape ramp) / 0.5 (lyapunov: exponent at which colours saturate)
             --edge glow|split|dark (lyapunov: how the stable and chaotic sides meet at exponent 0; split = a
               hard jump, which shows the noisy sign of near-zero exponents as speckle)
             --critical one|both (cubic slices: also the second critical point's orbit; the copies of the set
             that only one point keeps take --copy-palettes, default ember,viridis)
           basins (each start point coloured by the attractor it ends on; auto-framed on the points that stay
             bounded; prints the census of attractors):
             --maxiter 1000  --colormap neon (the strange set)  --cycle-palettes ember,ice,viridis,inferno (one per cycle)
             --escape-palette magma|none  --color-scale 0.035 (how fast shading fades with settling time)
             --phase-shade 0.7 (0..1: a cycle's basin split by the point orbits settle at)
             --settle 128 (steps in a row on the strange set that end an orbit; 0 = run to maxiter)  --census-seeds 4096
           --out render.png

  score    Metrics + auto-framed --view for given coefficient sets.
           --coeffs LIST and/or --keyfile FILE (one set per line, optional "label " prefix)
           --maxiter 2000  --aspect 16:9  --sheet thumbs.png

  search   Random sampling of the coefficient space, scored on the GPU.
           --prior sprott|nearz2|norm|wide, or cubic: nearz3|sprott3|odd3 (comma list mixes priors of one family)
           --family quadratic|cubic (default: the priors' family; cubic alone = nearz3,sprott3,odd3; else sprott)
           --n 5000  --seed 1  --maxiter 2000  --aspect 16:9  --sheet 64 (top N on sheet.png)
           --thumb 256 (thumbnail width)  --out DIR (required; writes candidates.csv, sheet.png)
           --mode attractor: strange attractors for the orbit view (CPU, one long orbit per sample)
             --n 300000 --seed 1 --range 1.2 (coefficients uniform in [-range, range])  --aspect 16:9
             --dmin 0 --dmax 3 --fmin 0.05 (dimension / fill filter)  --rank score|robust
             --robust-top 500 --robust-radius 0.15 --robust-samples 48  --sheet 48 --thumb 320 --colormap ice
             --out DIR (writes attractors.csv, sheet.png)
             --family cubic  --prior sprott3 (default for cubic) | odd3 (linear + cubic terms only)
                             | lift (--library attractors.csv of quadratic ones, --library-top 500)
             --cubic-range (cubic terms uniform in [-r, r]; default range/2, 0.2 for lift)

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
           --family cubic (lift quadratic keys to cubic maps; default the keys' family)
           --mode walk|loop|tour: orbit-view paths around attractors from 'search --mode attractor'
             start: --key ID --candidates attractors.csv, or --coeffs LIST; tour: --keys ID,ID,... or --keyfile FILE
             --duration 30 or --frames N  --fps 30  --cam-smooth 0.5  --aspect 16:9
             walk/tour: --step 0.005 (coefficient units per frame) --jitter 0.08 --seed 1
                        --min-fill (default half the start's) --min-lyap (default half the start's, max 0.05)
             loop: --planes 12 --scale 0.9 --seed 1     tour: --xfade 1 (seconds)
             render defaults stored in the file: --colormap ice --ppp 64 --transient 60 --plotted 100 --gamma 1 --knee 0.6
             --out path.json (also writes <name>_strip.png)
           --save-recipe x.take.json: also write the equivalent recipe ('tfractal bake' it to get this path back)

  frames   Render a path to a PNG sequence and/or a video (ffmpeg on PATH or --ffmpeg).
           --path path.json  --width 1920 --height 1080  --ss 2 (supersampling per axis; 3 for final quality)
           --out DIR (frame_00000.png ...; existing frames are skipped unless --overwrite)
           --video out.mp4  --codec libx264|libx265  --crf 18  --ffmpeg PATH
           --start 0 --end N --every 1  --maxiter/--colormap/--color-scale override the path file
           --dissolve 0.5 (seconds of cross-dissolve over bifurcation flashes; 0 = off)
           orbit paths: --ppp/--seeds/--transient/--plotted/--gamma/--knee/--rng/--cycles/--color-by override the file,
             --exposure-scale 1 (> 1 darker, < 1 brighter); --ss/--maxiter are not used
           ghost paths: --ppp/--seeds/--gamma/--knee/--rng/--min-escape/--color-by/--exposure-scale/--maxiter
           slice / lyapunov paths: --inside-palette NAME|none  --marker on|off  --copy-palettes A,B (critical both)
             --edge glow|split|dark (lyapunov)
           basins paths: --cycle-palettes LIST --escape-palette NAME|none --phase-shade --settle

  take     Render a recipe: bake it when it is missing or stale, then render with a quality profile.
           tfractal take FILE.take.json  --profile draft|preview|final|4k (default preview; profiles.json next
             to the recipe or --profiles FILE adds/overrides profiles)
           --video FILE (default <recipe>_<profile>.mp4) and/or --out DIR (PNG frames)  --bake FILE (default <recipe>.bake.json)
           --rebake (always re-bake)  --frozen (never re-bake: render the existing bake as it is)
           profile overrides: --width --height --ss --ppp --seeds --codec --crf --every --maxiter-scale --fps
             (profile field maxIterScale: multiplies the iteration limits, for quick drafts; fps renders the
             same motion at another frame rate, with a bake of its own: <recipe>_60fps.bake.json)
           --start 0 --end N --overwrite --writers N --ffmpeg PATH

  bake     Bake a recipe (per-frame path + strip) without rendering: tfractal bake FILE.take.json [--out FILE] [--force]

  reel     Join takes into one video on a piece of music: tfractal reel FILE.reel.json --profile NAME
           Each take gets a length in bars of the music (or seconds) and is stretched to it (times scale,
           speeds divide); cuts fall on the bar grid with cross-fades centred on them. The stretched recipes,
           their bakes and clips go to the work folder ("work" in the reel, or --work DIR); clips that are up
           to date are reused. --check (print the timeline only)  --video FILE  --rebake  --rerender
           profile overrides as for take; --profiles FILE (default profiles.json next to the reel)
           fps (profile field or --fps) other than the reel's: the same cuts at that rate, work files NN-take_60fps

  recipe   tfractal recipe check FILE.take.json [--bake FILE]   validate, rate keys, timeline, bake status
           tfractal recipe schema [--out DIR]   write tfractal.take.schema.json, tfractal.reel.schema.json and
             tfractal.profiles.schema.json
             (put "$schema": "<path>/tfractal.take.schema.json" in a recipe for editor completion and checks)
           Recipes can animate numbers ({"keys": [[t, value], ...]}: speed, zoom, colour scale, exposure,
           maxIter, plane turn), cross-fade palettes, hold and ease at keyframes, move only some coefficients
           ("dims"), trace a shape in two coefficients (motion "curve"), morph z^2 + c into z^3 + c keeping a
           fixed point's multiplier (motion "morph": "blend", "radius", "angle") and fade in/out - see README.
           Modes: escape, orbits, ghost (dying attractors: "ghost": {"along", "escape" or "push"}), slice and
           lyapunov (the last two show a "plane" of maps through each frame), basins (where start points end
           up: cycles, the strange set, escape; cycles are tracked so each keeps its colour along the take).

  bench    Render timings at 1080p and 4K (escape view), 720p/1080p/4K (orbit and ghost views) and 1080p/4K (slice, lyapunov, basins).
""";
}
