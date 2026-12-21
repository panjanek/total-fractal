using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace TotalFractal.Cli.Recipes;

/// <summary>
/// A take recipe (*.take.json): everything that defines one camera take, written by hand (or by
/// 'path --save-recipe'). What it asks for only, never per-frame data: 'tfractal bake' turns it into a
/// bake file (the per-frame path), and 'tfractal take' bakes when needed and renders with a quality
/// profile. Times are in seconds and speeds per second, so fps and duration can change without changing
/// the look; views are centre + half-height, so nothing depends on the output resolution.
/// </summary>
[Description("tfractal take recipe: one camera take (mode, motion, camera, look). Times in seconds.")]
public sealed class TakeRecipe
{
    [JsonPropertyName("$schema")]
    [Description("Optional path or URL of the JSON schema, for editor completion ('tfractal recipe schema').")]
    public string? SchemaRef { get; set; }

    [Description("Recipe format version. Currently 1.")]
    public int Version { get; set; } = 1;

    [Description("Optional label, printed in logs.")]
    public string? Name { get; set; }

    [Description("Optional free text.")]
    public string? Description { get; set; }

    [Description("How each frame is drawn: 'escape' (escape-time view of the map, Julia-like), 'orbits' (point cloud of many orbits, strange attractors), 'slice' (a plane of maps through the frame's coefficients: escape time outside, stability inside, like the Mandelbrot set), 'lyapunov' (the same plane coloured by the Lyapunov exponent: chaotic, stable or escaping), 'ghost' (a strange attractor pushed just past its crisis: the density of orbits that linger on its ghost before they escape) or 'basins' (every start point coloured by the attractor its orbit settles on: attracting cycles, the strange attractor, or escape).")]
    [SchemaEnum("escape", "orbits", "slice", "lyapunov", "ghost", "basins")] // the registered view modes (Modes.ViewModes)
    public string Mode { get; set; } = "";

    [Description("The family of maps the take moves through: 'quadratic' (12 coefficients a1..a12) or 'cubic' (20: a13..a20 add the x^3, x^2 y, x y^2, y^3 terms of x' and y'). Quadratic keys and presets in a cubic take become cubic maps with those terms 0, so a cubic take can start from the quadratic library and grow cubic terms. Default: the family of the keys.")]
    [SchemaEnum("quadratic", "cubic")]
    public string? Family { get; set; }

    [Description("Length of the take in seconds.")]
    public double Duration { get; set; } = 30;

    [Description("Frames per second of the bake and the video.")]
    public double Fps { get; set; } = 30;

    [Description("Aspect ratio the camera frames for: \"16:9\" or a number such as 1.7778. Profiles derive the height from it.")]
    [JsonConverter(typeof(NumberOrStringConverter))]
    public string Aspect { get; set; } = "16:9";

    [Description("Motion seed: waypoint search (escape keyframes) or random walks (walk and tour, in every mode that has them). The orbit sampling seed is render.rngSeed.")]
    public int Seed { get; set; } = 1;

    [Description("How the coefficients move.")]
    public MotionSpec Motion { get; set; } = new();

    [Description("How the camera moves. Default: auto-framing, smoothed.")]
    public CameraSpec Camera { get; set; } = new();

    [Description("Colours and tone. Changing these never re-bakes.")]
    public LookSpec Look { get; set; } = new();

    [Description("Mode settings that are not quality: iteration limits (escape, slice, lyapunov, basins, ghost), orbit sampling (orbits, ghost). Resolution, supersampling and points per pixel come from the profile.")]
    public RenderSpec Render { get; set; } = new();

    [Description("slice and lyapunov: the plane of maps each frame shows. Default: coefficients a1 and a7 through the frame's map.")]
    public PlaneSpec? Plane { get; set; }

    [Description("ghost: how each frame's attractor is pushed past its crisis. Default: the nearest crisis along +-a1 or +-a7, at a median escape of 300 steps.")]
    public GhostSpec? Ghost { get; set; }

    [Description("Post-processing applied while rendering.")]
    public PostSpec Post { get; set; } = new();
}

