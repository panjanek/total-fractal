using System.Numerics;

namespace TotalFractal.Cli.Sections;

/// <summary>Normalized subpixel Gaussian deposits. XYZ stores weighted RGB, W stores
/// the weight itself. Apply exposure once after accumulating the complete cloud.</summary>
internal sealed class DensityBuffer
{
    private const int Phases = 256;
    private readonly int width, height, radius;
    private readonly float[] kernel;
    private readonly Vector4[] pixels;
    private readonly Vector3[]? heat;
    private readonly float area;

    public DensityBuffer(SectionRecipe recipe, Vector3[] palette)
    {
        width = recipe.Width;
        height = recipe.Height;
        pixels = new Vector4[width * height];
        heat = recipe.Blend == "heat" ? palette : null;

        // Unit integrated weight at every subpixel offset. Scaling the reference
        // area keeps exposure stable when exporting at a different resolution.
        double scale = height / 720.0;
        area = (float)(scale * scale);
        double sigma = Math.Max(.48, .45 * recipe.Size * scale);
        radius = (int)Math.Ceiling(3 * sigma);
        int taps = 2 * radius;
        kernel = new float[Phases * taps];
        for (int phase = 0; phase < Phases; phase++)
        {
            double offset = (phase + .5) / Phases;
            float total = 0;
            for (int i = 0; i < taps; i++)
            {
                double d = (i - radius + 1 - offset) / sigma;
                float value = (float)Math.Exp(-.5 * d * d);
                kernel[phase * taps + i] = value;
                total += value;
            }
            for (int i = 0; i < taps; i++) kernel[phase * taps + i] /= total;
        }
    }

    public void Clear() => Array.Clear(pixels);

    public void Add(double x, double y, Vector3 rgb, float weight)
    {
        int taps = 2 * radius;
        int left = (int)x - radius + 1, top = (int)y - radius + 1;
        int wx = (int)((x - (int)x) * Phases) * taps;
        int wy = (int)((y - (int)y) * Phases) * taps;
        int start = Math.Max(0, -left), end = Math.Min(taps, width - left);
        int bottom = Math.Min(taps, height - top);
        Vector4 contribution = new Vector4(rgb, 1) * weight;
        for (int j = Math.Max(0, -top); j < bottom; j++)
        {
            int row = (top + j) * width + left;
            Vector4 v = contribution * kernel[wy + j];
            for (int i = start; i < end; i++)
                pixels[row + i] += v * kernel[wx + i];
        }
    }

    public void Finish(byte[] buffer, double gain)
    {
        float exposure = (float)Math.Min(gain * area, 1e24);
        Parallel.For(0, height, row =>
        {
            for (int i = row * width; i < (row + 1) * width; i++)
            {
                Vector4 p = pixels[i];
                Vector3 rgb = default;
                if (p.W > 0)
                {
                    // Soft knee in exposed hit density. x^(3/4) lifts faint
                    // strands while leaving separation between dense sheets.
                    float root = MathF.Sqrt(p.W * exposure);
                    float power = root * MathF.Sqrt(root);
                    float light = power / (1 + power);
                    if (heat != null)
                    {
                        float pos = light * (heat.Length - 1);
                        int k = Math.Min((int)pos, heat.Length - 2);
                        rgb = Vector3.Lerp(heat[k], heat[k + 1], pos - k) * light;
                    }
                    else
                    {
                        // Normalizing the weighted average to its brightest
                        // channel cancels the division by W. Lift only the peaks.
                        float peak = Math.Max(p.X, Math.Max(p.Y, p.Z));
                        Vector3 hue = new Vector3(p.X, p.Y, p.Z) / peak;
                        float t = light * light;
                        rgb = Vector3.Lerp(hue, Vector3.One, .75f * t * t) * light;
                    }
                }
                buffer[4 * i] = (byte)(255 * rgb.Z + .5f);
                buffer[4 * i + 1] = (byte)(255 * rgb.Y + .5f);
                buffer[4 * i + 2] = (byte)(255 * rgb.X + .5f);
                buffer[4 * i + 3] = 255;
            }
        });
    }
}
