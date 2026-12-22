using System.Numerics;

namespace TotalFractal.Cli.Sections;

/// <summary>A column of the event stream, optionally taken one or two returns later.</summary>
internal readonly record struct Column(string Key, int Offset, string Transform)
{
    public int LookAhead => Offset + (Key == "dt" ? 1 : 0);

    public static Column Parse(string token, int dimensions)
    {
        string key = token.Trim();
        int offset = 0;
        if (key.StartsWith("next.", StringComparison.Ordinal)) { key = key[5..]; offset = 1; }
        else if (key.StartsWith("next2.", StringComparison.Ordinal)) { key = key[6..]; offset = 2; }
        string transform = "";
        int dot = key.IndexOf('.');
        if (dot >= 0)
        {
            transform = key[..dot];
            key = key[(dot + 1)..];
            if (transform is not ("log" or "log1p" or "asinh" or "abs"))
                throw new CliException($"Unknown transform in '{token}'.");
        }
        if (key is not ("x" or "y" or "z" or "dx" or "dy" or "dz" or "speed" or "t" or "dt" or
            "along" or "across" or "rho" or "r" or "lx" or "ly" or "lz" or "azimuth" or "bearing" or
            "orbit" or "radius" or "vzRatio" or "inclination"))
            throw new CliException($"Unknown section coordinate '{token}'.");
        if (dimensions == 2 && key is ("z" or "dz" or "lx" or "ly" or "vzRatio"))
            throw new CliException($"'{token}' requires three dimensions.");
        return new(key, offset, transform);
    }

    public double Read(Hit[] data, int index, in Basis basis)
    {
        int i = index + Offset;
        ref readonly var e = ref data[i];
        double x = e.X - basis.Primary.X, y = e.Y - basis.Primary.Y;
        double v = Key switch
        {
            "x" => e.X,
            "y" => e.Y,
            "z" => e.Z,
            "dx" => e.U,
            "dy" => e.V,
            "dz" => e.W,
            "t" => e.Time,
            "dt" => data[i + 1].Time - e.Time,
            "orbit" => e.Orbit,
            "speed" => e.Speed,
            "along" => basis.Cos * e.X + basis.Sin * e.Y,
            "across" => basis.Cos * e.Y - basis.Sin * e.X,
            "rho" => Math.Sqrt(x * x + y * y),
            "r" => Math.Sqrt(x * x + y * y + e.Z * e.Z),
            "radius" => Math.Sqrt(e.X * e.X + e.Y * e.Y + e.Z * e.Z),
            "lx" => y * e.W - e.Z * e.V,
            "ly" => e.Z * e.U - x * e.W,
            "lz" => x * e.V - y * e.U,
            "azimuth" => Math.Atan2(y, x),
            "bearing" => Math.Atan2(e.V, e.U),
            "vzRatio" => e.W / e.Speed,
            "inclination" => Math.Atan2(e.W, Math.Sqrt(e.U * e.U + e.V * e.V)),
            _ => throw new InvalidOperationException()
        };
        return Transform switch
        {
            "log" => Math.Log(v),
            "log1p" => Math.Log(1 + v),
            "asinh" => Math.Asinh(v),
            "abs" => Math.Abs(v),
            _ => v
        };
    }
}

internal readonly record struct Basis(Vec Primary, double Cos, double Sin);

internal sealed class SectionPlot
{
    private readonly SectionRecipe recipe;
    private readonly Column[] axes;
    private readonly Column color;
    private readonly int lookAhead;
    private readonly Vector3[] ramp;
    private Vector3[]? accumulation;
    private DensityBuffer? density;
    private readonly float[] kernel = new float[4096];
    private readonly byte[] tone = new byte[8193];

