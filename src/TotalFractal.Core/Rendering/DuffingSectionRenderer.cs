using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TotalFractal.Infrastructure;

namespace TotalFractal.Rendering;

/// <summary>In a bifurcation diagram, Amplitude is the half-range of amplitudes around View.X.</summary>
public sealed record DuffingSectionFrame(Vector3 View, float Amplitude, float Omega, float Damping,
                                         float Phase, bool Bifurcation) : FlowFrame(View)
{
    public double StepsPerPeriod(float dt) => Math.Ceiling(Math.Tau / Omega / dt);
}

public sealed record SectionSampling(int Orbits, int Hits, int Warmup, float Dt, int Palette,
                                     float Exposure, float Gamma, float Knee);

/// <summary>Reuse phase-zero samples across a phase sweep, then splat and resolve like an orbit view.</summary>
public sealed class DuffingSectionRenderer : IFlowRenderer
{
    private readonly SectionSampling _sampling;
    private readonly OrbitDensityRenderer _density;
    private readonly ShaderStorageBuffer _points = new();
    private readonly uint[] _failures = new uint[1];
    private readonly ComputeProgram _integrate = new(EmbeddedShaderSource.Load("flow_strobe.comp"), "flow_strobe");
    private readonly ComputeProgram _scatter = new(EmbeddedShaderSource.Load("flow_scatter.comp"), "flow_scatter");
    private readonly record struct CacheKey(float Amplitude, float Omega, float Damping, float? BifurcationCentre);
    private CacheKey? _cached;

    public DuffingSectionRenderer(int width, int height, SectionSampling sampling)
    {
        _sampling = sampling;
        _density = new OrbitDensityRenderer(width, height);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _points.Handle);
        // The failure counter and its alignment padding occupy the first eight bytes.
        GL.BufferData(BufferTarget.ShaderStorageBuffer, checked(8 + sampling.Orbits * sampling.Hits * 8),
                      IntPtr.Zero, BufferUsageHint.DynamicCopy);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
        GlDebug.Check("Duffing sample allocation");
    }

    public void Render(FlowFrame frame, byte[] bgra)
    {
        if (frame is not DuffingSectionFrame f || bgra.Length != _density.FrameBytes)
            throw new ArgumentException("Incompatible section frame or buffer.");

        var s = _sampling;
        int n = s.Orbits * s.Hits, steps = (int)f.StepsPerPeriod(s.Dt);
        var key = new CacheKey(f.Amplitude, f.Omega, f.Damping, f.Bifurcation ? f.View.X : null);
        _points.Bind(0);
        _failures[0] = 0;
        GL.NamedBufferSubData(_points.Handle, IntPtr.Zero, sizeof(uint), _failures);
        if (key != _cached)
        {
            _cached = null;
            Dispatch(_integrate, f, steps, s.Orbits, steps * (s.Warmup + s.Hits));
            CheckIntegration();
            _cached = key;
        }

        _density.BeginDensity(n);
        float phase = f.Phase % 1;
        Dispatch(_scatter, f, steps, n, Math.Max(1, (int)Math.Ceiling(steps * phase)));
        if (phase != 0) CheckIntegration();
        _density.Resolve(s.Exposure, s.Palette, s.Gamma, s.Knee, bgra);
        GlDebug.Check("Duffing section");
    }

    private void CheckIntegration()
    {
        GL.GetNamedBufferSubData(_points.Handle, IntPtr.Zero, sizeof(uint), _failures);
        if (_failures[0] > 0)
            throw new InvalidOperationException($"{_failures[0]} Duffing samples failed to integrate. Reduce dt or check the drive parameters.");
    }

    private void Dispatch(ComputeProgram program, DuffingSectionFrame f, int steps, int count, int work)
    {
        program.Use();
        program.SetIVec2("res", _density.Width, _density.Height);
        GL.Uniform3(program.GetUniformLocation("view"), f.View);
        program.SetFloat("driveRange", f.Amplitude);
        program.SetFloat("omega", f.Omega);
        program.SetFloat("damping", f.Damping);
        program.SetFloat("samplePhase", f.Phase % 1);
        program.SetInt("bifurcation", f.Bifurcation ? 1 : 0);
        program.SetInt("steps", steps);
        program.SetInt("hits", _sampling.Hits);
        program.SetInt("orbits", _sampling.Orbits);
        program.SetInt("warmup", _sampling.Warmup);
        const int group = 128;
        int batch = group * Math.Clamp(120_000_000 / work / group, 1, 32768);
        for (int start = 0; start < count; start += batch)
        {
            program.SetInt("offset", start);
            program.Dispatch((Math.Min(batch, count - start) + group - 1) / group, 1);
            GL.MemoryBarrier(MemoryBarrierFlags.ShaderStorageBarrierBit | MemoryBarrierFlags.BufferUpdateBarrierBit);
            GL.Flush();
        }
    }

    public void Dispose()
    {
        _integrate.Dispose();
        _scatter.Dispose();
        _points.Dispose();
        _density.Dispose();
    }
}
