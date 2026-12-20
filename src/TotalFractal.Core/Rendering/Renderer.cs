using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TotalFractal.Infrastructure;
using TotalFractal.Model;

namespace TotalFractal.Rendering;

/// <summary>
/// Owns the OpenGL rendering pipeline. Deliberately host-agnostic: it knows nothing about
/// WPF, WinForms or GLControl. The caller must make a GL context current before invoking
/// any method, and supply the surface size via <see cref="Resize"/>.
///
/// Stage 1 pipeline (quadratic-map grid deformation):
///   clear scatter texture -> solve.comp transforms each seed point once and scatters a
///   white splat into the texture -> display pass samples the texture onto an offscreen FBO.
///   The FBO is then blitted to the window (<see cref="BlitToDefault"/>) or read back to a
///   PNG (<see cref="ReadPixels"/>).
/// </summary>
public sealed class Renderer : IDisposable
{
    // The passes that iterate the map, built per map family (map.glsl); they take the coefficients as the
    // uniform array a[].
    private FamilyPrograms _solve = null!;
    private FamilyPrograms _escape = null!;
    private FamilyPrograms _coeffProgram = null!;
    private ComputeProgram _resolve = null!;
    private ShaderProgram _display = null!;
    private Texture _scatterTex = null!;
    private Texture _accumTex = null!;
    private Texture _fractalTex = null!;
    private Texture _coeffTex = null!;
    private Framebuffer _fbo = null!;
    private FullscreenQuad _quad = null!;
    private ShaderStorageBuffer _seeds = null!;
    private UniformBuffer _config = null!;

    private int _width = 1;
    private int _height = 1;
    private bool _initialized;

    // Current map state. Default is the complex squaring map z^2+c (PolyMap.Example), so the
    // escape panel is a Julia set and the a1-a7 coefficients panel is the classic Mandelbrot set.
    private PolyMap _map = PolyMap.Example;
    private int _splatRadius = 1;
    private int _iterations = 1;
    private int _pointCount;

    // Shared world-space view, navigated by the mouse and applied to BOTH passes. Stored as
    // center + half-height; the rectangle is derived per-frame with the panel aspect so pixels
    // stay square. Zooming shrinks the half-height (smaller plane section at constant resolution).
    private Vector2 _viewCenter = new(0f, 0f);
    private float _viewHalfHeight = 2.5f;
    private const float MinHalfHeight = 1e-4f;
    private const float MaxHalfHeight = 1e4f;

    // Animation target the current view eases toward (wheel zoom). Pan/SetView write both so they
    // stay instant. AdvanceView() steps current -> target with log-space exponential smoothing.
    private Vector2 _targetCenter = new(0f, 0f);
    private float _targetHalfHeight = 2.5f;
    private const float ViewStiffness = 14f;  // larger = snappier (settles in ~200 ms)
    private const float ViewSettleEps = 1e-3f;

    // Escape-time iteration cap for the fractal panels (driven by the "Max iterations" dropdown).
    private int _maxIterations = 200;

    // When true, the grid pass plots every iteration step (the orbit), not just the final point.
    private bool _plotAll;

    // Selected fractal colour map id (0 = gradient .. 4 = classic); applied to both fractal passes.
    private int _colorMap;

    // Per-visit grey level [0,1] for the accumulating grid plot (resolve: brightness = count * this).
    private float _gridIntensity = 0.5f;

    // Fractal colour-ramp steepness per escape iteration (f = 1 - exp(-sn * scale)); 0.12 is the
    // original look. Lower values spread slow-escaping detail over more of the palette.
    private float _colorScale = DefaultColorScale;
    private float _edgeWidth, _edgeMix;
    public const float DefaultColorScale = 0.12f;

    // Supersampling for the two fractal passes: an N x N grid of sub-pixel samples per output pixel,
    // averaged in the shader (1 = off). Used by the offline frame renderer to stop filament shimmer.
    private int _supersample = 1;

