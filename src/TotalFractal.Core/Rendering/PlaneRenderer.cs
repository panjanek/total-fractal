using OpenTK.Graphics.OpenGL4;
using TotalFractal.Infrastructure;
using TotalFractal.Model;

namespace TotalFractal.Rendering;

/// <summary>What a parameter-plane view shows per pixel. Values match kind in plane.comp.</summary>
public enum PlaneKind
{
    /// <summary>Escape time of the pixel's map outside, stability of its bounded orbit inside.</summary>
    Slice = 0,

    /// <summary>The largest Lyapunov exponent of the pixel's map: chaotic, stable or escaping.</summary>
    Lyapunov = 1,
}

/// <summary>
/// How a Lyapunov map colours the edge of chaos, where many maps have an exponent of about 0 (orbits on
/// invariant circles, long mode-locked cycles) whose measured sign is noise. Values match edge in plane.comp.
/// </summary>
public enum LyapunovEdge
{
    /// <summary>The chaotic side starts from the stable side's edge colour: the edge glows, the sign noise does not show.</summary>
    Glow = 0,

    /// <summary>The palettes meet with a jump at exponent 0: the sign of near-zero exponents shows as speckle or stripes.</summary>
    Split = 1,

    /// <summary>Both sides fade to black at exponent 0 (the classic Lyapunov-fractal look; superstable lines brightest).</summary>
    Dark = 2,
}

/// <summary>
/// GPU renderer of parameter-plane views (plane.comp): every pixel is a map, base + u e1 + v e2, iterated
/// from its critical point or a fixed start. Gather style: one value per sample, with supersampling.
/// Rendered in tiles so a long Lyapunov average stays below the Windows GPU watchdog. Output rows are
/// bottom-up BGRA, like <see cref="Renderer.ReadPixels(byte[])"/>. Needs a current GL 4.3+ context.
/// </summary>
public sealed class PlaneRenderer : IDisposable
{
    /// <summary>
    /// Map steps per dispatch (samples x iterations), counting every sample as running to maxIter. About
    /// 80 ms of a fully chaotic tile on an Arc 140T (~1.3e10 Lyapunov steps/s), far below the 2 s watchdog.
    /// With 128M, a 1080p ss 3 frame at maxIter 4000 went out as ~700 tiles of 56 px that kept the GPU
    /// half idle (6.6 s a frame; 2.9 s now).
    /// </summary>
    private const long StepsPerDispatch = 1_000_000_000;

    public int Width { get; }
    public int Height { get; }
    public int FrameBytes => Width * Height * 4;

    public PlaneKind Kind { get; set; }
    public int MaxIterations { get; set; } = 500;

    /// <summary>Palette of escaping maps (slice) or chaotic ones (lyapunov).</summary>
    public int ColorMap { get; set; } = 3;

    /// <summary>Palette of bounded orbits: the slice's interior, the stable side of a Lyapunov map. -1 = black.</summary>
    public int InsideMap { get; set; } = 6;

    /// <summary>Slice: escape ramp steepness (as the escape view). Lyapunov: the exponent at which colours saturate.</summary>
    public float ColorScale { get; set; } = Renderer.DefaultColorScale;

    /// <summary>Samples per axis per pixel.</summary>
    public int Supersample { get; set; } = 1;

    /// <summary>Start point of every orbit; null = each map's own critical point.</summary>
    public (double X, double Y)? Start { get; set; }

    /// <summary>
    /// Slices of cubic maps: follow both critical points. Where only one critical orbit stays bounded, that
    /// point's copy of the set is drawn in its palette (<see cref="CopyMaps"/>), coloured by the other's escape.
    /// </summary>
    public bool BothCritical { get; set; }

    /// <summary>Palettes of the copies of the first and the second critical point (<see cref="BothCritical"/>).</summary>
    public (int First, int Second) CopyMaps { get; set; } = (7, 2); // ember, viridis

