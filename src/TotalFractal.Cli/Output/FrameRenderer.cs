using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Output;

/// <summary>Which of the GUI's three panels a still or frame shows.</summary>
public enum Panel { Grid = 0, Escape = 1, Coeffs = 2 }

/// <summary>Render settings shared by "render" and "frames" (and stored in path files).</summary>
public sealed class RenderSettings
{
    public int MaxIterations { get; set; } = 5000;
    public int ColorMap { get; set; } = 3;          // palette id, see TotalFractal.Rendering.Palettes (3 = magma)
    public float ColorScale { get; set; } = Renderer.DefaultColorScale;

    /// <summary>Escape view edges: null or "sharp" (default), "soft" (see <see cref="EdgeParams"/>).</summary>
    public string? Edge { get; set; }

    /// <summary>
    /// "soft": escaping samples within one pixel of the set blend up to half way to the interior colour, by a
    /// distance estimate, so sub-pixel islands stop flickering in zooms at the cost of slightly darker dust
    /// (measured on a Julia dive at 4K ss3: flicker halved, like ss6, for 1.5x the render time).
    /// </summary>
    public static (float Width, float Mix) EdgeParams(string? edge) => edge switch
    {
        "soft" => (1f, 0.5f),
        _ => (0f, 0f),
    };
}

/// <summary>
/// The GUI's <see cref="Renderer"/> configured for offline output: one maximized panel, no insets,
/// optional supersampling. Needs a current GL context (the CLI creates one at startup).
/// </summary>
public sealed class FrameRenderer : IDisposable
{
    private readonly Renderer _renderer = new();

    public int Width => _renderer.Width;
    public int Height => _renderer.Height;
    public int FrameBytes => Width * Height * 4;

    public FrameRenderer(int width, int height, Panel panel = Panel.Escape, int pairI = -1, int pairJ = -1, bool thumbnails = false)
    {
        if (width < 16 || height < 16 || width > 16384 || height > 16384)
            throw new CliException($"Unsupported frame size {width}x{height}.");
        _renderer.Initialize();
        _renderer.Resize(width, height);
        _renderer.SetCoeffPair(pairI, pairJ);
        _renderer.SetShowThumbnails(thumbnails);
        _renderer.SetDisplayMode((int)panel);
    }

    public Renderer Inner => _renderer;

    public void Configure(RenderSettings s, int supersample)
    {
        _settings = s;
        _renderer.SetSupersample(supersample);
        _renderer.SetColorScale(s.ColorScale);
        var (w, m) = RenderSettings.EdgeParams(s.Edge);
        _renderer.SetEdge(w, m);
    }

    private RenderSettings _settings = new();

    /// <summary>Change the iteration limit, colour map and colour scale for the next renders (animated looks).</summary>
    public void SetLook(int maxIterations, int colorMap, float colorScale)
    {
        if (_settings.MaxIterations == maxIterations && _settings.ColorMap == colorMap && _settings.ColorScale == colorScale)
            return;
        _settings = new RenderSettings { MaxIterations = maxIterations, ColorMap = colorMap, ColorScale = colorScale };
        _renderer.SetColorScale(colorScale);
    }

    /// <summary>Render the escape/coeffs panel for one map and view into <paramref name="bgra"/> (bottom-up rows).</summary>
    public void Render(PolyMap map, Vector2 center, float halfHeight, byte[] bgra)
    {
        _renderer.SetMap(map, 0, 1, _settings.MaxIterations, false, _settings.ColorMap, 0.5f);
        _renderer.SetView(center, halfHeight);
        _renderer.RenderFrame();
        _renderer.ReadPixels(bgra);
    }

    /// <summary>Block until the GPU has finished (for timing).</summary>
    public static void Finish() => GL.Finish();

    public void Dispose() => _renderer.Dispose();
}