    // Upper bound on samples (pixels x supersamples) per compute dispatch. Larger images are rendered
    // in tiles with a flush between them so no single dispatch runs long enough to trip the Windows
    // GPU watchdog (TDR, ~2 s) at 4K with heavy supersampling and high iteration caps.
    private const long MaxSamplesPerDispatch = 4L * 1024 * 1024;

    // Fixed-point weight scale used by solve.comp's blurred splat (MUST match its SPLAT_SCALE); the
    // resolve intensity is divided by this so a full-weight centre texel keeps the same brightness.
    private const float SplatScale = 256f;

    // Which panel is maximized (index into the active texture list). The others become insets.
    private int _displayMode;

    // When false, only the maximized panel is drawn (the lower-left/right inset thumbnails are hidden).
    private bool _showThumbnails = true;

    // Coefficients-fractal pair (0-based indexes into a1..a12); -1 = none (panel disabled).
    private int _coeffI = -1;
    private int _coeffJ = -1;

    // Reused per-frame scratch holding the active panels' viewport rectangles (maximized + insets).
    // Built by GetPanelLayout and consumed by both the display loop and the pick hit-test so the two
    // can never disagree about where a panel is on screen.
    private readonly List<PanelRect> _panelLayout = new();

    // One panel's viewport rectangle (GL origin = bottom-left) plus its index into the active list.
    private readonly struct PanelRect
    {
        public readonly int ActiveIndex, X, Y, W, H;
        public PanelRect(int activeIndex, int x, int y, int w, int h)
        {
            ActiveIndex = activeIndex; X = x; Y = y; W = w; H = h;
        }
    }

    /// <summary>The coefficients-fractal panel's on-screen rectangle in top-left client pixels.</summary>
    public readonly record struct CoeffPanelRect(int X, int Y, int W, int H);

    // Pending seed grid. Set on the UI thread (pure CPU); the actual GL upload is deferred to
    // RenderFrame (which runs with the context current), keeping all GL calls inside Paint.
    private (int lines, int samples, Vector2 min, Vector2 max) _seedParams = (20, 1000, new(-1f, -1f), new(1f, 1f));
    private bool _seedsDirty = true;

    public int Width => _width;
    public int Height => _height;

    public void Initialize()
    {
        if (_initialized)
            return;

        _solve = new FamilyPrograms("solve.comp", "solve");
        _escape = new FamilyPrograms("escape.comp", "escape");
        _coeffProgram = new FamilyPrograms("coeffs.comp", "coeffs");
        _resolve = new ComputeProgram(EmbeddedShaderSource.Load("resolve.comp"), "resolve");
        _display = new ShaderProgram(
            EmbeddedShaderSource.Load("display.vert"),
            EmbeddedShaderSource.Load("display.frag"),
            "display");

        _scatterTex = new Texture(SizedInternalFormat.Rgba8);
        _accumTex = new Texture(SizedInternalFormat.R32ui);
        _fractalTex = new Texture(SizedInternalFormat.Rgba8);
        _coeffTex = new Texture(SizedInternalFormat.Rgba8);
        _fbo = new Framebuffer(SizedInternalFormat.Rgba8);
        _quad = new FullscreenQuad();

        _seeds = new ShaderStorageBuffer();
        _config = new UniformBuffer();

        // Seeds are built lazily on the first RenderFrame (see _seedsDirty default).
        _initialized = true;
    }

    /// <summary>
    /// Request a new seed grid. Pure CPU: stores the parameters and marks the buffer dirty;
    /// the GL upload happens in <see cref="RenderFrame"/>. Safe to call from a UI event handler.
    /// </summary>
    public void SetSeeds(int linesPerAxis, int samplesPerLine, Vector2 min, Vector2 max)
    {
        _seedParams = (linesPerAxis, samplesPerLine, min, max);
        _seedsDirty = true;
    }

    private void RebuildSeeds()
    {
        var (lines, samples, min, max) = _seedParams;
        Vector2[] points = GridSeeds.Generate(lines, samples, min, max);
        _seeds.Upload(points);
        _pointCount = points.Length;
    }

