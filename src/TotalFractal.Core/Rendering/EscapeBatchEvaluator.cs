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

    private readonly ComputeProgram _program;
    private readonly int _paramBuffer;
    private readonly int _escapeBuffer;
    private readonly float[] _params = new float[BatchSize * 16];
    private readonly float[] _readback;

    public EscapeBatchEvaluator(int width, int height, int maxIterations)
    {
        Width = width;
        Height = height;
        MaxIterations = maxIterations;
        _readback = new float[BatchSize * width * height];
        _program = new ComputeProgram(EmbeddedShaderSource.Load("escape_batch.comp"), "escape_batch");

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
    /// (xmin, ymin, xmax, ymax).
    /// </summary>
    public float[][] Evaluate(IReadOnlyList<(QuadraticMap map, Vector4 view)> items)
        => Evaluate(items, mode: 0, pairI: 0, pairJ: 6);

    /// <summary>
    /// Evaluate the coefficients panel: the view spans (a[pairI], a[pairJ]) (0-based indices), seed z0 = 0.
    /// </summary>
    public float[][] EvaluateCoeffPlane(IReadOnlyList<(QuadraticMap map, Vector4 view)> items, int pairI, int pairJ)
        => Evaluate(items, mode: 1, pairI, pairJ);

    private float[][] Evaluate(IReadOnlyList<(QuadraticMap map, Vector4 view)> items, int mode, int pairI, int pairJ)
    {
        int pixels = Width * Height;
        var result = new float[items.Count][];
        for (int start = 0; start < items.Count; start += BatchSize)
        {
            int n = Math.Min(BatchSize, items.Count - start);
            for (int k = 0; k < n; k++)
            {
                var (map, view) = items[start + k];
                int b = k * 16;
                for (int i = 0; i < 12; i++)
                    _params[b + i] = map[i];
                _params[b + 12] = view.X;
                _params[b + 13] = view.Y;
                _params[b + 14] = view.Z;
                _params[b + 15] = view.W;
            }

            GL.NamedBufferSubData(_paramBuffer, IntPtr.Zero, n * 16 * sizeof(float), _params);
            _program.Use();
            GL.Uniform2(_program.GetUniformLocation("res"), Width, Height);
            _program.SetInt("maxIter", MaxIterations);
            _program.SetInt("sampleCount", n);
            _program.SetInt("mode", mode);
            _program.SetIVec2("pair", pairI, pairJ);
            GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 3, _paramBuffer);
            GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 4, _escapeBuffer);
            _program.Dispatch((Width + 7) / 8, (Height + 7) / 8, n);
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
        _program.Dispose();
    }
}
