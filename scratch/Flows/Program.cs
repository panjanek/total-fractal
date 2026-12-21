using System.Diagnostics;
using System.Globalization;
using OpenTK.Graphics.OpenGL4;
using TotalFractal.Cli;
using TotalFractal.Cli.Output;
using TotalFractal.Infrastructure;
using TotalFractal.Rendering;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 0 || args[0] == "help")
{
    Console.WriteLine("""
        Flows <preset> [--out path] [--height 480] [--width 854] [--dt h] [--repeat 1]
            [--view x,y,halfHeight] [--params a,b,c,d]
            [--frames n --fps 30 --to-params a,b,c,d [--loop | --cycle]]
        Fields: [--ss 1] [--time T] [--to-time T] [--plane origin4,u4,v4]
        Sections: [--orbits n] [--hits n] [--warmup n] [--palette name] [--exposure q]
        Experiments: [--variant n] [--lag n] [--spin turns] [--to-spin turns] [--thickness turns] [--xscale s]
        See scratch/Flows/README.md for the parameter order and examples.
        """);
    foreach (var (name, preset) in Shot.All)
        Console.WriteLine($"{name,-14} {preset}");
    return 0;
}
try
{
    var cli = CliArgs.Parse(args);
    if (!Shot.All.TryGetValue(cli.Command, out var shot)) throw new CliException("Unknown preset. Run Flows help.");
    int h = cli.Int("height", 480), w = cli.Int("width", (int)Math.Round(h * 8.0 / 9) * 2);
    int ss = cli.Int("ss", 1), count = cli.Int("frames", 1), fps = cli.Int("fps", 30);
    string file = cli.Str("out", $"runs/flows/{cli.Command}." + (count > 1 ? "mp4" : "png"));
    float[] view = cli.Floats("view", 3) ?? [shot.X, shot.Y, shot.HalfHeight];
    float[] par = cli.Floats("params", 4) ?? [shot.A, shot.B, shot.C, shot.D];
    float[] end = cli.Floats("to-params", 4) ?? par;
    float time = cli.Float("time", shot.Time), dt = cli.Float("dt", shot.Dt), until = cli.Float("to-time", time);
    bool loop = cli.Flag("loop");
    bool cycle = cli.Flag("cycle");
    if (cycle && loop) throw new CliException("Choose --cycle or --loop.");
    int repeats = cli.Int("repeat", 1);
    bool cloud = shot.Kernel is "abc" or "rossler";
    bool section = shot.Kernel is "section" or "duffing" or "fork" || cloud;
    int variant = (cloud || shot.Kernel is "rotation" or "scattering") ? cli.Int("variant",0) : 0;
    int lag = shot.Kernel=="rossler" ? cli.Int("lag",1) : 1;
    float thickness = shot.Kernel=="abc" ? cli.Float("thickness",0) : 0;
    float xScale = shot.Kernel=="rotation" ? cli.Float("xscale",.30f) : 1;
    if (shot.Kernel=="rossler")
    {
        time=cli.Float("spin",0);
        until=cli.Float("to-spin",time);
    }
    var sampling = section ? new Sampling(cli, shot.Kernel) : null;
    var plane = shot.Kernel is "pendulum" or "binary" or "lorenz" or "magnets" or "exchange"
        ? cli.Floats("plane",12) : null;
    cli.EnsureAllUsed();
    if (w is < 8 or > 8192 || h is < 8 or > 8192 || count < 1 || fps < 1 || repeats < 1 ||
        ss is < 1 or > 8 || !(view[2] > 0 && dt > 0) ||
        !float.IsFinite(time) || !float.IsFinite(until) ||
        (shot.Kernel!="rossler" && (time<=0 || until<=0)) ||
        Math.Max(until,time)/dt > 30000 || !view.Concat(par).Concat(end).Concat(plane ?? []).Append(dt).All(float.IsFinite))
        throw new CliException("Invalid dimensions, sampling or integration settings.");
    shot.Validate(par, dt);
    shot.Validate(end, dt);
    if (shot.Kernel=="rotation" && (time<1 || time!=until || time!=MathF.Round(time) ||
        !(float.IsFinite(xScale) && xScale>0) || time*Math.Tau/(.15*dt)>100_000))
        throw new CliException("Use an integer number of periods, a positive xscale and a shorter run or larger dt.");
    if (shot.Kernel is "exchange" or "scattering" && par[3]!=end[3])
        throw new CliException("Keep the display selector fixed over a take.");
    if (shot.Kernel == "pendulum" && par[3] != end[3])
        throw new CliException("Keep the pendulum display fixed over a take.");
    if (!file.EndsWith(count > 1 ? ".mp4" : ".png", StringComparison.OrdinalIgnoreCase))
        throw new CliException("Use .png for one frame or .mp4 for a movie.");
    if (count > 1 && ((w | h) & 1) != 0)
        throw new CliException("The YUV 4:2:0 video encoder needs an even width and height.");

    using var context = new OffscreenContext(32, 32);
    Console.WriteLine($"{GL.GetString(StringName.Renderer)} / {cli.Command} {w}x{h} ss{ss}");
    if (section && (ss != 1 || cli.Has("time") || cli.Has("to-time")))
        throw new CliException("Use --orbits and --hits for sections instead of --ss and --time.");
    using IPlot renderer = sampling == null ? new Fields(shot.Kernel, w, h, ss, plane, variant, xScale)
        : cloud ? new Clouds(shot.Kernel,w,h,sampling,variant,lag,thickness)
        : new Sections(shot.Kernel, w, h, sampling);
    var pool = new BufferPool(w*h*4, 4);
    using var sink = count > 1 ? new FfmpegSink(file, w, h, fps, "libx264", 15, "ffmpeg", pool) : null;
    var total = Stopwatch.StartNew();
    for (int i = 0; i < count; i++)
    {
        float u = count == 1 ? 0 : loop ? 0.5f-0.5f*MathF.Cos(MathF.Tau*i/count) : i/(cycle ? count : count-1f);
        float[] p = par.Zip(end, (a,b) => a+(b-a)*u).ToArray();
        byte[] frame = pool.Rent();
        for (int r = 0; r < repeats; r++)
        {
            var sw = Stopwatch.StartNew();
            renderer.Render(view, p, time+(until-time)*u, dt, frame);
            if (i % 15 == 0 || i == count-1)
                Console.WriteLine($"{i+1}/{count} render + readback {sw.Elapsed.TotalMilliseconds:F1} ms");
        }
        if (sink is null) ScreenshotWriter.Save(frame, w, h, file);
        else sink.Write(i, frame);
        if (sink?.Error is { } err) throw err;
    }
    sink?.Complete();
    if (sink?.Error is { } error) throw error;
    Console.WriteLine($"{file} in {total.Elapsed.TotalSeconds:F2}s");
    return 0;
}
catch (CliException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}