[Description("How the coefficients move. Fields not used by the chosen type are rejected.")]
public sealed class MotionSpec
{
    [Description("escape: 'keyframes' (spline through keys), 'curve' (a shape traced in two coefficients, e.g. Julia c along the Mandelbrot cardioid), 'static' or 'morph' (z^2 + c turning into z^3 + c with a fixed point of one multiplier, so the Julia set keeps its shape; also slice and lyapunov). orbits: 'walk' (random walk around one attractor), 'loop' (seamless circle), 'tour' (one walk per key joined by cross-dissolves), 'curve' or 'static'. ghost: the orbit types. slice, lyapunov: 'keyframes', the orbit types and 'morph'. basins: 'keyframes' and the orbit types.")]
    [SchemaEnum("keyframes", "curve", "static", "walk", "loop", "tour", "morph")]
    public string Type { get; set; } = "";

    [Description("Candidate file(s) for bare key IDs (comma-separated; candidates.csv or attractors.csv, relative to the recipe).")]
    public string? Candidates { get; set; }

    [Description("keyframes, tour: the keys in order. A key is \"file.csv#id\", a bare id (with candidates), a preset (\"z2\"), 12 (quadratic) or 20 (cubic) comma-separated numbers, or an object {id, ref, coeffs, t, view}. All keys of a take are maps of one family.")]
    public List<KeySpec>? Keys { get; set; }

    [Description("static, walk, loop: the single key (same forms as keys).")]
    public KeySpec? Start { get; set; }

    [Description("keyframes: close the spline back to the first key (seamless loop). Default false.")]
    public bool? Closed { get; set; }

    [Description("keyframes: spline through the keys. Default catmull-rom, alpha 0.5.")]
    public SplineSpec? Spline { get; set; }

    [Description("keyframes: share of visual change (vs. coefficient distance) that sets the speed, 0..1. Default 0.75.")]
    public double? Pace { get; set; }

    [Description("keyframes: score below which a stretch counts as dead and gets waypoint repair. Default 0.2.")]
    public double? Dead { get; set; }

    [Description("keyframes: maximum waypoint-repair passes, 0 = plain spline. Default 6.")]
    public int? RepairPasses { get; set; }

    [Description("escape: iteration limit of the scoring/auto-framing renders. Default 2000.")]
    public int? ScoreMaxIter { get; set; }

    [Description("walk, tour: speed in coefficient units per second, constant or a curve (0 = stand still). Default 0.15.")]
    public ValueCurve? Speed { get; set; }

    [Description("walk, tour: random change of direction per frame. Default 0.08.")]
    public double? Jitter { get; set; }

    [Description("walk, loop, tour: minimum frame fill of every frame. Default: half the start's, at least 0.08.")]
    public double? MinFill { get; set; }

    [Description("walk, loop, tour: minimum Lyapunov exponent of every frame. Default: half the start's, at most 0.05.")]
    public double? MinLyapunov { get; set; }

    [Description("loop: random planes tried for the circle. Default 12.")]
    public int? Planes { get; set; }

    [Description("loop: share of the largest usable radius. Default 0.9.")]
    public double? Scale { get; set; }

    [Description("tour: cross-dissolve between attractors, seconds. Default 1.")]
    public double? Xfade { get; set; }

    [Description("keyframes: default ease at every key: 'none' (constant visual speed through it), 'in' (slow arrival), 'out' (slow departure) or 'inout'. Keys with a hold default to 'inout'.")]
    [SchemaEnum("none", "in", "out", "inout")]
    public string? Ease { get; set; }

    [Description("keyframes: seconds an eased key takes to slow down to (or speed up from) a stop. Default 1; shortened where a stretch is too short.")]
    public double? EaseTime { get; set; }

    [Description("Coefficients that keys given only by 'set' start from, and the fixed coefficients of a curve (escape curve default: \"z2\"). Same forms as a key.")]
    public KeySpec? Base { get; set; }

    [Description("Only these coefficients move, e.g. [\"a1\", \"a7\"]: walk/loop/tour directions and keyframe waypoints stay in them. curve: the two coefficients the shape is drawn in (default a1, a7 = the c of z^2 + c).")]
    [SchemaEnum("a1", "a2", "a3", "a4", "a5", "a6", "a7", "a8", "a9", "a10", "a11", "a12",
                "a13", "a14", "a15", "a16", "a17", "a18", "a19", "a20")]
    public List<string>? Dims { get; set; }

    [Description("curve: the shape traced over the take.")]
    public ShapeSpec? Shape { get; set; }

