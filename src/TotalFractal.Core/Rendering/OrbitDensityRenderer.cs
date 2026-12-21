using OpenTK.Graphics.OpenGL4;
using TotalFractal.Infrastructure;
using TotalFractal.Model;

namespace TotalFractal.Rendering;

/// <summary>Sampling settings of the orbit (point-cloud) view.</summary>
public sealed class OrbitSampling
{
    /// <summary>Random seeds per frame. Grain falls with points per pixel = Seeds * Plotted / pixels.</summary>
    public int Seeds { get; set; } = 600_000;

    /// <summary>Steps each seed is iterated before plotting starts (lets it settle onto the attractor).</summary>
    public int Transient { get; set; } = 60;

    /// <summary>Positions plotted per seed after the transient.</summary>
    public int Plotted { get; set; } = 100;

    /// <summary>Seed of the random seed positions; keep it fixed across a video's frames.</summary>
    public uint RngSeed { get; set; } = 12345;

    /// <summary>Seed box size relative to the view (1 = the visible area).</summary>
    public float Spread { get; set; } = 1f;

    /// <summary>
    /// Drop seeds that settled on an attracting cycle (period up to 16) instead of the strange attractor;
    /// they would otherwise show as isolated bright dots.
    /// </summary>
    public bool HideCycles { get; set; } = true;

    public long PlottedTotal => (long)Seeds * Plotted;
}

/// <summary>Colouring of the ghost view (ghost.comp's colorBy).</summary>
public enum GhostColorBy { Density = 0, Direction = 2 }

/// <summary>Sampling settings of the ghost view: the density of slowly escaping orbits.</summary>
public sealed class GhostSampling
{
    /// <summary>Nominal positions per seed, the unit of the seed count for a points-per-pixel budget.</summary>
    public const int NominalLife = 100;

    public int Seeds { get; set; } = 1_000_000;

    /// <summary>Longest orbit followed; seeds still bounded then are plotted to here (unless on a cycle).</summary>
    public int MaxIter { get; set; } = 3000;

    /// <summary>Seeds that escape in fewer steps are not plotted (they only add haze).</summary>
    public int MinEscape { get; set; } = 20;

    public uint RngSeed { get; set; } = 12345;

}

/// <summary>
/// GPU renderer of the orbit (point-cloud) view: many random seeds per frame, each iterated through the map
/// and its positions accumulated into a per-pixel density (orbits.comp), then log tone-mapped and coloured
/// with one of the shared palettes (orbits_resolve.comp). With a <see cref="Coloring"/> other than
/// density it also accumulates a per-point attribute (speed, direction, stretch) and colours each pixel by
/// its mean. Output rows are bottom-up, like <see cref="Renderer.ReadPixels(byte[])"/>. Needs a current
/// GL 4.3+ context.
/// </summary>
public sealed class OrbitDensityRenderer : IDisposable
{
    /// <summary>Fixed-point weight of one plotted point. MUST match SPLAT in orbits.comp.</summary>
    public const float SplatScale = 256f;

    /// <summary>Default knee of the log tone map: lower gives faint structure more weight.</summary>
    public const float DefaultKnee = 0.6f;

    /// <summary>Map steps per dispatch, so one dispatch stays far below the Windows GPU watchdog.</summary>
    private const long StepsPerDispatch = 64_000_000;

    public int Width { get; }
    public int Height { get; }
    public int FrameBytes => Width * Height * 4;
    public double Aspect => (double)Width / Height;

    /// <summary>Nominal number of points plotted by the last <see cref="Accumulate"/> (seeds x plotted).</summary>
    public long PlottedTotal { get; private set; }

    private readonly FamilyPrograms _accumulate = new("orbits.comp", "orbits");
    private readonly ComputeProgram _resolve;
    private readonly FamilyPrograms _ghost = new("ghost.comp", "ghost");
    private int _counters;
    private readonly int _density;
    private readonly int _pixels;
    private int _attr;            // attribute planes, created on first coloured accumulation
    private int _accumulatedBy;   // colorBy of the last accumulation (Resolve follows it)
    private uint[]? _countReadback;

