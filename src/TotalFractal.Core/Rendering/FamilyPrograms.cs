using OpenTK.Graphics.OpenGL4;
using TotalFractal.Infrastructure;
using TotalFractal.Model;

namespace TotalFractal.Rendering;

/// <summary>
/// A compute shader that iterates the map (it includes map.glsl), built once for each map family it is
/// used with, on first use. Needs the GL context current.
/// </summary>
public sealed class FamilyPrograms : IDisposable
{
    private readonly string _file;
    private readonly string _label;
    private readonly Dictionary<MapFamily, ComputeProgram> _programs = new();

    public FamilyPrograms(string file, string label)
    {
        _file = file;
        _label = label;
    }

    /// <summary>The program for maps of <paramref name="family"/>.</summary>
    public ComputeProgram For(MapFamily family)
    {
        if (!_programs.TryGetValue(family, out ComputeProgram? p))
        {
            p = new ComputeProgram(EmbeddedShaderSource.Load(_file, family), $"{_label}.{family.Name}");
            _programs[family] = p;
        }
        return p;
    }

    /// <summary>Set the float array uniform <paramref name="name"/> (e.g. "a") of <paramref name="program"/> to <paramref name="values"/>.</summary>
    public static void SetArray(ComputeProgram program, string name, float[] values)
        => GL.Uniform1(program.GetUniformLocation(name + "[0]"), values.Length, values);

    public void Dispose()
    {
        foreach (ComputeProgram p in _programs.Values)
            p.Dispose();
        _programs.Clear();
    }
}