    [Description("morph: the degree blend b of f(z) = (1 - b) z^2 + b z^3 + c, 0 = z^2 + c, 1 = z^3 + c; between, cubic maps with two critical points. A number or a curve, e.g. {\"keys\": [[0, 1], [10, 0]]} for the way back. Default: 0 to 1 over the take, eased.")]
    public ValueCurve? Blend { get; set; }

    [Description("morph: modulus of the multiplier f'(z*) of the fixed point z* that c is chosen to keep, 0..1: below 1 the fixed point attracts and the Julia set stays connected around its basin; near 1 the set is most intricate. A number or a curve. Default 0.97.")]
    public ValueCurve? Radius { get; set; }

    [Description("morph: angle of that multiplier in degrees: 0 is the cusp of the Mandelbrot set's cardioid, 180 its neck; p/q of a turn is where the p/q bulb attaches, and the Julia set grows q arms. A number or a curve (a turning angle travels along the cardioid while the degree changes). Default 90.")]
    public ValueCurve? Angle { get; set; }

    public static readonly string[] KeyEases = { "none", "in", "out", "inout" };
}

[Description("A shape in two coefficients (motion.dims), traced once per take (times 'turns').")]
public sealed class ShapeSpec
{
    [Description("'cardioid': the boundary of the Mandelbrot set's main cardioid (c = e^it/2 - e^2it/4) times scale - with dims a1, a7 and base z2 every frame is a Julia set of a c near the boundary. 'circle': center + radius.")]
    [SchemaEnum("cardioid", "circle")]
    public string Type { get; set; } = "cardioid";

    [Description("cardioid: scale about the origin; < 1 inside the Mandelbrot set (connected Julia sets), > 1 outside (dust). Default 0.98.")]
    public double? Scale { get; set; }

    [Description("circle: centre [u, v] in the two coefficients. Default: the base's values.")]
    public double[]? Center { get; set; }

    [Description("circle: radius in coefficient units.")]
    public double? Radius { get; set; }

    [Description("Times around (1 = once; whole numbers make a seamless loop). Negative goes the other way.")]
    public double Turns { get; set; } = 1;

    [Description("Start angle in degrees (cardioid: 0 = the cusp at c = 1/4, 180 = c = -3/4).")]
    public double Start { get; set; }

    [Description("escape: points the spline passes through (pacing by visual change works between them). Default 48.")]
    public int? Samples { get; set; }
}

[Description("Spline through keyframes.")]
public sealed class SplineSpec
{
    [Description("'catmull-rom' (smooth, passes through every key) or 'linear' (straight segments).")]
    [SchemaEnum("catmull-rom", "linear")]
    public string Type { get; set; } = "catmull-rom";

    [Description("catmull-rom knot exponent: 0 uniform, 0.5 centripetal (no overshoot or self-loops), 1 chordal.")]
    public double Alpha { get; set; } = 0.5;
}

/// <summary>A keyframe: where its coefficients come from, plus an optional pinned time and camera view.</summary>
[JsonConverter(typeof(KeySpecConverter))]
[Description("A key: a string (\"file.csv#id\", bare id, preset or 12 or 20 numbers) or an object.")]
public sealed class KeySpec
{
    [Description("Label for logs and the bake (default: the candidate id).")]
    public string? Id { get; set; }

    [Description("\"file.csv#id\", a bare id (with motion.candidates), a preset (\"z2\", \"identity\") or 12 (quadratic) or 20 (cubic) comma-separated numbers.")]
    public string? Ref { get; set; }

    [Description("The coefficients a1..a12 of a quadratic map, or a1..a20 of a cubic one (instead of ref).")]
    public double[]? Coeffs { get; set; }

    [Description("Pinned time in seconds (keyframes: when the key is reached; tour: when its segment starts). Unpinned keys are paced automatically between pinned ones.")]
    public double? T { get; set; }

    [Description("Camera view when this key is reached (adds a camera key): \"auto\", [cx, cy, halfHeight], or {cx, cy, hh} / {rect: [x0, y0, x1, y1], fit}.")]
    public ViewSpec? View { get; set; }

    [Description("keyframes: seconds to stay at this key after reaching it (the camera holds its view too).")]
    public double? Hold { get; set; }

    [Description("keyframes: 'none', 'in' (slow arrival), 'out' (slow departure) or 'inout'. Default motion.ease, or 'inout' with a hold.")]
    [SchemaEnum("none", "in", "out", "inout")]
    public string? Ease { get; set; }

