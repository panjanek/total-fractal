using OpenTK.Graphics.OpenGL4;
using TotalFractal.Infrastructure;
using TotalFractal.Model;

namespace TotalFractal.Rendering;

/// <summary>
/// GPU renderer of basins of attraction (basins.comp): every pixel a start point of one map, coloured by
/// the attractor of its <see cref="BasinCensus"/> that its orbit settles on. Gather style, with
/// supersampling, rendered in tiles to stay below the Windows GPU watchdog. Output rows are bottom-up
/// BGRA. Needs a current GL 4.3+ context.
/// </summary>
public sealed class BasinsRenderer : IDisposable
{
    /// <summary>Map steps per dispatch (samples x iterations).</summary>
    private const long StepsPerDispatch = 128_000_000;

    /// <summary>Cells per side of the cycle capture grid and of the set mask.</summary>
    private const int GridSize = 256, MaskSize = 512;

    /// <summary>Colour slots (cycle palettes).</summary>
    public const int Slots = 16;

    public const float DefaultColorScale = 0.035f, DefaultPhaseShade = 0.7f;
    public const int DefaultSettle = 128;

    public int Width { get; }
    public int Height { get; }
    public int FrameBytes => Width * Height * 4;

    public int MaxIterations { get; set; } = 1000;
    public int Supersample { get; set; } = 1;

    /// <summary>Steps in a row on the set's mask after which an orbit counts as settled on it (0 = run to maxIter).</summary>
    public int Settle { get; set; } = DefaultSettle;

    /// <summary>Palette of each cycle colour slot (slot k uses entry k mod length).</summary>
    public int[] SlotPalettes { get; set; } = { 7, 6, 2, 5 };
    public int SetPalette { get; set; } = 8;

    /// <summary>Palette of escaping start points (a dim ramp); -1 = black.</summary>
    public int EscapePalette { get; set; } = 3;

    public float ColorScale { get; set; } = DefaultColorScale;
    public float PhaseShade { get; set; } = DefaultPhaseShade;

    /// <summary>Capture radius of cycle points, relative to the view's half-height.</summary>
    public double CaptureRadius { get; set; } = 2e-3;

    private readonly ComputeProgram _program;
    private readonly int _pixels, _points, _info, _grid, _mask;
    private object? _maskFor;
    private (double X0, double Y0, double X1, double Y1, float[] Dist)? _maskData;