    public SectionPlot(SectionRecipe r)
    {
        recipe = r;
        axes = r.Axes.Split(',').Select(s => Column.Parse(s, r.Dimensions)).ToArray();
        if (axes.Length is not (2 or 3)) throw new CliException("Give two or three comma-separated axes.");
        if (axes.Length == 2 && (r.Pitch != 0 || r.Rock != 0 || r.Yaw != 0 || r.To.ContainsKey("yaw") || r.To.ContainsKey("pitch")))
            throw new CliException("Pitch, rock and yaw need three axes. Use roll in two dimensions.");
        if (axes.Length != 3 && r.Flight != null)
            throw new CliException("Perspective flights require three plot coordinates.");
        if (r.NormalizeVelocity && (axes[0] != new Column("dx", 0, "") || axes[1] != new Column("dy", 0, "")))
            throw new CliException("Velocity normalization needs axes dx,dy.");
        color = Column.Parse(r.Color, r.Dimensions);
        lookAhead = Math.Max(axes.Max(a => a.LookAhead), r.Blend == "heat" ? 0 : color.LookAhead);
        ramp = r.Palette switch
        {
            "prism" => [new(.07f, .16f, .95f), new(.10f, .81f, 1), new(.48f, 1, .75f), new(1, .36f, .065f), new(1, .06f, .24f)],
            "lagoon" => [new(.12f, .16f, 1), new(.03f, .86f, 1), new(1, .76f, .24f), new(1, .16f, .06f)],
            "aqua" => [new(.16f, .08f, .72f), new(.05f, .48f, 1), new(.06f, 1, .84f), new(1, .85f, .39f)],
            "rose" => [new(.06f, .22f, .85f), new(.03f, .86f, 1), new(1, .71f, .18f), new(1, .17f, .48f)],
            "ice" => [new(.1f, .38f, 1), new(.12f, .96f, .91f), new(1, .44f, .17f)],
            "orchid" => [new(.05f, .8f, 1), new(.32f, .11f, 1), new(1, .09f, .48f), new(1, .63f, .2f)],
            "white" => [Vector3.One, Vector3.One],
            "ember" => [new(.12f,.09f,.56f), new(.38f,.25f,1), new(.91f,.28f,.61f), new(1,.63f,.19f), new(1,.98f,.79f)],
            _ => throw new CliException("Use prism, lagoon, aqua, rose, ice, orchid, white or ember.")
        };
        // Fine Gaussian core with a faint, broader halo. Add light before mapping to bytes.
        for (int i = 0; i < kernel.Length; i++)
            kernel[i] = (float)(.73 * Math.Exp(-i / 300.0) + .061 * Math.Exp(-i / 1050.0));
        for (int i = 0; i < tone.Length; i++) tone[i] = (byte)Math.Round(255 * (1 - Math.Exp(-i / 1024.0)));
    }

    public int Draw(IEnumerable<Exposure> samples, FrameState camera, int index, byte[] buffer)
    {
        if (recipe.Blend == "additive")
        {
            accumulation ??= new Vector3[recipe.Width * recipe.Height];
            Array.Clear(accumulation);
        }
        else
        {
            density ??= new DensityBuffer(recipe, ramp);
            density.Clear();
        }
        var eye = recipe.Flight?.At(index, recipe.Frames, ref camera);
        int count = 0;
        foreach (var sample in samples)
            count += Accumulate(sample, camera, eye);
        if (density != null) density.Finish(buffer, camera.Gain);
        else Finish(accumulation!, buffer);
        return count;
    }