    [Description("Coefficient overrides, e.g. {\"a1\": -0.75, \"a7\": 0.1}: applied on top of ref/coeffs, or on motion.base when the key has neither.")]
    public Dictionary<string, double>? Set { get; set; }
}

/// <summary>A camera view: "auto", [cx, cy, halfHeight], {cx, cy, hh} or {rect: [x0, y0, x1, y1], fit: contain|cover}.</summary>
[JsonConverter(typeof(ViewSpecConverter))]
public sealed class ViewSpec
{
    public bool Auto { get; set; }
    public double? Cx { get; set; }
    public double? Cy { get; set; }
    public double? Hh { get; set; }
    public double[]? Rect { get; set; }
    public string? Fit { get; set; }

    public static ViewSpec Of(double cx, double cy, double hh) => new() { Cx = cx, Cy = cy, Hh = hh };
}

[Description("Camera. auto: per-frame auto-framing, smoothed. keys: views at given times (\"auto\" keys follow the auto camera). fixed: one view.")]
public sealed class CameraSpec
{
    [Description("'auto' (default), 'keys' or 'fixed'. Views on keyframes add camera keys in any type; with 'auto', keys without a view follow the auto camera.")]
    [SchemaEnum("auto", "keys", "fixed")]
    public string Type { get; set; } = "auto";

    [Description("Smoothing of the auto camera (Gaussian sigma), seconds. Default 0.5.")]
    public double Smooth { get; set; } = 0.5;

    [Description("Zoom of the auto camera: 1 = auto-framed, 1.5 = 1.5x closer. A number or a curve.")]
    public ValueCurve Zoom { get; set; } = 1.0;

    [Description("keys: camera keys in time order.")]
    public List<CameraKey>? Keys { get; set; }

    [Description("fixed: the view.")]
    public ViewSpec? View { get; set; }

    [Description("Between two keys: 'smooth' (eased: stops at each key), 'linear', or 'zoom' (van Wijk-Nuij pan-and-zoom path between explicit views, eased).")]
    [SchemaEnum("smooth", "linear", "zoom")]
    public string Interp { get; set; } = "smooth";
}

[Description("A camera key: a time and a view.")]
public sealed class CameraKey
{
    [Description("Time in seconds.")]
    public double T { get; set; }

    [Description("\"auto\", [cx, cy, halfHeight], {cx, cy, hh} or {rect: [x0, y0, x1, y1], fit}.")]
    public ViewSpec View { get; set; } = new() { Auto = true };
}

[Description("Colours and tone (render-time only).")]
public sealed class LookSpec
{
    [Description("Colour map: magma (escape and slice default), inferno, ice (orbits, ghost and lyapunov default), ember, neon (basins default: the strange attractor's basin), ink, viridis, gradient, monochrome, classic, spectral (orbits colorBy speed/stretch default). Or {\"keys\": [[t, \"name\"], ...]}: cross-fades between keys with different maps.")]
    [SchemaEnum("magma", "inferno", "ice", "ember", "neon", "ink", "viridis", "gradient", "monochrome", "classic", "spectral")]
    public PaletteSpec? Palette { get; set; }

    [Description("escape and slice: how fast the colour ramp reaches its near-set end (default 0.12). lyapunov: the exponent at which chaotic colours saturate; the stable side saturates at minus twice it (default 0.5). basins: how fast a basin's shade fades with the steps its orbits take to settle (default 0.035; the strange attractor's basin fades three times as fast). A number or a curve.")]
    public ValueCurve? ColorScale { get; set; }

    [Description("orbits, ghost: gamma of the tone map. Default 1. A number or a curve.")]
    public ValueCurve? Gamma { get; set; }

    [Description("orbits, ghost: log tone-map knee. Default 0.6. A number or a curve.")]
    public ValueCurve? Knee { get; set; }

    [Description("orbits, ghost: multiplies the baked exposure (> 1 darker, < 1 brighter). Default 1. A number or a curve.")]
    public ValueCurve? ExposureScale { get; set; }

    [Description("slice: palette of the set's interior, shaded by stability (default ice). lyapunov: palette of the stable side, brightest at the edge of chaos (default inferno). 'none': black.")]
    [SchemaEnum("none", "magma", "inferno", "ice", "ember", "neon", "ink", "viridis", "gradient", "monochrome", "classic", "spectral")]
    public string? InsidePalette { get; set; }

