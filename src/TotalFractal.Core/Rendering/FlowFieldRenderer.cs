using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TotalFractal.Infrastructure;

namespace TotalFractal.Rendering;

/// <summary>A frame of a continuous flow. View is (centre x, centre y, half-height).</summary>
public abstract record FlowFrame(Vector3 View);

public abstract record FieldFrame(Vector3 View, float Time) : FlowFrame(View)
{
    internal abstract string Shader { get; }
    internal abstract void Bind(ComputeProgram program);
}

/// <summary>Forward (+1), backward (-1) or both (0) finite-time Lyapunov fields. Phase in turns.</summary>
public sealed record GyreFrame(Vector3 View, float Time, float Excursion, float Amplitude,
                               float Period, float Phase, int Direction) : FieldFrame(View, Time)
{
    internal override string Shader => "flow_gyre.comp";

    internal override void Bind(ComputeProgram program)
    {
        program.SetFloat("excursion", Excursion);
        program.SetFloat("amplitude", Amplitude);
        program.SetFloat("period", Period);
        program.SetFloat("phase", Phase % 1);
        program.SetInt("direction", Direction);
    }
}

/// <summary>First contact in the rotating frame. Pixel (u,v) starts at Origin + u U + v V in (x,y,vx,vy).</summary>
public sealed record ThreeBodyFrame(Vector3 View, float Time, float Mu, float Radius, float ExitRadius,
                                   Vector4 Origin, Vector4 U, Vector4 V, int ExitMap) : FieldFrame(View, Time)
{
    internal override string Shader => "flow_three_body.comp";

    internal override void Bind(ComputeProgram program)
    {
        program.SetFloat("mu", Mu);
        program.SetFloat("radius", Radius);
        program.SetFloat("exitRadius", ExitRadius);
        GL.Uniform4(program.GetUniformLocation("origin"), Origin);
        GL.Uniform4(program.GetUniformLocation("axisU"), U);
        GL.Uniform4(program.GetUniformLocation("axisV"), V);
        program.SetInt("exitMap", ExitMap);
    }
}

public enum ScatteringPlot { Combined, Deflection, Delay }

/// <summary>Finite-radius scattering by a rotating binary. The horizontal axis is the entry heading
/// in radians. ScanSpeed varies speed at fixed impact, otherwise impact varies at fixed speed.</summary>
public sealed record ScatteringFrame(Vector3 View, float Time, float Mu, float Softening, float ExitRadius,
                                     bool ScanSpeed, float FixedLaunch, ScatteringPlot Plot) : FieldFrame(View, Time)
{
    public const int CyclicPalette = -1;
    internal override string Shader => "flow_scattering.comp";

    internal override void Bind(ComputeProgram program)
    {
        program.SetFloat("mu", Mu);
        program.SetFloat("softening", Softening);
        program.SetFloat("exitRadius", ExitRadius);
        program.SetInt("scanSpeed", ScanSpeed ? 1 : 0);
        program.SetFloat("fixedLaunch", FixedLaunch);
        program.SetInt("plot", (int)Plot);
    }
}

/// <summary>Growth of a tangent in the (drive angular frequency, drive amplitude) plane.</summary>
public sealed record DuffingStabilityFrame(Vector3 View, float Time, float Damping, float X, float Velocity,
                                           float Discard) : FieldFrame(View, Time)
{
    internal override string Shader => "flow_stability.comp";

    internal override void Bind(ComputeProgram program)
    {
        program.SetFloat("damping", Damping);
        program.SetFloat("x0", X);
        program.SetFloat("v0", Velocity);
        program.SetFloat("discardFraction", Discard);
    }
}

public interface IFlowRenderer : IDisposable
{
    void Render(FlowFrame frame, byte[] bgra);
}

/// <summary>One independent numerical integration per subpixel. One shader per take, bottom-up BGRA.</summary>
public sealed class FlowFieldRenderer : IFlowRenderer
{
    private readonly int _width, _height, _ss;
    private readonly float _dt;
    private readonly string _shader;
    private readonly ComputeProgram _program;
    private readonly ShaderStorageBuffer _pixels = new();
    private readonly uint[] _failures = new uint[1];

    public FlowFieldRenderer(int width, int height, FieldFrame first, float dt, int ss, int primary, int secondary)
    {
        _width = width;
        _height = height;
        _ss = ss;
        _dt = dt;
        _shader = first.Shader;
        _program = new ComputeProgram(EmbeddedShaderSource.Load(_shader), _shader);
        _program.Use();
        _program.SetIVec2("res", width, height);
        _program.SetInt("ss", ss);
        _program.SetFloat("stepSize", dt);
        _program.SetInt("primaryMap", primary);
        _program.SetInt("secondaryMap", secondary);

        // A failure counter precedes the pixels so an integration error cannot pass as a valid colour.
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _pixels.Handle);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, checked(width * height * 4 + 4), IntPtr.Zero, BufferUsageHint.DynamicRead);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
        GlDebug.Check("flow field allocation");
    }

    public void Render(FlowFrame frame, byte[] bgra)
    {
        if (frame is not FieldFrame f || f.Shader != _shader || bgra.Length != _width * _height * 4)
            throw new ArgumentException("Incompatible field frame or buffer.");

        _program.Use();
        f.Bind(_program);
        GL.Uniform3(_program.GetUniformLocation("view"), f.View);
        _program.SetFloat("duration", f.Time);
        // Match float arithmetic in the shader. An extra step of length zero changes the
        // transient cut in a stability plot, even if it leaves the final position unchanged.
        int steps = Math.Max(1, (int)MathF.Ceiling(f.Time / _dt));
        if ((steps - 1) * _dt >= f.Time) steps--;
        _program.SetInt("steps", steps);
        _pixels.Bind(0);
        _failures[0] = 0;
        GL.NamedBufferSubData(_pixels.Handle, IntPtr.Zero, sizeof(uint), _failures);

        // Tile long runs to keep individual dispatches below the GPU watchdog. The restricted
        // three-body solver can take many substeps per nominal step near the two primaries.
        double budget = f is ThreeBodyFrame or ScatteringFrame ? 80_000_000 : 320_000_000;
        int tile = Math.Max(8, (int)Math.Sqrt(budget / (steps * _ss * _ss)) / 8 * 8);
        for (int y = 0; y < _height; y += tile)
            for (int x = 0; x < _width; x += tile)
            {
                _program.SetIVec2("offsetPx", x, y);
                _program.Dispatch((Math.Min(tile, _width - x) + 7) / 8, (Math.Min(tile, _height - y) + 7) / 8);
                GL.Flush();
            }
        GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit);
        GL.GetNamedBufferSubData(_pixels.Handle, IntPtr.Zero, sizeof(uint), _failures);
        GL.GetNamedBufferSubData(_pixels.Handle, (IntPtr)sizeof(uint), bgra.Length, bgra);
        GlDebug.Check("flow field");
        if (_failures[0] > 0)
            throw new InvalidOperationException($"{_failures[0]} samples failed to integrate. Reduce dt or check the initial conditions.");
    }

    public void Dispose()
    {
        _program.Dispose();
        _pixels.Dispose();
    }
}
