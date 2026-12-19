using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TotalFractal.Infrastructure;
using TotalFractal.Model;

namespace TotalFractal.Rendering;

/// <summary>
/// Evaluates many coefficient sets at once on the GPU at a small resolution and returns the raw smooth
/// escape counts (bounded pixels = -1), one row-major W*H image per set, row 0 = bottom of the view.
/// This is the measuring instrument of the parameter search: thousands of candidate maps per second
/// instead of one renderer frame each. Needs a current GL 4.5 context.
/// </summary>
public sealed class EscapeBatchEvaluator : IDisposable
{
    /// <summary>Sets per dispatch. Bounded so one dispatch stays well under the GPU watchdog limit.</summary>
    public const int BatchSize = 64;

    public int Width { get; }
    public int Height { get; }
    public int MaxIterations { get; set; }

    private readonly FamilyPrograms _programs = new("escape_batch.comp", "escape_batch");
    private readonly int _paramBuffer;
    private readonly int _escapeBuffer;
    private readonly float[] _params = new float[BatchSize * (MapFamily.MaxCount + 4)];
    private readonly float[] _readback;

    public EscapeBatchEvaluator(int width, int height, int maxIterations)
    {
        Width = width;
        Height = height;
        MaxIterations = maxIterations;
        _readback = new float[BatchSize * width * height];

        _paramBuffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _paramBuffer);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, _params.Length * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);
        _escapeBuffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, _escapeBuffer);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, _readback.Length * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicRead);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
    }

    /// <summary>
    /// Evaluate the escape panel (pixel = starting point) of each map over its own view rectangle
    /// (xmin, ymin, xmax, ymax). The maps share one family.
    /// </summary>
    public float[][] Evaluate(IReadOnlyList<(PolyMap map, Vector4 view)> items)
        => Evaluate(items, mode: 0, pairI: 0, pairJ: 6);

    /// <summary>
    /// Evaluate the coefficients panel: the view spans (a[pairI], a[pairJ]) (0-based indices), seed z0 = 0.
    /// </summary>
    public float[][] EvaluateCoeffPlane(IReadOnlyList<(PolyMap map, Vector4 view)> items, int pairI, int pairJ)
        => Evaluate(items, mode: 1, pairI, pairJ);

    private float[][] Evaluate(IReadOnlyList<(PolyMap map, Vector4 view)> items, int mode, int pairI, int pairJ)
    {
        int pixels = Width * Height;
        var result = new float[items.Count][];
        if (items.Count == 0)
            return result;
        MapFamily family = items[0].map.Family;
        if (items.Any(it => it.map.Family != family))
            throw new ArgumentException("A batch of maps must share one family.", nameof(items));
        int stride = family.Count + 4;
        ComputeProgram program = _programs.For(family);
        for (int start = 0; start < items.Count; start += BatchSize)
        {
            int n = Math.Min(BatchSize, items.Count - start);
            for (int k = 0; k < n; k++)
            {
                var (map, view) = items[start + k];
                int b = k * stride, c = family.Count;
                for (int i = 0; i < c; i++)
                    _params[b + i] = map[i];
                _params[b + c] = view.X;
                _params[b + c + 1] = view.Y;
                _params[b + c + 2] = view.Z;
                _params[b + c + 3] = view.W;
            }

            GL.NamedBufferSubData(_paramBuffer, IntPtr.Zero, n * stride * sizeof(float), _params);
            program.Use();
            GL.Uniform2(program.GetUniformLocation("res"), Width, Height);
            program.SetInt("maxIter", MaxIterations);
            program.SetInt("sampleCount", n);
            program.SetInt("mode", mode);
            program.SetIVec2("pair", pairI, pairJ);
            GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 3, _paramBuffer);
            GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 4, _escapeBuffer);
            program.Dispatch((Width + 7) / 8, (Height + 7) / 8, n);
            GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit | MemoryBarrierFlags.ShaderStorageBarrierBit);
            GL.GetNamedBufferSubData(_escapeBuffer, IntPtr.Zero, n * pixels * sizeof(float), _readback);

            for (int k = 0; k < n; k++)
            {
                var img = new float[pixels];
                Array.Copy(_readback, k * pixels, img, 0, pixels);
                result[start + k] = img;
            }
        }
        return result;
    }

    public void Dispose()
    {
        GL.DeleteBuffer(_paramBuffer);
        GL.DeleteBuffer(_escapeBuffer);
        _programs.Dispose();
    }
}