    [Description("basins: palettes of the cycles' basins, one per colour slot in the order cycles appear (the largest basin first); slots past the end of the list reuse it. Default [\"ember\", \"ice\", \"viridis\", \"inferno\"].")]
    [SchemaEnum("magma", "inferno", "ice", "ember", "neon", "ink", "viridis", "gradient", "monochrome", "classic", "spectral")]
    public List<string>? CyclePalettes { get; set; }

    [Description("basins: palette of start points that escape, as a dim ramp (default magma); 'none': black.")]
    [SchemaEnum("none", "magma", "inferno", "ice", "ember", "neon", "ink", "viridis", "gradient", "monochrome", "classic", "spectral")]
    public string? EscapePalette { get; set; }

    [Description("basins: how far an attracting cycle of period p splits its basin into p shades, by the cycle point an orbit lands on (0 = not at all, 1 = strongest). The first split (e.g. mod 2) takes half of it, each finer one half of the rest; splits fade in as the cycle's points part. Default 0.7.")]
    public double? PhaseShade { get; set; }

    [Description("slice with plane.critical 'both': palettes of the copies of the set that belong to the first and the second critical point. Default [\"ember\", \"viridis\"].")]
    [SchemaEnum("magma", "inferno", "ice", "ember", "neon", "ink", "viridis", "gradient", "monochrome", "classic", "spectral")]
    public List<string>? CopyPalettes { get; set; }

    [Description("slice and lyapunov: draw a cross where the frame's own coefficients sit in the plane (the centre, unless the camera is fixed). Default false.")]
    public bool? Marker { get; set; }

    [Description("lyapunov: how the stable and chaotic sides meet at exponent 0, where many maps (orbits on invariant circles, long mode-locked cycles) have an exponent of about 0 whose measured sign is noise. 'glow' (default): the chaotic side starts from the stable side's edge colour, so the edge of chaos is a smooth bright band. 'split': the palettes meet with a jump, which paints that sign as speckle, or at low maxIter as stripes that change with it. 'dark': both sides fade to black at 0 (the classic Lyapunov-fractal look; superstable lines brightest). escape: 'sharp' (default) or 'soft': escaping points within a pixel of the set (by a distance estimate) blend up to half way to the interior colour, so islands smaller than a pixel stop flickering in zooms (the dust they make gets a little darker; about 1.5x the render time).")]
    [SchemaEnum("glow", "split", "dark", "sharp", "soft")]
    public string? Edge { get; set; }

    [Description("orbits: what sets the colour. 'density' (default): the palette at the brightness. 'speed' (step length), 'direction' (step direction) or 'stretch' (local expansion): the palette at the mean of that attribute over the points in each pixel, with the density as brightness. Speed and stretch are equalised over the whole take. Palette defaults: spectral for speed and stretch, classic (a hue wheel) for direction. ghost: 'density' or 'direction'.")]
    [SchemaEnum("density", "speed", "direction", "stretch")]
    public string? ColorBy { get; set; }
}

[Description("Mode settings that are not quality.")]
public sealed class RenderSpec
{
    [Description("escape, slice, lyapunov: iteration limit (defaults 5000, 4000, 4000; lyapunov averages the exponent over the last two thirds). In slice and lyapunov a low limit speckles edges: maps whose orbit lingers before it escapes, or before it settles on a cycle, are cut off and drawn as bounded or chaotic. A number or a curve (rounded). ghost: the longest orbit followed (default 3000; a number); orbits still bounded then are drawn to there. basins: steps an orbit may take to settle (default 1000; a number or a curve).")]
    public ValueCurve? MaxIter { get; set; }

    [Description("ghost: orbits that escape in fewer steps are not drawn (they only add haze). Default 20. Affects the bake (exposure).")]
    public int? MinEscape { get; set; }

    [Description("orbits: unplotted steps per seed. Default 60. Affects the bake (exposure).")]
    public int? Transient { get; set; }

    [Description("orbits: plotted steps per seed. Default 100. Affects the bake (exposure).")]
    public int? Plotted { get; set; }

    [Description("orbits, ghost: sampling seed (grain pattern). Default 12345. Affects the bake (exposure).")]
    public uint? RngSeed { get; set; }

    [Description("orbits: 'hide' drops seeds caught by an attracting cycle (default), 'show' keeps them as bright dots.")]
    [SchemaEnum("hide", "show")]
    public string? Cycles { get; set; }
}