    /// <summary>Select which panel is maximized (index into the active texture list).</summary>
    public void SetDisplayMode(int mode) => _displayMode = Math.Clamp(mode, 0, ActivePanelCount - 1);

    /// <summary>Show or hide the inset thumbnail panels (when hidden, only the maximized panel draws).</summary>
    public void SetShowThumbnails(bool show) => _showThumbnails = show;

    /// <summary>Set the coefficients-fractal pair (0-based indexes); pass (-1, -1) to disable it.</summary>
    public void SetCoeffPair(int i, int j)
    {
        _coeffI = i;
        _coeffJ = j;
        _displayMode = Math.Clamp(_displayMode, 0, ActivePanelCount - 1);
    }

    // grid + escape are always active; the coefficients fractal adds a third when a pair is set.
    private int ActivePanelCount => _coeffI >= 0 ? 3 : 2;

    /// <summary>Set the coefficients, splat radius, grid iterations, fractal max iterations, plot-all flag, colour map, and grid intensity.</summary>
    public void SetMap(PolyMap map, int splatRadius, int iterations, int maxIterations, bool plotAll, int colorMap, float intensity)
    {
        _map = map;
        _splatRadius = Math.Max(0, splatRadius);
        _iterations = Math.Max(1, iterations);
        _maxIterations = Math.Max(1, maxIterations);
        _plotAll = plotAll;
        _colorMap = colorMap;
        _gridIntensity = intensity;
    }

    /// <summary>Fractal colour-ramp steepness (default <see cref="DefaultColorScale"/>).</summary>
    public void SetColorScale(float scale) => _colorScale = scale > 0f ? scale : DefaultColorScale;

    /// <summary>
    /// Soft edges of the escape view: escaping samples within <paramref name="widthPixels"/> pixels of the set
    /// (by a distance estimate) blend up to <paramref name="mix"/> of the way to the interior colour, which
    /// steadies sub-pixel islands in zooms. 0 = off (the classic hard edge).
    /// </summary>
    public void SetEdge(float widthPixels, float mix)
    {
        _edgeWidth = Math.Max(0f, widthPixels);
        _edgeMix = Math.Clamp(mix, 0f, 1f);
    }

    /// <summary>Supersampling for the fractal panels: N x N samples per pixel (1 = off, max 8).</summary>
    public void SetSupersample(int samplesPerAxis) => _supersample = Math.Clamp(samplesPerAxis, 1, 8);

    /// <summary>Set the shared view directly (world center + half-height). Instant (no animation).</summary>
    public void SetView(Vector2 center, float halfHeight)
    {
        float h = Math.Clamp(halfHeight, MinHalfHeight, MaxHalfHeight);
        _viewCenter = _targetCenter = center;
        _viewHalfHeight = _targetHalfHeight = h;
    }

    /// <summary>Map a client pixel (top-left origin) to a world point under the current view.</summary>
    public Vector2 ScreenToWorld(double px, double py, int w, int h)
        => _viewCenter + OffsetFromCenter(px, py, w, h, _viewHalfHeight);

    /// <summary>Pan so the given world point stays under the cursor pixel (drag gesture). Instant.</summary>
    public void PanToKeepWorldAtPixel(Vector2 grabWorld, double px, double py, int w, int h)
    {
        _viewCenter = grabWorld - OffsetFromCenter(px, py, w, h, _viewHalfHeight);
        _targetCenter = _viewCenter;           // cancel any in-flight zoom ease
        _targetHalfHeight = _viewHalfHeight;
    }

    /// <summary>
    /// Zoom about the cursor: factor &gt; 1 zooms in. Updates only the animation TARGET; the
    /// current view eases toward it in <see cref="AdvanceView"/>.
    /// </summary>
    public void ZoomAt(double px, double py, int w, int h, float factor)
    {
        Vector2 wc = ScreenToWorld(px, py, w, h); // world point under the cursor (current view)
        _targetHalfHeight = Math.Clamp(_targetHalfHeight / factor, MinHalfHeight, MaxHalfHeight);
        _targetCenter = wc - OffsetFromCenter(px, py, w, h, _targetHalfHeight); // home target on cursor
    }