record Shot(string Kernel, float Time, float Dt, float X, float Y, float HalfHeight,
            float A=0, float B=0, float C=0, float D=0)
{
    public static readonly Dictionary<string, Shot> All = new()
    {
        ["lorenz"] = new("lorenz", 3.2f, .008f, 0, 27, 24, 28, 0, 0),
        ["stability"] = new("stability", 240, .08f, 1.15f, .43f, .36f, .2f, 1, 0, .45f),
        ["magnets"] = new("magnets", 35, .02f, 0, 0, 1.6f, .22f, .28f, .2f, 0),
        ["gyre"] = new("gyre", 17, .08f, 1, .5f, .5f, .25f, .1f, 10, 0),
        ["pendulum"] = new("pendulum", 10, .016f, MathF.PI, MathF.PI, 1.75f, .5f, 1, 0, 2),
        ["flip"] = new("pendulum", 28, .016f, MathF.PI, 0, 1.77f, .5f, 1, 0, 1),
        ["binary"] = new("binary", 10, .012f, 0, 0, 1.2f, .5f, 0, 0, .05f),
        ["exits"] = new("exits", 65, .04f, 0, 0, .72f, .21f),
        ["section"] = new("section", 1, .06f, .09f, 0, .53f, .125f),
        ["duffing"] = new("duffing", 1, .05f, 0, 0, 1, .3f, 1.2f, .2f, 0),
        ["fork"] = new("fork", 1, .05f, .35f, 0, 1.65f, .25f, 1.2f, .2f, 0),
        ["rotation"] = new("rotation", 32, .09f, 1.05f, 1.5f, 1.45f, .2f, 0, .45f, 0),
        ["exchange"] = new("exchange", 22, .025f, 0, 0, 2.4f, 1, 0, 1, 0),
        ["scattering"] = new("scattering", 26, .024f, 0, 0, 1.77f, .35f, .85f, .05f, 0),
        ["abc"] = new("abc",1,.055f,0,0,MathF.PI,1,1,1,0),
        ["rossler"] = new("rossler",1,.024f,11.5f,11.5f,12,.2f,.2f,5.7f,0),
    };

    public void Validate(float[] p, float dt)
    {
        string? problem = Kernel switch
        {
            "binary" when p[0] is <= 0 or >= 1 || p[3] is < .04f or >= .5f || dt > .02f =>
                "Use 0 < mass fraction < 1, .04 <= radius < .5 and dt <= .02 for the close-approach step budget.",
            "pendulum" when p[0] is <= 0 or >= 1 || p[1] <= 0 || p[3] is not (0 or 1 or 2) =>
                "Use 0 < mass fraction < 1, positive length and display 0, 1 or 2.",
            "gyre" when p[2] <= 0 => "Drive period must be positive.",
            "abc" when 4*dt*(Math.Abs(p[0])+Math.Abs(p[1])+Math.Abs(p[2]))>=Math.PI =>
                "Reduce dt so an ABC segment cannot wrap more than half a period.",
            "rossler" when p[3]<0 => "Use nonnegative c half-width.",
            "rotation" when p[0] < 0 || p[2] is < 0 or >= 1 => "Check damping and discard fraction.",
            "exchange" when p[0] < 0 || p[1] < 0 || p[2] <= 0 => "Use nonnegative coupling and quartic terms and positive frequency.",
            "scattering" when p[0] is <= 0 or >= 1 || p[2] < .02 || dt > .04 =>
                "Check binary mass fraction, softening >= .02 and dt <= .04.",
            "magnets" when p[0] <= 0 || p[1] <= 0 || p[2] < 0 =>
                "Use positive damping and height, and a nonnegative spring.",
            "stability" when p[0] <= 0 || p[3] is < 0 or >= 1 =>
                "Use positive damping and a warmup fraction in [0,1).",
            "section" when p[0] <= 0 || p[0] >= 1.0/6 || dt > .15 =>
                "Use 0 < E < 1/6 and dt <= .15 for the bounded section.",
            _ => null
        };
        if (problem != null) throw new CliException(problem);
    }
}