    private int Accumulate(Exposure sample, FrameState camera, Perspective? eye)
    {
        var r = recipe;
        var pixels = accumulation;
        bool heat = r.Blend == "heat";
        int w = r.Width, h = r.Height;
        var (hits, field, f, weight) = sample;
        double size = Math.Max(.78, r.Size * h / 720);
        int radius = (int)Math.Ceiling(2 * size);
        double kernelScale = 1024 / (size * size);
        double angle = Math.PI / 180;
        var basis = new Basis(field.Bodies[0].Q, Math.Cos(f.Heading * angle), Math.Sin(f.Heading * angle));
        var (sy, cy) = Math.SinCos(camera.Yaw * angle);
        var (sp, cp) = Math.SinCos(camera.Pitch * angle);
        var (sr, cr) = Math.SinCos(camera.Roll * angle);
        double unit = r.NormalizeVelocity ? f.VelocityScale(field) : 1;
        double midX = (r.View[1] + r.View[0]) / 2, midY = (r.View[3] + r.View[2]) / 2;
        double scaleX = w * camera.Zoom / (r.View[1] - r.View[0]), scaleY = h * camera.Zoom / (r.View[3] - r.View[2]);
        // Fit dissimilar units before turning the cloud. Then project the rotated
        // coordinates at one isotropic scale, so yaw cannot stretch the depth axis.
        double xScale = r.FitAxes ? scaleX / scaleY : 1;
        if (r.FitAxes) scaleX = scaleY;
        double invHeight = 1 / (r.View[3] - r.View[2]);
        if (eye.HasValue) scaleX = scaleY = h * camera.Zoom;
        int plotted = 0;
        for (int i = 0; i < hits.Length - lookAhead; i++)
        {
            ref readonly var p = ref hits[i];
            // Never make a return pair across the end of one flight and start of the next.
            if (p.Orbit != hits[i + lookAhead].Orbit || (r.MaxSpeed.HasValue && p.Speed > f.MaxSpeed)) continue;
            double x = (axes[0].Read(hits, i, basis) * unit - midX) * xScale;
            double y = axes[1].Read(hits, i, basis) * unit - midY;
            double z = axes.Length == 3 ? (axes[2].Read(hits, i, basis) - r.DepthCenter) * r.DepthScale : 0;
            double u = x * cy + z * sy;
            double back = z * cy - x * sy;
            double v = y * cp + back * sp;
            double leftRight = u * cr - v * sr, up = v * cr + u * sr;
            double intensity = weight;
            if (eye is { } lens)
            {
                leftRight *= invHeight;
                up *= invHeight;
                if (!lens.Project(ref leftRight, ref up, (back * cp - y * sp) * invHeight, ref intensity))
                    continue;
            }
            double px = (w - 1) * .5 + leftRight * scaleX;
            double py = (h - 1) * .5 + up * scaleY;
            if (!(px >= 0 && py >= 0 && px < w && py < h)) continue;
            if (heat)
            {
                density!.Add(px, py, default, (float)intensity);
                plotted++;
                continue;
            }
            double c = (color.Read(hits, i, basis) - r.Range[0]) / (r.Range[1] - r.Range[0]);
            if (!double.IsFinite(c)) continue;
            double k = Math.Clamp(c, 0, 1) * (ramp.Length - 1);
            int j = Math.Min((int)k, ramp.Length - 2);
            Vector3 rgb = Vector3.Lerp(ramp[j], ramp[j + 1], (float)(k - j));
            if (density != null)
            {
                density.Add(px, py, rgb, (float)intensity);
                plotted++;
                continue;
            }
            rgb *= (float)(camera.Gain * intensity);
            int x0 = Math.Max(0, (int)px - radius), x1 = Math.Min(w - 1, (int)px + radius);
            for (int iy = Math.Max(0, (int)py - radius); iy <= Math.Min(h - 1, (int)py + radius); iy++)
            {
                double d = (iy - py) * (iy - py);
                for (int ix = x0; ix <= x1; ix++)
                {
                    int slot = (int)((d + (ix - px) * (ix - px)) * kernelScale);
                    if (slot < kernel.Length) pixels![iy * w + ix] += rgb * kernel[slot];
                }
            }
            plotted++;
        }

        return plotted;
    }

    private void Finish(Vector3[] pixels, byte[] buffer)
    {
        int w = recipe.Width, h = recipe.Height;
        // Match ScreenshotWriter and the video sink's bottom-up BGRA layout.
        Parallel.For(0, h, row =>
        {
            int end = (row + 1) * w;
            for (int i = row * w; i < end; i++)
            {
                Vector3 p = pixels[i];
                buffer[4 * i] = Byte(p.Z);
                buffer[4 * i + 1] = Byte(p.Y);
                buffer[4 * i + 2] = Byte(p.X);
                buffer[4 * i + 3] = 255;
            }
        });
    }

    private byte Byte(float x) => tone[(int)Math.Min(x * 1024, tone.Length - 1)];
}