    /// <summary>
    /// Ease the current view toward the target by one frame (dt seconds). Half-height is eased in
    /// log space for a visually constant-rate zoom. Returns true while still animating.
    /// </summary>
    public bool AdvanceView(double dt)
    {
        float logCur = MathF.Log(_viewHalfHeight);
        float logTgt = MathF.Log(_targetHalfHeight);
        bool settled = MathF.Abs(logCur - logTgt) < ViewSettleEps &&
                       (_targetCenter - _viewCenter).LengthSquared <
                           (ViewSettleEps * _viewHalfHeight) * (ViewSettleEps * _viewHalfHeight);
        if (settled)
        {
            _viewCenter = _targetCenter;
            _viewHalfHeight = _targetHalfHeight;
            return false;
        }

        float t = 1f - MathF.Exp(-ViewStiffness * (float)dt);
        _viewHalfHeight = MathF.Exp(logCur + (logTgt - logCur) * t);
        _viewCenter = Vector2.Lerp(_viewCenter, _targetCenter, t);
        return true;
    }

    // World offset from the view center for a client pixel, at a given half-height. Y is flipped
    // (py=0 top -> +halfHeight).
    private Vector2 OffsetFromCenter(double px, double py, int w, int h, float halfHeight)
    {
        float halfW = halfHeight * ((float)w / h);
        float fx = (float)(2.0 * px / w - 1.0);
        float fy = (float)(1.0 - 2.0 * py / h);
        return new Vector2(fx * halfW, fy * halfHeight);
    }