interface IPlot : IDisposable
{
    void Render(float[] view, float[] p, float time, float dt, byte[] result);
}

sealed class Fields : IPlot
{
    private readonly int w, h, ss;
    private readonly string kernel;
    private readonly ComputeProgram program;
    private readonly ShaderStorageBuffer pixels = new();

    public Fields(string kernel, int w, int h, int ss, float[]? plane, int variant, float xScale)
    {
        this.kernel = kernel;
        this.w = w;
        this.h = h;
        this.ss = ss;
        string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name+".glsl"));
        program = new ComputeProgram(Read("field")
            .Replace("// PALETTES", EmbeddedShaderSource.Load("palette.glsl"))
            .Replace("// SYSTEM", Read(kernel)), kernel);
        pixels.Upload(new uint[w*h]);
        program.Use();
        program.SetInt("variant",variant);
        program.SetFloat("xScale",xScale);
        if (plane != null)
        {
            program.Use();
            program.SetInt("usePlane", 1);
            for (int i=0; i<3; i++)
                GL.Uniform4(program.GetUniformLocation($"plane[{i}]"),
                    plane[4*i], plane[4*i+1], plane[4*i+2], plane[4*i+3]);
        }
    }

    public void Render(float[] view, float[] p, float time, float dt, byte[] result)
    {
        program.Use();
        program.SetIVec2("res", w, h);
        program.SetInt("ss", ss);
        GL.Uniform3(program.GetUniformLocation("view"), view[0], view[1], view[2]);
        GL.Uniform4(program.GetUniformLocation("P"), p[0], p[1], p[2], p[3]);
        program.SetFloat("duration", time);
        program.SetFloat("stepSize", dt);
        int n = (int)Math.Ceiling(time/(double)dt);
        program.SetInt("steps", n);
        pixels.Bind(0);

        // Tiled like PlaneRenderer. A single RK4 update is much heavier than one polynomial step.
        if (kernel=="rotation") n = (int)Math.Ceiling(time * Math.Tau / dt);
        int budget = kernel switch { "exchange" => 500_000_000, "rotation" => 240_000_000, _ => 80_000_000 };
        int tile = Math.Max(8, (int)Math.Sqrt((double)budget / (n*ss*ss)) / 8 * 8);
        for (int y = 0; y < h; y += tile)
        for (int x = 0; x < w; x += tile)
        {
            program.SetIVec2("offsetPx", x, y);
            program.Dispatch((Math.Min(tile,w-x)+7)/8, (Math.Min(tile,h-y)+7)/8);
            GL.Flush();
        }
        GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit);
        GL.GetNamedBufferSubData(pixels.Handle, IntPtr.Zero, result.Length, result);
        GlDebug.Check("field");
    }

    public void Dispose()
    {
        pixels.Dispose();
        program.Dispose();
    }
}