    /// <summary>Colouring of the next accumulations (null or density = the plain orbit view).</summary>
    public OrbitColoring? Coloring { get; set; }

    public OrbitDensityRenderer(int width, int height)
    {
        if (width < 8 || height < 8 || width > 16384 || height > 16384)
            throw new ArgumentOutOfRangeException(nameof(width), $"Unsupported size {width}x{height}.");
        Width = width;
        Height = height;
        _resolve = new ComputeProgram(EmbeddedShaderSource.Load("orbits_resolve.comp"), "orbits_resolve");

        long bytes = (long)width * height * 4;
        _density = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _density);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, (int)bytes, IntPtr.Zero, BufferUsageHint.DynamicCopy);
        _pixels = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _pixels);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, (int)bytes, IntPtr.Zero, BufferUsageHint.DynamicRead);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
    }

    /// <summary>Clear the density and accumulate the orbits of <paramref name="s"/>.Seeds random seeds.</summary>
    public void Accumulate(PolyMap map, OrbitView view, OrbitSampling s)
    {
        GL.ClearNamedBufferData(_density, PixelInternalFormat.R32ui, PixelFormat.RedInteger, PixelType.UnsignedInt, IntPtr.Zero);
        int by = Coloring is { By: not OrbitColorBy.Density } c ? (int)c.By : 0;
        if (by != 0)
            ClearAttr();

        var (x0, y0, x1, y1) = view.Rect(Aspect);
        double sw = view.HalfHeight * Aspect * s.Spread, sh = view.HalfHeight * s.Spread;
        ComputeProgram acc = _accumulate.For(map.Family);
        acc.Use();
        FamilyPrograms.SetArray(acc, "a", map.ToArray());
        GL.Uniform4(acc.GetUniformLocation("view"), (float)x0, (float)y0, (float)x1, (float)y1);
        GL.Uniform4(acc.GetUniformLocation("seedBox"), (float)(view.Cx - sw), (float)(view.Cy - sh), (float)(view.Cx + sw), (float)(view.Cy + sh));
        GL.Uniform2(acc.GetUniformLocation("res"), Width, Height);
        GL.Uniform1(acc.GetUniformLocation("rngSeed"), s.RngSeed);
        acc.SetInt("transient", Math.Max(0, s.Transient));
        acc.SetInt("plotted", Math.Max(0, s.Plotted));
        acc.SetInt("cycleCheck", s.HideCycles ? 16 : 0);
        acc.SetFloat("cycleEps", (float)(1e-4 * view.HalfHeight));
        acc.SetInt("colorBy", by);
        if (Coloring is { Table: { } table })
            GL.Uniform1(acc.GetUniformLocation("eq[0]"), OrbitColoring.TableSize, table);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 5, _density);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 7, by != 0 ? _attr : _density); // density: never read

        int perDispatch = (int)Math.Clamp(StepsPerDispatch / Math.Max(1, s.Transient + s.Plotted), 4096, 1 << 20);
        for (int start = 0; start < s.Seeds; start += perDispatch)
        {
            int n = Math.Min(perDispatch, s.Seeds - start);
            acc.SetInt("seedCount", n);
            GL.Uniform1(acc.GetUniformLocation("seedOffset"), (uint)start);
            acc.Dispatch((n + 255) / 256, 1, 1);
        }
        GL.MemoryBarrier(MemoryBarrierFlags.ShaderStorageBarrierBit | MemoryBarrierFlags.BufferUpdateBarrierBit);
        PlottedTotal = s.PlottedTotal;
        _accumulatedBy = by;
    }

    /// <summary>Start a density-only accumulation by a different point source (e.g. a flow section).
    /// The caller adds SplatScale units per point to binding 5 and issues a shader storage barrier.</summary>
    internal void BeginDensity(long points)
    {
        GL.ClearNamedBufferData(_density, PixelInternalFormat.R32ui, PixelFormat.RedInteger, PixelType.UnsignedInt, IntPtr.Zero);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 5, _density);
        PlottedTotal = points;
        _accumulatedBy = 0;
    }

    private void ClearAttr()
    {
        if (_attr == 0)
        {
            _attr = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _attr);
            GL.BufferData(BufferTarget.ShaderStorageBuffer, new IntPtr(2L * Width * Height * 4), IntPtr.Zero, BufferUsageHint.DynamicCopy);
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
        }
        GL.ClearNamedBufferData(_attr, PixelInternalFormat.R32ui, PixelFormat.RedInteger, PixelType.UnsignedInt, IntPtr.Zero);
    }

    /// <summary>
    /// Clear the density and accumulate the ghost view (ghost.comp): orbits of <paramref name="s"/>.Seeds
    /// seeds drawn from <paramref name="seedBox"/> that escape slowly, or not at all. The density is
    /// normalised by the positions actually plotted, so brightness follows the ghost's shape, not how long
    /// its orbits live, and exposures carry over between sizes and budgets.
    /// </summary>
    public void AccumulateGhost(PolyMap map, OrbitView view, (double X0, double Y0, double X1, double Y1) seedBox,
                                GhostSampling s, GhostColorBy by = GhostColorBy.Density)
    {
        GL.ClearNamedBufferData(_density, PixelInternalFormat.R32ui, PixelFormat.RedInteger, PixelType.UnsignedInt, IntPtr.Zero);
        if (by != GhostColorBy.Density)
            ClearAttr();
        if (_counters == 0)
        {
            _counters = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _counters);
            GL.BufferData(BufferTarget.ShaderStorageBuffer, 8, IntPtr.Zero, BufferUsageHint.DynamicRead);
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
        }
        GL.ClearNamedBufferData(_counters, PixelInternalFormat.R32ui, PixelFormat.RedInteger, PixelType.UnsignedInt, IntPtr.Zero);

        var (x0, y0, x1, y1) = view.Rect(Aspect);
        ComputeProgram ghost = _ghost.For(map.Family);
        ghost.Use();
        FamilyPrograms.SetArray(ghost, "a", map.ToArray());
        GL.Uniform4(ghost.GetUniformLocation("view"), (float)x0, (float)y0, (float)x1, (float)y1);
        GL.Uniform4(ghost.GetUniformLocation("seedBox"), (float)seedBox.X0, (float)seedBox.Y0, (float)seedBox.X1, (float)seedBox.Y1);
        GL.Uniform2(ghost.GetUniformLocation("res"), Width, Height);
        GL.Uniform1(ghost.GetUniformLocation("rngSeed"), s.RngSeed);
        ghost.SetInt("maxIter", Math.Max(1, s.MaxIter));
        ghost.SetInt("minEscape", Math.Max(1, s.MinEscape));
        ghost.SetFloat("cycleEps", (float)(1e-4 * view.HalfHeight));
        ghost.SetInt("colorBy", (int)by);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 5, _density);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 7, by != GhostColorBy.Density ? _attr : _density); // density: never read
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 8, _counters);

        // Survivors run 2 x maxIter steps; most seeds far fewer.
        int perDispatch = (int)Math.Clamp(StepsPerDispatch / Math.Max(1, s.MaxIter), 1024, 1 << 20);
        for (int start = 0; start < s.Seeds; start += perDispatch)
        {
            int n = Math.Min(perDispatch, s.Seeds - start);
            ghost.SetInt("seedCount", n);
            GL.Uniform1(ghost.GetUniformLocation("seedOffset"), (uint)start);
            ghost.Dispatch((n + 255) / 256, 1, 1);
            GL.Flush();
        }
        GL.MemoryBarrier(MemoryBarrierFlags.ShaderStorageBarrierBit | MemoryBarrierFlags.BufferUpdateBarrierBit);
        PlottedTotal = Math.Max(1, GhostCounts().Points);
        _accumulatedBy = (int)by;
    }

    /// <summary>Seeds plotted and positions plotted by the last <see cref="AccumulateGhost"/>.</summary>
    public (long Seeds, long Points) GhostCounts()
    {
        var c = new uint[2];
        GL.GetNamedBufferSubData(_counters, IntPtr.Zero, 8, c);
        return (c[0], 64L * c[1]);
    }

    /// <summary>Raw fixed-point counts of the last accumulation (<see cref="SplatScale"/> per point), row 0 = bottom.</summary>
    public uint[] ReadDensity()
    {
        _countReadback ??= new uint[Width * Height];
        GL.GetNamedBufferSubData(_density, IntPtr.Zero, _countReadback.Length * sizeof(uint), _countReadback);
        return _countReadback;
    }

    /// <summary>
    /// Exposure for the tone map: the <paramref name="quantile"/> of density (per mean point per pixel) over
    /// the pixels the attractor covers. NaN when almost nothing was plotted (orbits escaped).
    /// </summary>
    public double MeasureExposure(double quantile = 0.995) => Exposure(ReadDensity(), PlottedTotal, quantile);

    public static double Exposure(uint[] counts, long plottedTotal, double quantile = 0.995)
    {
        uint floor = (uint)(0.05f * SplatScale);
        int n = 0;
        foreach (uint c in counts)
            if (c > floor)
                n++;
        if (n < 50 || plottedTotal <= 0)
            return double.NaN;
        var nz = new uint[n];
        int k = 0;
        foreach (uint c in counts)
            if (c > floor)
                nz[k++] = c;
        Array.Sort(nz);
        double mean = plottedTotal * (double)SplatScale / counts.Length;
        return nz[(int)(quantile * (n - 1))] / mean;
    }

    /// <summary>Tone-map the last accumulation into <paramref name="bgra"/> (bottom-up rows).</summary>
    public void Resolve(double exposure, int colorMap, float gamma, float knee, byte[] bgra)
    {
        double mean = Math.Max(PlottedTotal, 1) * (double)SplatScale / (Width * Height);
        _resolve.Use();
        GL.Uniform2(_resolve.GetUniformLocation("res"), Width, Height);
        _resolve.SetFloat("invMean", (float)(1.0 / mean));
        _resolve.SetFloat("knee", knee);
        _resolve.SetFloat("exposure", (float)Math.Max(exposure, 1e-3));
        _resolve.SetFloat("gamma", gamma);
        _resolve.SetInt("colorMode", colorMap);
        _resolve.SetInt("colorBy", _accumulatedBy);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 5, _density);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 6, _pixels);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 7, _accumulatedBy != 0 ? _attr : _density);
        _resolve.Dispatch((Width + 15) / 16, (Height + 15) / 16, 1);
        GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit);
        GL.GetNamedBufferSubData(_pixels, IntPtr.Zero, FrameBytes, bgra);
    }

    /// <summary>
    /// Accumulate and tone-map one frame. A NaN <paramref name="exposure"/> measures it from this frame
    /// (stills); videos pass a per-frame exposure smoothed along the path to avoid brightness pumping.
    /// Returns the exposure used.
    /// </summary>
    public double Render(PolyMap map, OrbitView view, OrbitSampling s, double exposure, int colorMap,
                         float gamma, float knee, byte[] bgra)
    {
        Accumulate(map, view, s);
        if (double.IsNaN(exposure))
        {
            exposure = MeasureExposure();
            if (double.IsNaN(exposure))
                exposure = 20;
        }
        Resolve(exposure, colorMap, gamma, knee, bgra);
        return exposure;
    }

    public void Dispose()
    {
        GL.DeleteBuffer(_density);
        GL.DeleteBuffer(_pixels);
        if (_attr != 0)
            GL.DeleteBuffer(_attr);
        if (_counters != 0)
            GL.DeleteBuffer(_counters);
        _ghost.Dispose();
        _accumulate.Dispose();
        _resolve.Dispose();
    }
}
