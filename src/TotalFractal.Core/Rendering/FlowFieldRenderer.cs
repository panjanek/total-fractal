using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TotalFractal.Infrastructure;

namespace TotalFractal.Rendering;

/// <summary>A frame of a continuous flow. View is (centre x, centre y, half-height).</summary>
public abstract record FlowFrame(Vector3 View);

public abstract record FieldFrame(Vector3 View, float Time) : FlowFrame(View)
{
    internal abstract string Shader { get; }
    /// <summary>Compile-time constants, fixed for a take.</summary>
    internal virtual string Defines => "";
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

public enum HoleLayout { Ring, Line, Tetrahedron, Octahedron, Cube }

/// <summary>Light rays traced back from a camera past static, extremal charged black holes of equal mass.
/// View is in tangents of the angle from the optical axis. Time limits the length of a ray, and the
/// step is a fraction of the distance to the nearest hole. Angles are in degrees.</summary>
public sealed record BlackHoleFrame(Vector3 View, float Time, HoleLayout Layout, int Holes, float Mass, float Radius,
                                   float Spin, float Distance, float Yaw, float Pitch, float Roll, float ExitRadius,
                                   bool WorldSky, bool ShowCapture) : FieldFrame(View, Time)
{
    public const int MaxHoles = 8;
    internal override string Shader => "flow_black_holes.comp";

    /// <summary>Number of holes in a solid, or null if the layout takes any number.</summary>
    public static int? FixedCount(HoleLayout layout) => layout switch
    {
        HoleLayout.Tetrahedron => 4, HoleLayout.Octahedron => 6, HoleLayout.Cube => 8, _ => null
    };

    // Unit circumradius. Spin turns the group about z, the axis of a ring.
    private Vector3 Site(int i)
    {
        if (Holes == 1) return Vector3.Zero;
        static float Sign(int i, int bit) => (i & bit) == 0 ? 1 : -1;
        Vector3 p = Layout switch
        {
            HoleLayout.Line => new(2f * i / (Holes - 1) - 1, 0, 0),
            HoleLayout.Tetrahedron => new Vector3(Sign(i, 2), Sign(i, 1), Sign(i, 2) * Sign(i, 1)) / MathF.Sqrt(3),
            HoleLayout.Octahedron => Sign(i, 1) * (i / 2 == 0 ? Vector3.UnitX : i / 2 == 1 ? Vector3.UnitY : Vector3.UnitZ),
            HoleLayout.Cube => new Vector3(Sign(i, 1), Sign(i, 2), Sign(i, 4)) / MathF.Sqrt(3),
            _ => new(MathF.Cos(MathF.Tau * i / Holes + MathF.PI / 2), MathF.Sin(MathF.Tau * i / Holes + MathF.PI / 2), 0)
        };
        var (s, c) = MathF.SinCos(MathHelper.DegreesToRadians(Spin % 360));
        return new(c * p.X - s * p.Y, s * p.X + c * p.Y, p.Z);
    }

    internal override void Bind(ComputeProgram program)
    {
        for (int i = 0; i < Holes; i++)
            GL.Uniform4(program.GetUniformLocation($"bodies[{i}]"), new Vector4(Radius * Site(i), Mass));
        program.SetInt("holes", Holes);

        var (sy, cy) = MathF.SinCos(MathHelper.DegreesToRadians(Yaw % 360));
        var (sp, cp) = MathF.SinCos(MathHelper.DegreesToRadians(Pitch % 360));
        var (sr, cr) = MathF.SinCos(MathHelper.DegreesToRadians(Roll % 360));
        var forward = new Vector3(sy * cp, -sp, cy * cp);
        Vector3 x = new(cy, 0, -sy), y = new(sy * sp, cp, cy * sp);
        GL.Uniform3(program.GetUniformLocation("eye"), -Distance * forward);
        GL.Uniform3(program.GetUniformLocation("right"), cr * x + sr * y);
        GL.Uniform3(program.GetUniformLocation("up"), cr * y - sr * x);
        GL.Uniform3(program.GetUniformLocation("forward"), forward);
        program.SetFloat("exitRadius", ExitRadius);
        program.SetInt("worldSky", WorldSky ? 1 : 0);
        program.SetInt("showCapture", ShowCapture ? 1 : 0);
    }
}

/// <summary>A line of atoms with Lennard-Jones bonds, pulled apart from one end. The horizontal axis is the
/// base-2 logarithm of the pulling speed, the vertical axis the strength of an initial standing wave.
/// Mode is its number of half waves and Mixing the share of the next one.</summary>
public sealed record ChainFrame(Vector3 View, float Time, int Atoms, float Mode, float Mixing, float Damping,
                               float BreakLength, float Gain, bool ShowStretch) : FieldFrame(View, Time)
{
    public const int MaxAtoms = 24;
    internal override string Shader => "flow_chain.comp";
    internal override string Defines => $"#define ATOMS {Atoms}\n";

    internal override void Bind(ComputeProgram program)
    {
        program.SetFloat("mode", Mode);
        program.SetFloat("mixing", Mixing);
        program.SetFloat("damping", Damping);
        program.SetFloat("breakLength", BreakLength);
        program.SetFloat("gain", Gain);
        program.SetInt("showStretch", ShowStretch ? 1 : 0);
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
    private readonly string _shader, _defines;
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
        _defines = first.Defines;
        string source = EmbeddedShaderSource.Load(_shader);
        _program = new ComputeProgram(source.Insert(source.IndexOf('\n') + 1, _defines), _shader);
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
        if (frame is not FieldFrame f || f.Shader != _shader || f.Defines != _defines || bgra.Length != _width * _height * 4)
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
        // three-body solver can take many substeps per nominal step near the two primaries, and light
        // circles a black hole in steps much shorter than its distance from the camera.
        // Most chains break long before the last step, and their cost grows with the number of bonds.
        double budget = f switch
        {
            ThreeBodyFrame or ScatteringFrame or BlackHoleFrame => 80_000_000,
            ChainFrame c => 4_000_000_000.0 / (c.Atoms - 1),
            _ => 320_000_000
        };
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
