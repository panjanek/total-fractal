using System.Numerics;
using OpenTK.Graphics.OpenGL4;
using TotalFractal.Cli;
using TotalFractal.Infrastructure;
using TotalFractal.Rendering;

sealed class Sampling(CliArgs cli, string kind)
{
    public readonly int Orbits = cli.Int("orbits", kind switch { "abc"=>256,"rossler"=>16384,"section"=>128,_=>65536 });
    public readonly int Hits = cli.Int("hits", kind switch { "abc"=>12288,"rossler"=>32,"section"=>5000,_=>64 });
    public readonly int Warmup = kind is "section" or "abc" ? 0 : cli.Int("warmup", kind=="rossler" ? 36 : 60);
    public readonly float Exposure = cli.Float("exposure", kind switch { "abc"=>2.5f, "rossler"=>.4f, "section"=>15, _=>90 });
    public readonly int Palette = kind is "abc" or "rossler" ? 0 : cli.ColorMap("palette", kind == "section" ? 6 : 3);
}

sealed class Sections : IPlot
{
    private readonly int w, h;
    private readonly Sampling sampling;
    private readonly ShaderStorageBuffer points = new(), density = new(), pixels = new();
    private readonly ComputeProgram? integrate;
    private readonly ComputeProgram scatter, resolve;
    private float[]? cached;

    public Sections(string kind, int w, int h, Sampling s)
    {
        this.w = w;
        this.h = h;
        sampling = s;
        if (s.Orbits < 1 || s.Hits < 1 || s.Warmup is < 0 or > 1000 || s.Exposure <= 0 || !float.IsFinite(s.Exposure) ||
            (long)s.Orbits*s.Hits > 16_000_000)
            throw new CliException("Use positive section budgets up to 16M total points, warmup 0..1000.");
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "duffing.glsl"));
        string header = "#version 450 core\n" + (kind == "fork" ? "#define BIFURCATION\n" : "");
        if (kind != "section")
            integrate = new ComputeProgram(header+"#define INTEGRATE\n"+source, "strobe");
        scatter = new ComputeProgram(header+source, "scatter");
        resolve = new ComputeProgram(EmbeddedShaderSource.Load("orbits_resolve.comp"), "resolve");
        pixels.Upload(new uint[w*h]);
        if (integrate != null) points.Upload(new Vector2[s.Orbits*s.Hits]);
    }

    public void Render(float[] view, float[] p, float time, float dt, byte[] result)
    {
        int n = sampling.Hits*sampling.Orbits;
        if (integrate != null && (!(p[1] > 0) || p[3] < 0 || p[3] > 1 || (Math.Tau/p[1]/dt) > 1024))
            throw new CliException("Use positive frequency, phase 0..1 and up to 1024 steps per period.");
        int steps = integrate == null ? 0 : (int)Math.Ceiling(Math.Tau/p[1]/dt);
        void Set(ComputeProgram program)
        {
            program.Use();
            program.SetInt("steps", steps);
            program.SetInt("hits", sampling.Hits);
            program.SetInt("orbits", sampling.Orbits);
            program.SetInt("warmup", sampling.Warmup);
            program.SetIVec2("res", w, h);
            GL.Uniform3(program.GetUniformLocation("view"), view[0], view[1], view[2]);
            GL.Uniform4(program.GetUniformLocation("P"), p[0], p[1], p[2], p[3]);
        }

        // All phases of one drive period can share a cache of states at phase zero.
        float[] key = [p[0],p[1],p[2],dt,view[0]];
        if (cached == null || !cached.SequenceEqual(key))
        {
            if (integrate == null)
                points.Upload(HenonHeiles.Crossings(p[0], dt, sampling.Orbits, sampling.Hits));
            else
            {
                Set(integrate);
                points.Bind(0);
                if ((long)(sampling.Hits+sampling.Warmup)*steps > 100_000)
                    throw new CliException("Use fewer periods per orbit or increase dt.");
                int budget = steps*(sampling.Hits+sampling.Warmup);
                int batch = 128*Math.Max(1, 120_000_000/budget/128);
                for (int i=0; i<sampling.Orbits; i+=batch)
                {
                    integrate.SetInt("offset", i);
                    integrate.Dispatch((Math.Min(batch,sampling.Orbits-i)+127)/128, 1);
                    GL.Flush();
                }
                GL.MemoryBarrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
            }
            cached = key;
        }

        density.Upload(new uint[w*h]);
        density.Bind(5);
        points.Bind(0);
        Set(scatter);
        int chunk = 128*Math.Max(1, Math.Min(32768,120_000_000/Math.Max(1,steps)/128));
        for (int i=0; i<n; i+=chunk)
        {
            scatter.SetInt("offset", i);
            scatter.Dispatch((Math.Min(chunk,n-i)+127)/128, 1);
            GL.MemoryBarrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
            GL.Flush();
        }
        pixels.Bind(6);
        resolve.Use();
        resolve.SetIVec2("res", w, h);
        resolve.SetFloat("invMean", (float)(w*h)/(256f*n));
        resolve.SetFloat("knee", .22f);
        resolve.SetFloat("gamma", .86f);
        resolve.SetFloat("exposure", sampling.Exposure);
        resolve.SetInt("colorMode", sampling.Palette);
        resolve.SetInt("colorBy", 0);
        resolve.Dispatch((w+15)/16, (h+15)/16);
        GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit);
        GL.GetNamedBufferSubData(pixels.Handle, IntPtr.Zero, result.Length, result);
        GlDebug.Check("section");
    }

    public void Dispose()
    {
        integrate?.Dispose();
        scatter.Dispose();
        resolve.Dispose();
        points.Dispose();
        density.Dispose();
        pixels.Dispose();
    }
}
