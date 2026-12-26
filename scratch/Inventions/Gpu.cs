using OpenTK.Graphics.OpenGL4;
using TotalFractal.Rendering;
namespace Inventions;

/// <summary>Runs any fields/NAME.glsl over the picture plane. Edit a shader and rerun: nothing to rebuild.</summary>
public sealed class Gpu : IDisposable
{
    private readonly ComputeProgram _p; private readonly ShaderStorageBuffer _out = new(), _data = new(), _lut = new();
    private readonly int _w, _h, _ss, _tile, _count;
    public Gpu(string file, int w, int h, int ss, int tile, float[] data)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(file))!;
        _p = new ComputeProgram(File.ReadAllText(Path.Combine(dir, "_prelude.glsl")) + "\n#line 1\n" + File.ReadAllText(file), Path.GetFileName(file));
        (_w, _h, _ss, _tile) = (w, h, ss, tile);
        _out.Upload(new uint[w * h]); _data.Upload(data.Length > 0 ? data : new float[4]); _lut.Upload(Pal.Lut); _count = data.Length;
    }
    public byte[] Render(double[] view, double[] p)
    {
        _p.Use(); _p.SetIVec2("res", _w, _h); _p.SetInt("ss", _ss); _p.SetInt("dataCount", _count);
        GL.Uniform3(_p.GetUniformLocation("view"), (float)view[0], (float)view[1], (float)view[2]);
        var f = new float[16]; for (int i = 0; i < p.Length; i++) f[i] = (float)p[i];
        GL.Uniform1(_p.GetUniformLocation("p[0]"), 16, f); GL.Uniform1(_p.GetUniformLocation("p"), 16, f);
        _out.Bind(0); _data.Bind(1); _lut.Bind(2);
        for (int y = 0; y < _h; y += _tile) for (int x = 0; x < _w; x += _tile)
            { _p.SetIVec2("offsetPx", x, y); _p.Dispatch((Math.Min(_tile, _w - x) + 7) / 8, (Math.Min(_tile, _h - y) + 7) / 8); GL.Finish(); }
        GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit);
        var o = new byte[_w * _h * 4]; GL.GetNamedBufferSubData(_out.Handle, IntPtr.Zero, o.Length, o);
        var e = GL.GetError(); if (e != ErrorCode.NoError) Console.WriteLine("GL " + e);
        return o;
    }
    public void Dispose() { _p.Dispose(); _out.Dispose(); _data.Dispose(); _lut.Dispose(); }
}