    public BasinsRenderer(int width, int height)
    {
        if (width < 8 || height < 8 || width > 16384 || height > 16384)
            throw new ArgumentOutOfRangeException(nameof(width), $"Unsupported size {width}x{height}.");
        Width = width;
        Height = height;
        _program = new ComputeProgram(EmbeddedShaderSource.Load("basins.comp"), "basins");
        _pixels = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _pixels);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, FrameBytes, IntPtr.Zero, BufferUsageHint.DynamicRead);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
        _points = GL.GenBuffer();
        _info = GL.GenBuffer();
        _grid = GL.GenBuffer();
        _mask = GL.GenBuffer();
        foreach (int buffer in new[] { _points, _info, _grid, _mask })
            Upload(buffer, new int[4]);
    }

    /// <summary>
    /// The shade of each phase of a cycle (0..1) and their largest sum. Phases split level by level along
    /// the divisors of the period (12: mod 2, then mod 4, then mod 12), each level shading half as much as
    /// the one before, and fading in (with the square of) how far apart the points it tells apart are: a
    /// cycle born by period doubling keeps its parent's phases and adds faint new ones that grow as it
    /// opens up, instead of switching to a new pattern.
    /// </summary>
    public static (double[] Shade, double Total) PhaseValues(BasinCycle c, double halfHeight)
    {
        int p = c.Period;
        var shade = new double[p];
        double total = 0, amplitude = 0.5;
        for (int q = 1; q < p; amplitude *= 0.5)
        {
            int r = 2;
            while ((p / q) % r != 0)
                r++;
            int next = q * r;
            double spread = double.MaxValue;
            for (int i = 0; i < p; i++)
                for (int j = i + 1; j < p; j++)
                    if (i % q == j % q && i % next != j % next)
                        spread = Math.Min(spread, Hypot(c.X[j] - c.X[i], c.Y[j] - c.Y[i]));
            double w = Math.Clamp(spread / (0.3 * halfHeight), 0, 1);
            w *= w * amplitude;
            for (int i = 0; i < p; i++)
                shade[i] += w * ((i % next) / q) / (r - 1);
            total += w;
            q = next;
        }
        return (shade, total);
    }

    /// <summary>Render the start points of <paramref name="view"/> for map <paramref name="a"/> with its census.</summary>
    public void Render(double[] a, BasinCensus census, OrbitView view, byte[] bgra)
    {
        double aspect = (double)Width / Height;
        var (x0, y0, x1, y1) = view.Rect(aspect);
        int ss = Math.Clamp(Supersample, 1, 8), iters = Math.Max(1, MaxIterations);

        // Cycles: points with their capture radius, and the grid naming the point near each cell.
        var pts = new List<float>();
        var info = new List<int>();
        foreach (BasinCycle c in census.Cycles)
        {
            var (phase, phaseTotal) = PhaseValues(c, view.HalfHeight);
            int total = (int)Math.Round(1000 * phaseTotal);
            for (int i = 0; i < c.Period; i++)
            {
                // Only other cycles limit the radius: a cycle's own points may lie closer (just after a
                // period doubling), where capture by the wrong one of them only shifts a faint phase.
                double nearest = double.MaxValue;
                foreach (BasinCycle o in census.Cycles)
                    if (!ReferenceEquals(o, c))
                        for (int j = 0; j < o.Period; j++)
                            nearest = Math.Min(nearest, Math.Sqrt((o.X[j] - c.X[i]) * (o.X[j] - c.X[i]) + (o.Y[j] - c.Y[i]) * (o.Y[j] - c.Y[i])));
                double eps = Math.Min(CaptureRadius * view.HalfHeight, 0.3 * nearest);
                pts.AddRange(new[] { (float)c.X[i], (float)c.Y[i], (float)eps, (float)(1.0 / Math.Log(1.0 / c.Rate)) });
                info.AddRange(new[] { Math.Max(0, c.Slot), i, c.Period, (int)Math.Round(1000 * phase[i]) + 1001 * total });
            }
        }
        int gridN = 0;
        var gridBox = (0.0, 0.0, 1.0, 1.0);
        if (pts.Count > 0)
        {
            int k = pts.Count / 4;
            double gx0 = double.MaxValue, gy0 = double.MaxValue, gx1 = double.MinValue, gy1 = double.MinValue;
            for (int i = 0; i < k; i++)
            {
                double px = pts[4 * i], py = pts[4 * i + 1], e = pts[4 * i + 2];
                gx0 = Math.Min(gx0, px - e);
                gy0 = Math.Min(gy0, py - e);
                gx1 = Math.Max(gx1, px + e);
                gy1 = Math.Max(gy1, py + e);
            }
            var grid = new int[GridSize * GridSize];
            double cw = (gx1 - gx0) / GridSize, ch = (gy1 - gy0) / GridSize;
            for (int i = 0; i < k; i++)
            {
                double px = pts[4 * i], py = pts[4 * i + 1], e = pts[4 * i + 2];
                int i0 = Math.Clamp((int)((px - e - gx0) / cw), 0, GridSize - 1), i1 = Math.Clamp((int)((px + e - gx0) / cw), 0, GridSize - 1);
                int j0 = Math.Clamp((int)((py - e - gy0) / ch), 0, GridSize - 1), j1 = Math.Clamp((int)((py + e - gy0) / ch), 0, GridSize - 1);
                for (int gj = j0; gj <= j1; gj++)
                    for (int gi = i0; gi <= i1; gi++)
                    {
                        double cx = gx0 + (gi + 0.5) * cw, cy = gy0 + (gj + 0.5) * ch;
                        int old = grid[gj * GridSize + gi] - 1;
                        if (old < 0 || Hypot(cx - px, cy - py) < Hypot(cx - pts[4 * old], cy - pts[4 * old + 1]))
                            grid[gj * GridSize + gi] = i + 1;
                    }
            }
            Upload(_points, pts.ToArray());
            Upload(_info, info.ToArray());
            Upload(_grid, grid);
            gridN = GridSize;
            gridBox = (gx0, gy0, gx1, gy1);
        }

        // The set's mask (kept while the same census is rendered again, e.g. for a palette cross-fade).
        if (!ReferenceEquals(_maskFor, census))
        {
            _maskFor = census;
            _maskData = census.Set is { } s ? Basins.SetMask(a, s.X, s.Y, MaskSize) : null;
            if (_maskData is { } md)
                Upload(_mask, md.Dist);
        }

        _program.Use();
        GL.Uniform2(_program.GetUniformLocation("res"), Width, Height);
        GL.Uniform4(_program.GetUniformLocation("view"), (float)x0, (float)y0, (float)x1, (float)y1);
        GL.Uniform1(_program.GetUniformLocation("a[0]"), 12, a.Select(c => (float)c).ToArray());
        _program.SetInt("maxIter", iters);
        _program.SetInt("ss", ss);
        GL.Uniform4(_program.GetUniformLocation("gridBox"), (float)gridBox.Item1, (float)gridBox.Item2, (float)gridBox.Item3, (float)gridBox.Item4);
        _program.SetInt("gridN", gridN);
        _program.SetInt("cycleCount", pts.Count / 4);
        if (_maskData is { } m)
        {
            GL.Uniform4(_program.GetUniformLocation("maskBox"), (float)m.X0, (float)m.Y0, (float)m.X1, (float)m.Y1);
            _program.SetInt("maskN", MaskSize);
        }
        else
            _program.SetInt("maskN", 0);
        _program.SetInt("settle", Math.Max(0, Settle));
        var slots = Enumerable.Range(0, Slots).Select(i => SlotPalettes.Length == 0 ? 7 : SlotPalettes[i % SlotPalettes.Length]).ToArray();
        GL.Uniform1(_program.GetUniformLocation("slotPalette[0]"), Slots, slots);
        _program.SetInt("setPalette", SetPalette);
        _program.SetInt("escapePalette", EscapePalette);
        _program.SetFloat("colorScale", ColorScale);
        _program.SetFloat("phaseShade", Math.Clamp(PhaseShade, 0f, 1f));
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 6, _pixels);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 7, _points);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 8, _info);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 9, _grid);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 10, _mask);

        int tile = (int)Math.Sqrt(StepsPerDispatch / ((double)ss * ss * iters));
        tile = Math.Max(8, tile / 8 * 8);
        for (int ty = 0; ty < Height; ty += tile)
            for (int tx = 0; tx < Width; tx += tile)
            {
                int tw = Math.Min(tile, Width - tx), th = Math.Min(tile, Height - ty);
                _program.SetIVec2("tileOffset", tx, ty);
                _program.Dispatch((tw + 7) / 8, (th + 7) / 8, 1);
                GL.Flush();
            }
        GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit);
        GL.GetNamedBufferSubData(_pixels, IntPtr.Zero, FrameBytes, bgra);
    }

    private static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);

    private static void Upload<T>(int buffer, T[] data) where T : struct
    {
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, buffer);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, Math.Max(16, data.Length * System.Runtime.InteropServices.Marshal.SizeOf<T>()), data, BufferUsageHint.DynamicDraw);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
    }

    public void Dispose()
    {
        _program.Dispose();
        GL.DeleteBuffer(_pixels);
        GL.DeleteBuffer(_points);
        GL.DeleteBuffer(_info);
        GL.DeleteBuffer(_grid);
        GL.DeleteBuffer(_mask);
    }
}
