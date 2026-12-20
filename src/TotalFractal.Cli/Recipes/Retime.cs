using System.Text.Json;

namespace TotalFractal.Cli.Recipes;

/// <summary>Changing a take's length while keeping what it shows, and making it independent of its folder.</summary>
public static class Retime
{
    /// <summary>
    /// A copy of the take stretched (or squeezed) to <paramref name="duration"/> seconds: it shows the same
    /// journey at a different pace. Every time in it scales by duration / take duration (key times and holds,
    /// eases, curve keys of every animated number and palette, the tour's cross-dissolves, camera smoothing),
    /// and every speed divides by it. Curves, loops and morphs span the take anyway. Walk and tour jitter
    /// (per frame) shrinks with the square root, so a walk turns as often per distance as before. The take's
    /// own fades are dropped: a reel does its own transitions.
    /// </summary>
    public static TakeRecipe Stretch(TakeRecipe take, double duration, double fps, string aspect)
    {
        if (!(take.Duration > 0))
            throw new CliException("take duration must be positive.");
        TakeRecipe r = Clone(take);
        double old = take.Duration, f = duration / old;
        // Points in time map as t / old * duration rather than t * f: a key at the old end then lands exactly
        // on the new end (t * f can overshoot it by a rounding error, and keys past the end are rejected).
        Func<double, double> at = t => t / old * duration;
        r.Duration = duration;
        r.Fps = fps;
        r.Aspect = aspect;

        MotionSpec m = r.Motion;
        foreach (KeySpec k in m.Keys ?? new List<KeySpec>())
        {
            k.T = k.T is double t ? at(t) : null;
            k.Hold *= f;
        }
        bool walks = m.Type is "walk" or "tour";
        if (m.Type == "keyframes")
            m.EaseTime = (m.EaseTime ?? 1) * f;
        if (walks)
        {
            m.Speed = Rate(m.Speed ?? 0.15, f, at);
            m.Jitter = (m.Jitter ?? 0.08) / Math.Sqrt(f);
        }
        if (m.Type == "tour")
            m.Xfade = (m.Xfade ?? 1) * f;
        m.Blend = Times(m.Blend, at);
        m.Radius = Times(m.Radius, at);
        m.Angle = Times(m.Angle, at);

        CameraSpec c = r.Camera;
        c.Smooth *= f;
        c.Zoom = Times(c.Zoom, at)!;
        foreach (CameraKey k in c.Keys ?? new List<CameraKey>())
            k.T = at(k.T);

        LookSpec l = r.Look;
        if (l.Palette is { IsConstant: false } p)
            l.Palette = new PaletteSpec { T = p.T.Select(at).ToArray(), Names = p.Names, Ease = p.Ease };
        l.ColorScale = Times(l.ColorScale, at);
        l.Gamma = Times(l.Gamma, at);
        l.Knee = Times(l.Knee, at);
        l.ExposureScale = Times(l.ExposureScale, at);
        r.Render.MaxIter = Times(r.Render.MaxIter, at);
        if (r.Plane != null)
            r.Plane.Turn = Times(r.Plane.Turn, at);
        if (r.Ghost != null)
        {
            r.Ghost.Escape = Times(r.Ghost.Escape, at);
            r.Ghost.Push = Times(r.Ghost.Push, at);
        }
        r.Post.FadeIn = 0;
        r.Post.FadeOut = 0;
        return r;
    }

    /// <summary>Rewrites file references (motion.candidates, "file.csv#id" keys) relative to <paramref name="dir"/> as absolute paths, so the recipe works from any folder.</summary>
    public static void AbsolutePaths(TakeRecipe r, string dir)
    {
        MotionSpec m = r.Motion;
        if (m.Candidates is { } cand)
            m.Candidates = string.Join(",", cand.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(f => Absolute(f, dir)));
        foreach (KeySpec? k in (m.Keys ?? new List<KeySpec>()).Append(m.Start).Append(m.Base))
            if (k?.Ref is { } s && s.LastIndexOf('#') is var hash and >= 0)
                k.Ref = Absolute(s[..hash].Trim(), dir) + s[hash..];
    }

    private static string Absolute(string file, string dir) => Path.IsPathRooted(file) ? file : Path.GetFullPath(Path.Combine(dir, file));

    private static TakeRecipe Clone(TakeRecipe r)
        => JsonSerializer.Deserialize<TakeRecipe>(JsonSerializer.Serialize(r, RecipeFile.Json), RecipeFile.Json)!;

    /// <summary>A curve with its key times moved by <paramref name="at"/> (a constant stays as it is).</summary>
    private static ValueCurve? Times(ValueCurve? v, Func<double, double> at)
        => v is null || v.IsConstant ? v : new ValueCurve { T = v.T.Select(at).ToArray(), V = v.V, Ease = v.Ease };

    /// <summary>A rate (per second) for a take f times as long: key times move by <paramref name="at"/>, values divide by f.</summary>
    private static ValueCurve Rate(ValueCurve v, double f, Func<double, double> at)
        => v.IsConstant ? ValueCurve.Constant(v.V[0] / f) : new ValueCurve { T = v.T.Select(at).ToArray(), V = v.V.Select(x => x / f).ToArray(), Ease = v.Ease };
}