[Description("The plane of maps a slice or lyapunov frame shows: pixel (u, v) is the frame's map with its coordinates along the plane set to u and v. For a plane of two coefficients, u and v are those coefficients' values, so camera views are in coefficient units.")]
public sealed class PlaneSpec
{
    [Description("The two coefficients the plane spans (u, v). Default [\"a1\", \"a7\"]: for z2 the c-plane of z^2 + c (the Mandelbrot set).")]
    public List<string>? Axes { get; set; }

    [Description("Directions the plane turns towards as 'turn' goes from 0 to 90 degrees: two other coefficients, e.g. [\"a4\", \"a10\"], or \"random\" (a random plane at right angles, from the recipe seed).")]
    [JsonConverter(typeof(StringOrListConverter))]
    public List<string>? Toward { get; set; }

    [Description("Degrees turned from the axes towards 'toward'. Default 0. A number or a curve, e.g. {\"keys\": [[0, 0], [8, 90]]}.")]
    public ValueCurve? Turn { get; set; }

    [Description("Half-height of the auto camera, in coefficient units. Default 1.2 (slice) or 0.3 (lyapunov). camera.zoom scales it.")]
    public double? Span { get; set; }

    [Description("Start point [x, y] of every map's orbit. Default: each map's critical point (z = 0 for z^2 + c, as in the Mandelbrot set; the centre of the det J = 0 conic for quadratic maps; for cubic maps the most critical stationary point of det J found by Newton's method from that centre, the origin and a ring around it: z = 0 for z^3 + c, +-sqrt(-A/3) for z^3 + Az + B).")]
    public double[]? Start { get; set; }

    [Description("slice of cubic maps: 'both' follows both critical points. Where both orbits stay bounded, the inside palette; where only one does, that point's copy of the set in its own palette (look.copyPalettes), shaded by the other orbit's escape; where both escape, the palette. 'one' (default): the first critical point only. Not with start.")]
    [SchemaEnum("one", "both")]
    public string? Critical { get; set; }
}

[Description("How a ghost take pushes each frame's attractor past its crisis (the point where it stops being an attractor). Just past it, orbits still trace the attractor's shape for a long while before they escape.")]
public sealed class GhostSpec
{
    [Description("Direction of the push: a coefficient with a sign, e.g. \"-a1\" or \"a7\", or \"auto\" (default): whichever of +-a1 and +-a7 reaches a crisis soonest, at the first frame (in a tour, at each key's first frame).")]
    [SchemaPattern("^(auto|[+-]?a([1-9]|1[0-2]))$")]
    public string? Along { get; set; }

    [Description("Median escape time (steps) to push each frame to, for orbits started over the attractor. Default 300: lower is further past the crisis (fainter, more escape trails), higher is closer (more like the attractor); up to 5000. A number or a curve; a falling curve shows the attractor dying.")]
    public ValueCurve? Escape { get; set; }

    [Description("A fixed push instead (coefficient units along 'along'; 0 = the attractor itself). A number or a curve. Overrides 'escape'.")]
    public ValueCurve? Push { get; set; }
}

[Description("Post-processing.")]
public sealed class PostSpec
{
    [Description("Cross-dissolve over flashes (bifurcations, orbits escaping for a frame), seconds; 0 = off. Default 0.5.")]
    public double Dissolve { get; set; } = 0.5;

    [Description("Fade in from black over this many seconds at the start. Default 0.")]
    public double FadeIn { get; set; }

    [Description("Fade out to black over this many seconds at the end. Default 0.")]
    public double FadeOut { get; set; }
}

/// <summary>Allowed string values, for the generated JSON schema.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SchemaEnumAttribute(params string[] values) : Attribute
{
    public string[] Values { get; } = values;
}

/// <summary>A regular expression strings must match, for the generated JSON schema.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SchemaPatternAttribute(string pattern) : Attribute
{
    public string Pattern { get; } = pattern;
}

/// <summary>Reading, writing and file naming of take recipes.</summary>
public static class RecipeFile
{
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static TakeRecipe Load(string path)
    {
        if (!File.Exists(path))
            throw new CliException($"Recipe not found: {path}");
        try
        {
            return JsonSerializer.Deserialize<TakeRecipe>(File.ReadAllText(path), Json)
                   ?? throw new CliException($"{path}: empty recipe.");
        }
        catch (JsonException e)
        {
            throw new CliException($"{path}: {Explain(e)}");
        }
    }