    /// <summary>
    /// Hit-test a client pixel (top-left origin) against the coefficients-fractal panel. On a hit,
    /// <paramref name="value"/> is the (a[CoeffI], a[CoeffJ]) world point under the cursor and
    /// <paramref name="panel"/> is that panel's screen rectangle (so a drag can keep mapping against
    /// it). Returns false when no coefficient pair is selected or the pixel is over another panel.
    /// </summary>
    public bool TryPickCoeffValue(int mouseX, int mouseY, out Vector2 value, out CoeffPanelRect panel)
    {
        value = default;
        panel = default;
        if (_coeffI < 0)
            return false; // coefficients panel disabled

        int activeCount = ActivePanelCount;
        int mode = Math.Clamp(_displayMode, 0, activeCount - 1);
        GetPanelLayout(activeCount, mode, _panelLayout);

        // Insets are drawn last (on top of the maximized panel), so test them first: walk the layout
        // in reverse and take the first rectangle that contains the cursor.
        for (int i = _panelLayout.Count - 1; i >= 0; i--)
        {
            PanelRect r = _panelLayout[i];
            int tlX = r.X;                   // X is identical in GL and top-left coords
            int tlY = _height - (r.Y + r.H); // flip GL bottom-left -> top-left
            if (mouseX < tlX || mouseX >= tlX + r.W || mouseY < tlY || mouseY >= tlY + r.H)
                continue;

            // The coefficients panel is the last entry in the active list (highest index). If the
            // top-most panel here is anything else, the cursor is over an occluding panel.
            if (r.ActiveIndex != activeCount - 1)
                return false;

            panel = new CoeffPanelRect(tlX, tlY, r.W, r.H);
            value = ScreenToWorld(mouseX - tlX, mouseY - tlY, r.W, r.H);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Map a client pixel to the (a[CoeffI], a[CoeffJ]) world point within a previously captured
    /// coefficients-panel rectangle. Used to keep a pick-drag live even past the panel edges.
    /// </summary>
    public Vector2 CoeffValueFromPanel(CoeffPanelRect p, int mouseX, int mouseY)
        => _viewCenter + OffsetFromCenter(mouseX - p.X, mouseY - p.Y, p.W, p.H, _viewHalfHeight);

    public void Resize(int width, int height)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _scatterTex.Allocate(_width, _height);
        _accumTex.Allocate(_width, _height); // r32ui visit-count buffer for the accumulating grid plot
        // Both textures are full-resolution; either can be maximized or shown as the inset
        // (the inset viewport downscales via the sampler), so the toggle needs no reallocation.
        _fractalTex.Allocate(_width, _height);
        _coeffTex.Allocate(_width, _height);
        _fbo.Resize(_width, _height);
    }

    public void RenderFrame()
    {
        // Which panels are visible this frame -> which passes are worth computing. With thumbnails
        // off only the maximized panel is shown, so the other passes are skipped (their textures are
        // not sampled, and any panel that becomes visible is recomputed on that same frame). Active
        // list order: scatter = 0, fractal = 1, coeff = 2.
        int activeCount = ActivePanelCount;
        int mode = Math.Clamp(_displayMode, 0, activeCount - 1);
        bool gridNeeded = _showThumbnails || mode == 0;
        bool escapeNeeded = _showThumbnails || mode == 1;
        bool coeffNeeded = _coeffI >= 0 && (_showThumbnails || mode == 2);

        // 0) Rebuild the seed buffer if axis count / points per axis changed (GL upload here, where
        //    the context is current) - but only when the grid is actually drawn; otherwise leave it
        //    dirty so it rebuilds when the grid next becomes visible.
        if (_seedsDirty && gridNeeded)
        {
            RebuildSeeds();
            _seedsDirty = false;
        }

        // 1) Push current state into the config UBO. The shared view rectangle is derived from
        //    center + half-height + panel aspect so pixels stay square; both passes read it.
        float halfW = _viewHalfHeight * ((float)_width / _height);
        var viewRect = new Vector4(
            _viewCenter.X - halfW, _viewCenter.Y - _viewHalfHeight,
            _viewCenter.X + halfW, _viewCenter.Y + _viewHalfHeight);

        float[] coeffs = _map.ToArray();
        var cfg = new SolveConfig
        {
            View = viewRect,
            Dims = new Vector4i(_pointCount, _width, _height, _splatRadius),
            Iter = new Vector4i(_iterations, _maxIterations, _coeffI, _coeffJ),
            Flags = new Vector4i(_plotAll ? 1 : 0, _colorMap, _supersample, 0),
        };
        _config.Update(ref cfg);
        _config.Bind(1);

        // 2) Grid accumulation pass (only when the grid panel is visible): clear the visit-count
        //    buffer, atomic-add 1 per plotted texel, then resolve count * intensity -> grayscale.
        if (gridNeeded)
        {
            GL.ClearTexImage(_accumTex.Handle, 0, PixelFormat.RedInteger, PixelType.UnsignedInt, IntPtr.Zero);
            ComputeProgram solve = _solve.For(_map.Family);
            solve.Use();
            FamilyPrograms.SetArray(solve, "a", coeffs);
            _accumTex.BindImage(0, TextureAccess.ReadWrite); // r32ui image for imageAtomicAdd
            _seeds.Bind(0);
            solve.Dispatch((_pointCount + 255) / 256, 1, 1);

            GL.MemoryBarrier(MemoryBarrierFlags.ShaderImageAccessBarrierBit); // solve atomics visible to resolve
            _resolve.Use();
            _accumTex.BindImage(0, TextureAccess.ReadOnly);
            _scatterTex.BindImage(1, TextureAccess.WriteOnly);
            _resolve.SetFloat("intensity", _gridIntensity / SplatScale);
            _resolve.Dispatch((_width + 7) / 8, (_height + 7) / 8, 1);
        }

        // 3) Escape-time fractal pass (filled Julia set), one invocation per pixel. No clear needed.
        if (escapeNeeded)
        {
            ComputeProgram escape = _escape.For(_map.Family);
            escape.Use();
            FamilyPrograms.SetArray(escape, "a", coeffs);
            _fractalTex.BindImage(1, TextureAccess.WriteOnly);
            escape.SetFloat("colorScale", _colorScale);
            escape.SetFloat("edgeWidth", _edgeWidth);
            escape.SetFloat("edgeMix", _edgeMix);
            DispatchTiled(escape, _fractalTex.Width, _fractalTex.Height);
        }

        // 4) Coefficients (parameter-space) fractal pass - only when its panel is selected and visible.
        if (coeffNeeded)
        {
            ComputeProgram coeff = _coeffProgram.For(_map.Family);
            coeff.Use();
            FamilyPrograms.SetArray(coeff, "a", coeffs);
            _coeffTex.BindImage(2, TextureAccess.WriteOnly);
            coeff.SetFloat("colorScale", _colorScale);
            DispatchTiled(coeff, _coeffTex.Width, _coeffTex.Height);
        }

        // One barrier covers all image writes before the display pass samples the textures.
        GL.MemoryBarrier(MemoryBarrierFlags.ShaderImageAccessBarrierBit |
                         MemoryBarrierFlags.TextureFetchBarrierBit);

        // 5) Display pass - composite the active panels onto the offscreen FBO.
        _fbo.Bind();
        GL.ClearColor(0f, 0f, 0f, 1f);
        GL.Viewport(0, 0, _width, _height);
        GL.Clear(ClearBufferMask.ColorBufferBit);

        // Active textures in fixed order; coefficients fractal only when a pair is selected.
        Texture[] active = _coeffI >= 0
            ? new[] { _scatterTex, _fractalTex, _coeffTex }
            : new[] { _scatterTex, _fractalTex };
        // 'mode' was computed at the top of the frame (active.Length == activeCount).

        // Crosshair marker on the coefficients panel: invert the coeffs.comp pixel->coefficient
        // mapping for the currently selected coefficients, using the same shared view rectangle.
        bool markerValid = _coeffI >= 0;
        Vector2 markerUv = default;
        if (markerValid)
            markerUv = new Vector2(
                (_map[_coeffI] - viewRect.X) / (viewRect.Z - viewRect.X),
                (_map[_coeffJ] - viewRect.Y) / (viewRect.W - viewRect.Y));

        // Maximized panel fills the window; the remaining ones go to the lower-left then lower-right
        // insets (GL origin = bottom-left). Mode 0 => grid full, escape lower-left, coeffs lower-right.
        GetPanelLayout(active.Length, mode, _panelLayout);
        foreach (PanelRect r in _panelLayout)
        {
            Texture tex = active[r.ActiveIndex];
            DrawPanel(tex, r.X, r.Y, r.W, r.H, markerValid && ReferenceEquals(tex, _coeffTex), markerUv);
        }

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    /// <summary>
    /// Dispatch a per-pixel fractal program (8x8 workgroups, reads the tileOffset uniform) over a
    /// w x h image. Small or un-supersampled images (the interactive GUI) go out as one dispatch; heavy
    /// offline frames are split into square tiles with a flush after each, bounding each dispatch's run
    /// time. The program must already be in use.
    /// </summary>
    private void DispatchTiled(ComputeProgram program, int w, int h)
    {
        long samplesPerPixel = (long)_supersample * _supersample;
        int tile = (int)Math.Sqrt(MaxSamplesPerDispatch / samplesPerPixel);
        tile = Math.Max(64, tile / 8 * 8);
        if (tile >= w && tile >= h)
        {
            program.SetIVec2("tileOffset", 0, 0);
            program.Dispatch((w + 7) / 8, (h + 7) / 8, 1);
            return;
        }

        for (int y0 = 0; y0 < h; y0 += tile)
            for (int x0 = 0; x0 < w; x0 += tile)
            {
                int tw = Math.Min(tile, w - x0), th = Math.Min(tile, h - y0);
                program.SetIVec2("tileOffset", x0, y0);
                program.Dispatch((tw + 7) / 8, (th + 7) / 8, 1);
                GL.Flush();
            }
    }

    /// <summary>
    /// Compute the active panels' viewport rectangles (GL origin = bottom-left) in DRAW order: the
    /// maximized panel first (full window), then the remaining panels in the lower-left and then
    /// lower-right inset slots. Shared by the display loop and the pick hit-test so they can't drift.
    /// </summary>
    private void GetPanelLayout(int activeCount, int mode, List<PanelRect> dst)
    {
        dst.Clear();
        dst.Add(new PanelRect(mode, 0, 0, _width, _height));
        if (!_showThumbnails)
            return; // thumbnails off: only the maximized panel
        int iw = _width / 3, ih = _height / 3, slot = 0;
        for (int k = 0; k < activeCount; k++)
        {
            if (k == mode)
                continue;
            int x = slot == 0 ? 0 : _width - iw; // slot 0 = lower-left, slot 1 = lower-right
            dst.Add(new PanelRect(k, x, 0, iw, ih));
            slot++;
        }
    }

    /// <summary>
    /// Draw a texture into a sub-rectangle of the bound framebuffer (one display panel). When
    /// <paramref name="showMarker"/> is set the display shader overlays a crosshair at
    /// <paramref name="markerUv"/>; the marker uniforms are written on every call so the flag never
    /// leaks onto the other panels (they all share this program).
    /// </summary>
    private void DrawPanel(Texture tex, int x, int y, int w, int h, bool showMarker, Vector2 markerUv)
    {
        int vw = Math.Max(1, w), vh = Math.Max(1, h);
        GL.Viewport(x, y, vw, vh);
        _display.Use();
        tex.Bind(0);
        _display.SetInt("srcTex", 0);
        _display.SetInt("showMarker", showMarker ? 1 : 0);
        _display.SetVec2("markerUv", markerUv);
        _display.SetVec2("panelPx", new Vector2(vw, vh));
        _quad.Draw();
    }

    /// <summary>Copy the offscreen FBO to the default framebuffer (the window). Call before SwapBuffers.</summary>
    public void BlitToDefault(int targetWidth, int targetHeight)
    {
        GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _fbo.Handle);
        GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, 0);
        GL.BlitFramebuffer(
            0, 0, _width, _height,
            0, 0, targetWidth, targetHeight,
            ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    /// <summary>
    /// Read the offscreen FBO color attachment back as tightly packed BGRA bytes, bottom-up
    /// (the natural GL.ReadPixels layout). Pair with <see cref="ScreenshotWriter.Save"/>.
    /// </summary>
    public byte[] ReadPixels()
    {
        var pixels = new byte[_width * _height * 4];
        ReadPixels(pixels);
        return pixels;
    }

    /// <summary>
    /// Read the FBO into a caller-owned buffer of at least Width*Height*4 bytes (BGRA, bottom-up), so
    /// long frame sequences can recycle buffers instead of allocating ~33 MB per 4K frame.
    /// </summary>
    public void ReadPixels(byte[] pixels)
    {
        if (pixels.Length < _width * _height * 4)
            throw new ArgumentException("Pixel buffer too small for the current size.", nameof(pixels));
        _fbo.Bind();
        GL.ReadBuffer(ReadBufferMode.ColorAttachment0);
        GL.PixelStore(PixelStoreParameter.PackAlignment, 1);
        GL.ReadPixels(0, 0, _width, _height, PixelFormat.Bgra, PixelType.UnsignedByte, pixels);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    public void Dispose()
    {
        _seeds?.Dispose();
        _config?.Dispose();
        _quad?.Dispose();
        _fbo?.Dispose();
        _scatterTex?.Dispose();
        _accumTex?.Dispose();
        _fractalTex?.Dispose();
        _coeffTex?.Dispose();
        _display?.Dispose();
        _escape?.Dispose();
        _coeffProgram?.Dispose();
        _resolve?.Dispose();
        _solve?.Dispose();
    }
}
