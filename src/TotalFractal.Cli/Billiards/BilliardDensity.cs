using static System.Math;

namespace TotalFractal.Cli.Billiards;

internal static class BilliardPalette
{
    public static int[] Create(string name)
    {
        string stops = name switch
        {
            "dusk" => "010415 071834 11416a 21879c 6cdfca fbf6c4 eb8b65 b9415e 571f4f 210e37 010415",
            "night" => "030612 071433 103f66 117c94 28bec1 92ecdc fff9cc fdb65e f1673b bf334f 681f54 28183f 030612",
            "tulip" => "060310 1d0d2a 472055 8d4382 e55876 ff8d74 ffc17f fffff2 8ee3de 4a8fda d2ffff",
            // Sequential luminance for density plots, even through the warm highlights.
            "opal" => "020512 071333 15245c 303e91 3363b1 288bbd 31aec5 5bcfcf 96e5d6 ccedcd ffeec5 ffffee",
            "copper" => "020611 05152a 092c47 104761 14657b 1c888e 52a99d 93c5a5 e2d393 ffdf94 fff0bc fffff0",
            "prism" => "020413 0e1130 251c5c 3c348f 365cbd 238abf 22b6c8 68dbce b5e7bb ffe09b ffa05b ff7157 ffe7b3 fffff1",
            "sunrise" => "040414 17112f 2b194d 462575 684094 9354a4 bc619a e77c87 fe9668 ffb956 ffdb87 fff2b8 fffff3",
            "laguna" => "010610 031a2d 073653 085371 087689 17a6a4 53d4bc b7edc1 f4f2ac ffbb66 f97a52 ff9294 ffdcca fffff7",
            "moon" => "010614 041637 13255c 31388b 4a54af 3d9fc6 63dad8 bdeed5 fceba2 f97558 fff5d7",
            "bronze" => "01040c 061124 0a1f3a 14445b 148289 58c3b2 c3edde fbf0be fbb154 f9844b f9ac75 fff5c7",
            "ultra" => "040311 110e2a 2c1f60 4c3a9c 536ed4 50b8e4 86e9ea ecfde0 fcb475 fb6664 ffe9b6",
            _ => throw new CliException($"Unknown billiard palette '{name}'.")
        };
        int[] colors = stops.Split().Select(c => Convert.ToInt32(c, 16)).ToArray();
        int[] lut = new int[8192];
        for (int i = 0; i < lut.Length; i++)
        {
            double pos = i * (colors.Length - 1d) / (lut.Length - 1);
            int k = Min((int)pos, colors.Length - 2);
            double f = pos - k;
            int Mix(int shift) => (int)Round((1 - f) * ((colors[k] >> shift) & 255) +
                f * ((colors[k + 1] >> shift) & 255)) << shift;
            lut[i] = Mix(16) | Mix(8) | Mix(0);
        }
        return lut;
    }
}

/// <summary>Fixed logical partitions make both sampling and reduction independent of worker count.</summary>
internal sealed class BilliardDensity
{
    private readonly int width;
    private readonly float[][] layers;
    private readonly float[] filtered;
    private readonly ParallelOptions parallel;
    private readonly int[] palette;
    private readonly float blur;
    private readonly float[]? kernel;
    public int Height { get; }

    public BilliardDensity(BilliardRecipe recipe, ParallelOptions parallel, int[] palette)
    {
        width = recipe.Width;
        Height = recipe.Height;
        this.parallel = parallel;
        this.palette = palette;
        blur = (float)recipe.Plot.Blur;
        // Convolving linear density gives each point the same Gaussian footprint
        // without evaluating the kernel millions of times in Deposit.
        if (recipe.Plot.SplatSigma is double sigma)
        {
            int radius = (int)Ceiling(3 * sigma);
            var weights = Enumerable.Range(0, radius + 1).Select(i => Exp(-.5 * i * i / (sigma * sigma))).ToArray();
            double norm = 2 * weights.Sum() - 1;
            kernel = weights.Select(v => (float)(v / norm)).ToArray();
        }
        int pixels = width * Height;
        // Bound accumulation scratch space even at 4K. Reuse it across frames.
        int count = Clamp(96_000_000 / pixels - 1, 1, 12);
        layers = Enumerable.Range(0, count).Select(_ => new float[pixels]).ToArray();
        filtered = blur == 0 && kernel == null ? layers[0] : new float[pixels];
    }

    public void Accumulate(Action<int, int, float[]> draw)
    {
        Parallel.For(0, layers.Length, parallel, i =>
        {
            Array.Clear(layers[i]);
            draw(i, layers.Length, layers[i]);
        });
    }

    public void Deposit(float[] layer, double dx, double dy, double weight)
    {
        double x = dx + width * .5 - .5, y = Height * .5 - dy - .5;
        if (!(x >= 0 && y >= 0 && x < width - 1 && y < Height - 1)) return;
        int col = (int)x, row = (int)y, k = row * width + col;
        float fx = (float)(x - col), fy = (float)(y - row), w = (float)weight;
        layer[k] += w * (1 - fx) * (1 - fy);
        layer[k + 1] += w * fx * (1 - fy);
        layer[k + width] += w * (1 - fx) * fy;
        layer[k + width + 1] += w * fx * fy;
    }

    // Clamp only at the two image boundaries. Keep the inner loop branch-free elsewhere.
    private static float Smooth(float[] input, int i, int stride, int pos, int size, float[] weights)
    {
        float value = input[i] * weights[0];
        if (pos >= weights.Length - 1 && pos <= size - weights.Length)
        {
            for (int j = 1; j < weights.Length; j++)
                value += weights[j] * (input[i - j * stride] + input[i + j * stride]);
        }
        else
        {
            for (int j = 1; j < weights.Length; j++)
                value += weights[j] * (input[i - Min(j, pos) * stride] + input[i + Min(j, size - pos - 1) * stride]);
        }
        return value;
    }

    public void Finish(byte[] pixels, double exposure)
    {
        float[] sums = layers[0];
        Parallel.For(0, Height, parallel, row =>
        {
            int start = row * width, end = start + width;
            for (int i = 1; i < layers.Length; i++)
                for (int k = start; k < end; k++) sums[k] += layers[i][k];
            if (kernel != null)
            {
                for (int k = start; k < end; k++)
                    filtered[k] = Smooth(sums, k, 1, k - start, width, kernel);
                return;
            }
            if (blur == 0) return;
            for (int k = start + 1; k < end - 1; k++)
                filtered[k] = sums[k] * (1 - 2 * blur) + blur * (sums[k - 1] + sums[k + 1]);
        });
        Parallel.For(0, Height, parallel, row =>
        {
            int dst = (Height - 1 - row) * width * 4;
            for (int k = row * width; k < (row + 1) * width; k++)
            {
                double d = filtered[k];
                if (kernel != null) d = Smooth(filtered, k, width, row, Height, kernel);
                else if (blur > 0 && row > 0 && row < Height - 1)
                    d += blur * (filtered[k - width] + filtered[k + width] - 2 * d);
                double z = .232 * Log(1 + d * exposure);
                int rgb = palette[(int)(8191 * Clamp(z, 0, 1))];
                pixels[dst++] = (byte)rgb;
                pixels[dst++] = (byte)(rgb >> 8);
                pixels[dst++] = (byte)(rgb >> 16);
                pixels[dst++] = 255;
            }
        });
    }
}