    /// <summary>JSON errors in recipe terms: "unknown property 'lok' at $.lok" instead of .NET type names.</summary>
    public static string Explain(JsonException e)
    {
        Match m = Regex.Match(e.Message, "The JSON property '([^']*)' could not be mapped");
        if (m.Success)
            return $"unknown property '{m.Groups[1].Value}'{(e.Path is { Length: > 0 } p ? $" at {p}" : "")} - check the spelling ('tfractal recipe schema' gives editors the full list).";
        return e.Path is { Length: > 0 } at && !e.Message.Contains("Path:") ? $"{e.Message} (at {at})" : e.Message;
    }

    public static void Save(TakeRecipe r, string path)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, CompactNumberArrays(JsonSerializer.Serialize(r, Json)) + Environment.NewLine);
    }

    /// <summary>Puts arrays of plain numbers on one line (coefficients, views) - WriteIndented puts every element on its own.</summary>
    public static string CompactNumberArrays(string json)
        => Regex.Replace(json, @"\[\s*(-?[0-9][0-9.eE+\-]*(?:\s*,\s*-?[0-9][0-9.eE+\-]*)*)\s*\]",
            m => "[" + Regex.Replace(m.Groups[1].Value, @"\s*,\s*", ", ") + "]");

    /// <summary>"dir/x.take.json" -> "dir/x" (the stem other outputs are named after).</summary>
    public static string Stem(string recipePath)
    {
        string full = Path.GetFullPath(recipePath);
        string name = Path.GetFileName(full);
        foreach (string ext in new[] { ".take.json", ".json" })
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                name = name[..^ext.Length];
                break;
            }
        return Path.Combine(Path.GetDirectoryName(full) ?? ".", name);
    }

    public static string DefaultBakePath(string recipePath) => Stem(recipePath) + ".bake.json";

    public static float ParseAspect(string s, string what = "aspect")
    {
        string[] p = s.Split(':');
        if (p.Length == 2 &&
            float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float w) &&
            float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float h) && w > 0 && h > 0)
            return w / h;
        if (p.Length == 1 && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float r) && r > 0)
            return r;
        throw new CliException($"{what} expects an aspect ratio like 16:9, got '{s}'.");
    }
}

/// <summary>Accepts a JSON number or string and keeps it as a string ("16:9" or "1.7778").</summary>
public sealed class NumberOrStringConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString()!,
            JsonTokenType.Number => reader.GetDouble().ToString("R", CultureInfo.InvariantCulture),
            _ => throw new JsonException("expected a number or a string such as \"16:9\""),
        };

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}

/// <summary>Accepts a JSON string ("random") or an array of strings, as a list.</summary>
public sealed class StringOrListConverter : JsonConverter<List<string>>
{
    public override List<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return new List<string> { reader.GetString()! };
        return JsonSerializer.Deserialize<List<string>>(ref reader) ?? throw new JsonException("expected a string or a list of strings");
    }

    public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
    {
        if (value.Count == 1)
            writer.WriteStringValue(value[0]);
        else
            JsonSerializer.Serialize(writer, value);
    }
}

/// <summary>A key as a string (ref / preset / id / numbers) or as an object.</summary>
public sealed class KeySpecConverter : JsonConverter<KeySpec>
{
    private sealed class KeyObject
    {
        public string? Id { get; set; }
        public string? Ref { get; set; }
        public double[]? Coeffs { get; set; }
        public double? T { get; set; }
        public ViewSpec? View { get; set; }
        public double? Hold { get; set; }
        public string? Ease { get; set; }
        public Dictionary<string, double>? Set { get; set; }
    }