    /// <summary>Arm length in pixels of the cross marking a plane point (0 = no marker).</summary>
    public float MarkerSize { get; set; }

    /// <summary>Lyapunov: how the stable and chaotic sides meet at exponent 0.</summary>
    public LyapunovEdge Edge { get; set; } = LyapunovEdge.Glow;

    private readonly FamilyPrograms _programs = new("plane.comp", "plane");
    private readonly int _pixels;

    public PlaneRenderer(int width, int height)
    {
        if (width < 8 || height < 8 || width > 16384 || height > 16384)
            throw new ArgumentOutOfRangeException(nameof(width), $"Unsupported size {width}x{height}.");
        Width = width;
        Height = height;
        _pixels = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _pixels);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, FrameBytes, IntPtr.Zero, BufferUsageHint.DynamicRead);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
    }

    /// <summary>
    /// Render the plane rectangle (u0, v0)-(u1, v1) of the maps <paramref name="baseCoeffs"/> + u e1 + v e2
    /// into <paramref name="bgra"/>, with a cross at <paramref name="marker"/> when <see cref="MarkerSize"/> &gt; 0.
    /// </summary>
    public void Render(double[] baseCoeffs, double[] e1, double[] e2, double u0, double v0, double u1, double v1,
                       (double u, double v)? marker, byte[] bgra)
    {
        int ss = Math.Clamp(Supersample, 1, 8), iters = Math.Max(1, MaxIterations);
        if (e1.Length != baseCoeffs.Length || e2.Length != baseCoeffs.Length)
            throw new ArgumentException("Plane directions need as many components as the map has coefficients.");
        ComputeProgram program = _programs.For(MapFamily.Of(baseCoeffs));
        program.Use();
        GL.Uniform2(program.GetUniformLocation("res"), Width, Height);
        GL.Uniform4(program.GetUniformLocation("view"), (float)u0, (float)v0, (float)u1, (float)v1);
        FamilyPrograms.SetArray(program, "base", baseCoeffs.Select(c => (float)c).ToArray());
        FamilyPrograms.SetArray(program, "e1", e1.Select(c => (float)c).ToArray());
        FamilyPrograms.SetArray(program, "e2", e2.Select(c => (float)c).ToArray());
        program.SetInt("kind", (int)Kind);
        program.SetInt("maxIter", iters);
        program.SetInt("ss", ss);
        program.SetInt("fixedStart", Start is null ? 0 : 1);
        GL.Uniform2(program.GetUniformLocation("z0"), (float)(Start?.X ?? 0), (float)(Start?.Y ?? 0));
        program.SetInt("colorMode", ColorMap);
        program.SetInt("insideMode", InsideMap);
        program.SetInt("critical", BothCritical ? 1 : 0); // not in quadratic programs (location -1: ignored)
        program.SetIVec2("copyModes", CopyMaps.First, CopyMaps.Second);
        program.SetFloat("colorScale", ColorScale);
        program.SetInt("edge", (int)Edge);
        GL.Uniform3(program.GetUniformLocation("marker"), (float)(marker?.u ?? 0), (float)(marker?.v ?? 0), marker is null ? 0f : MarkerSize);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 6, _pixels);

        int tile = (int)Math.Sqrt(StepsPerDispatch / ((double)ss * ss * iters));
        tile = Math.Max(8, tile / 8 * 8);
        for (int ty = 0; ty < Height; ty += tile)
            for (int tx = 0; tx < Width; tx += tile)
            {
                int tw = Math.Min(tile, Width - tx), th = Math.Min(tile, Height - ty);
                program.SetIVec2("tileOffset", tx, ty);
                program.Dispatch((tw + 7) / 8, (th + 7) / 8, 1);
                GL.Flush();
            }
        GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit);
        GL.GetNamedBufferSubData(_pixels, IntPtr.Zero, FrameBytes, bgra);
    }

    public void Dispose()
    {
        _programs.Dispose();
        GL.DeleteBuffer(_pixels);
    }
}
