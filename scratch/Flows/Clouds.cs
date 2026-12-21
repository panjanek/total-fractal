using System.Numerics;
using OpenTK.Graphics.OpenGL4;
using TotalFractal.Cli;
using TotalFractal.Infrastructure;
using TotalFractal.Rendering;

// For Rössler, cache pairs of peaks. For ABC, cache the actual 3D streamlines
// so a moving section always visits the same material trajectories.
sealed class Clouds : IPlot
{
    readonly ComputeProgram integrate, scatter, resolve;
    readonly ShaderStorageBuffer samples = new(), bins = new(), image = new();
    readonly int w, h, variant, lag;
    readonly float thickness;
    readonly Sampling sampling;
    readonly bool abc;
    float[]? last;

    public Clouds(string kind, int w, int h, Sampling s, int variant, int lag, float thickness)
    {
        this.w=w; this.h=h; this.variant=variant; this.lag=lag;
        sampling=s;
        abc=kind=="abc";
        this.thickness=thickness;
        if (!(thickness>=0 && thickness<=.1f))
            throw new CliException("ABC section thickness must be 0..0.1 turns.");
        if(s.Orbits<1 || s.Hits<2 || s.Warmup<0 || (long)s.Orbits*s.Hits>8_000_000 ||
           lag is <1 or >4 || !(s.Exposure>0 && float.IsFinite(s.Exposure)) || variant is <0 or >5 ||
           (abc ? s.Hits>16384 : (long)s.Hits+s.Warmup>160))
            throw new CliException("Check orbit length, exposure, lag (1..4), variant and count (<= 8M samples).");
        string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory,name+".glsl"));
        string source = Read("clouds").Replace("// DYNAMICS",Read(kind));
        ComputeProgram Pass(string pass) => new("#version 450 core\n#define "+pass+"\n"+source,kind+" "+pass);
        integrate=Pass("INTEGRATE"); scatter=Pass("SCATTER"); resolve=Pass("RESOLVE");
        samples.Upload(new Vector4[s.Orbits*s.Hits]);
        bins.Upload(new uint[4*w*h]);
        image.Upload(new uint[w*h]);
    }

    public void Render(float[] view, float[] p, float time, float dt, byte[] result)
    {
        int n=sampling.Hits*sampling.Orbits;
        if(!abc && (sampling.Warmup+sampling.Hits+lag+2)*8/dt>95000)
            throw new CliException("Too many steps per launch, reduce hits or warmup.");
        // Approximate a moving plane's exposure by five uniformly spaced samples.
        // Use the ordinary mathematical section at zero thickness.
        int taps=thickness>0 ? 5 : 1;
        void Dispatch(ComputeProgram program,int count,int size,float shift=0)
        {
            program.Use();
            program.SetInt("orbits",sampling.Orbits);
            program.SetInt("hits",sampling.Hits);
            program.SetInt("warmup",sampling.Warmup);
            program.SetInt("variant",variant);
            program.SetInt("lag",lag);
            program.SetFloat("dt",dt);
            program.SetFloat("spin",time);
            program.SetFloat("exposure",sampling.Exposure/taps);
            program.SetIVec2("res",w,h);
            GL.Uniform3(program.GetUniformLocation("view"),view[0],view[1],view[2]);
            GL.Uniform4(program.GetUniformLocation("P"),p[0],p[1],p[2],p[3]+shift);
            for(int i=0;i<count;i+=size)
            {
                program.SetInt("offset",i);
                program.Dispatch((Math.Min(size,count-i)+63)/64,1);
                GL.MemoryBarrier(MemoryBarrierFlags.ShaderStorageBarrierBit|MemoryBarrierFlags.BufferUpdateBarrierBit);
                GL.Flush();
            }
        }

        samples.Bind(0); bins.Bind(1); image.Bind(2);
        float[] key=[p[0],p[1],p[2],abc ? 0 : p[3],dt];
        if(last==null || !last.SequenceEqual(key))
        {
            Dispatch(integrate,sampling.Orbits,abc ? 512 : 4096);
            last=key;
        }
        GL.ClearNamedBufferData(bins.Handle,PixelInternalFormat.R32ui,PixelFormat.RedInteger,PixelType.UnsignedInt,IntPtr.Zero);
        for(int i=0;i<taps;i++)
            Dispatch(scatter,n,1<<21,thickness*((i+.5f)/taps-.5f));
        Dispatch(resolve,w*h,1<<21);
        GL.GetNamedBufferSubData(image.Handle,IntPtr.Zero,result.Length,result);
        GlDebug.Check("cloud");
    }

    public void Dispose()
    {
        samples.Dispose(); bins.Dispose(); image.Dispose();
        integrate.Dispose(); scatter.Dispose(); resolve.Dispose();
    }
}