    public override KeySpec Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return new KeySpec { Ref = reader.GetString() };
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("a key is a string (\"file.csv#id\", id, preset or 12 or 20 numbers) or an object {id, ref, coeffs, t, view}");
        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        var k = new KeySpec();
        foreach (JsonProperty p in doc.RootElement.EnumerateObject())
            Field(p, "key", () =>
            {
                switch (p.Name)
                {
                    case "id": k.Id = p.Value.GetString(); break;
                    case "ref": k.Ref = p.Value.GetString(); break;
                    case "coeffs": k.Coeffs = p.Value.Deserialize<double[]>(options); break;
                    case "t": k.T = p.Value.GetDouble(); break;
                    case "view": k.View = p.Value.Deserialize<ViewSpec>(options); break;
                    case "hold": k.Hold = p.Value.GetDouble(); break;
                    case "ease": k.Ease = p.Value.GetString(); break;
                    case "set": k.Set = p.Value.Deserialize<Dictionary<string, double>>(options); break;
                    default: throw new JsonException($"unknown key property '{p.Name}' (a key object has id, ref, coeffs, set, t, hold, ease, view)");
                }
            });
        return k;
    }

    /// <summary>Read one property; a value of the wrong JSON type becomes a JsonException naming the property.</summary>
    internal static void Field(JsonProperty p, string what, Action read)
    {
        try
        {
            read();
        }
        catch (InvalidOperationException)
        {
            throw new JsonException($"{what} property '{p.Name}' has the wrong type ({p.Value.ValueKind})");
        }
        catch (FormatException)
        {
            throw new JsonException($"{what} property '{p.Name}' has the wrong type ({p.Value.ValueKind})");
        }
        catch (JsonException e) when (e.Path is null or "$")
        {
            // From a nested value (a key's view): rethrow so the serializer reports the outer location.
            throw new JsonException(e.Message.StartsWith("unknown ", StringComparison.Ordinal) ? e.Message : $"{what} property '{p.Name}': {e.Message}");
        }
    }

    public override void Write(Utf8JsonWriter writer, KeySpec value, JsonSerializerOptions options)
    {
        if (value.Ref != null && value.Id is null && value.Coeffs is null && value.T is null && value.View is null &&
            value.Hold is null && value.Ease is null && value.Set is null)
            writer.WriteStringValue(value.Ref);
        else
            JsonSerializer.Serialize(writer, new KeyObject
            {
                Id = value.Id, Ref = value.Ref, Coeffs = value.Coeffs, T = value.T, View = value.View,
                Hold = value.Hold, Ease = value.Ease, Set = value.Set,
            }, options);
    }
}

/// <summary>A view as "auto", [cx, cy, halfHeight] or an object {cx, cy, hh} / {rect, fit}.</summary>
public sealed class ViewSpecConverter : JsonConverter<ViewSpec>
{
    private sealed class ViewObject
    {
        public double? Cx { get; set; }
        public double? Cy { get; set; }
        public double? Hh { get; set; }
        public double[]? Rect { get; set; }
        public string? Fit { get; set; }
    }

    public override ViewSpec Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                string s = reader.GetString()!;
                if (!s.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    throw new JsonException($"a view string must be \"auto\" (got \"{s}\")");
                return new ViewSpec { Auto = true };
            case JsonTokenType.StartArray:
                double[] a = JsonSerializer.Deserialize<double[]>(ref reader, options)!;
                if (a.Length != 3)
                    throw new JsonException("a view array is [cx, cy, halfHeight]");
                return ViewSpec.Of(a[0], a[1], a[2]);
            case JsonTokenType.StartObject:
                using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
                {
                    var v = new ViewSpec();
                    foreach (JsonProperty p in doc.RootElement.EnumerateObject())
                        KeySpecConverter.Field(p, "view", () =>
                        {
                            switch (p.Name)
                            {
                                case "cx": v.Cx = p.Value.GetDouble(); break;
                                case "cy": v.Cy = p.Value.GetDouble(); break;
                                case "hh": v.Hh = p.Value.GetDouble(); break;
                                case "rect": v.Rect = p.Value.Deserialize<double[]>(options); break;
                                case "fit": v.Fit = p.Value.GetString(); break;
                                default: throw new JsonException($"unknown view property '{p.Name}' (a view object has cx, cy, hh or rect, fit)");
                            }
                        });
                    return v;
                }
            default:
                throw new JsonException("a view is \"auto\", [cx, cy, halfHeight] or {cx, cy, hh} / {rect: [x0, y0, x1, y1], fit}");
        }
    }

    public override void Write(Utf8JsonWriter writer, ViewSpec value, JsonSerializerOptions options)
    {
        if (value.Auto)
            writer.WriteStringValue("auto");
        else if (value.Rect is null && value.Fit is null && value.Cx.HasValue && value.Cy.HasValue && value.Hh.HasValue)
            JsonSerializer.Serialize(writer, new[] { value.Cx.Value, value.Cy.Value, value.Hh.Value }, options);
        else
            JsonSerializer.Serialize(writer, new ViewObject { Cx = value.Cx, Cy = value.Cy, Hh = value.Hh, Rect = value.Rect, Fit = value.Fit }, options);
    }
}
