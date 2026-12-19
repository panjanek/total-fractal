using TotalFractal.Cli.Paths;
using TotalFractal.Model;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Output;

/// <summary>Orbit (point-cloud) view helpers shared by render, frames, search and path.</summary>
public static class OrbitOutput
{
    /// <summary>
    /// A copy of <paramref name="s"/> with the orbit options given on the command line applied:
    /// --ppp (points per pixel) --transient --plotted --gamma --knee --rng --cycles hide|show
    /// --color-by density|speed|direction|stretch.
    /// </summary>
    public static OrbitSettings ReadOverrides(CliArgs a, OrbitSettings s)
    {
        var r = new OrbitSettings
        {
            PointsPerPixel = a.Float("ppp", s.PointsPerPixel),
            Transient = a.Int("transient", s.Transient),
            Plotted = a.Int("plotted", s.Plotted),
            Gamma = a.Float("gamma", s.Gamma),
            Knee = a.Float("knee", s.Knee),
            RngSeed = (uint)a.Int("rng", (int)s.RngSeed),
            HideCycles = a.Str("cycles", s.HideCycles ? "hide" : "show").ToLowerInvariant() switch
            {
                "hide" => true,
                "show" => false,
                var v => throw new CliException($"--cycles must be hide or show (got '{v}')."),
            },
            ColorBy = a.Str("color-by", s.ColorBy ?? "density").ToLowerInvariant() is var cb && Modes.OrbitsMode.ColorByNames.Contains(cb)
                ? cb == "density" ? null : cb
                : throw new CliException($"--color-by must be one of {string.Join(", ", Modes.OrbitsMode.ColorByNames)}."),
        };
        if (r.PointsPerPixel <= 0 || r.Transient < 0 || r.Plotted < 1 || r.Gamma <= 0 || r.Knee <= 0)
            throw new CliException("Orbit options need --ppp > 0, --transient >= 0, --plotted >= 1, --gamma > 0 and --knee > 0.");
        return r;
    }

    /// <summary>--seeds N: an explicit seed count instead of the --ppp budget.</summary>
    public static int? SeedsOverride(CliArgs a)
    {
        if (!a.Has("seeds"))
            return null;
        int n = a.Int("seeds", 0);
        return n >= 1 ? n : throw new CliException("--seeds must be positive.");
    }

    /// <summary>One line on what an orbit does, for console output.</summary>
    public static string Describe(AttractorStats s)
    {
        if (!s.Bounded)
            return "escapes to infinity";
        if (!s.Chaotic)
            return $"settles on a point or cycle (Lyapunov {s.Lyapunov:F3})";
        return $"chaotic attractor (Lyapunov {s.Lyapunov:F3}" + (s.Dimension > 0 ? $", dimension {s.Dimension:F2}" : "") + $", fill {s.Fill:F2})";
    }

    public static OrbitView View(float[] v) => new(v[0], v[1], v[2]);

    public static float[] ViewArray(OrbitView v) => new[] { (float)v.Cx, (float)v.Cy, (float)v.HalfHeight };

    public static QuadraticMap Map(double[] c) => QuadraticMap.FromArray(c.Select(v => (float)v).ToArray());

    /// <summary>
    /// Small renders of many states (contact sheets, path strips), each auto-exposed unless an exposure is
    /// given: 2M points at 320x180. Rows bottom-up, as <see cref="Search.ContactSheet.SaveBgra"/> expects.
    /// </summary>
    public static List<byte[]> Thumbnails(IReadOnlyList<(QuadraticMap map, OrbitView view, double exposure)> items,
                                          int w, int h, int colorMap, float gamma = 1f)
    {
        using var r = new OrbitDensityRenderer(w, h);
        var s = new OrbitSampling { Seeds = Math.Max(4000, (int)(35.0 * w * h / 100)), Transient = 100, Plotted = 100 };
        var result = new List<byte[]>(items.Count);
        foreach (var (map, view, exposure) in items)
        {
            var px = new byte[r.FrameBytes];
            r.Render(map, view, s, exposure, colorMap, gamma, OrbitDensityRenderer.DefaultKnee, px);
            result.Add(px);
        }
        return result;
    }
}
