using TotalFractal.Cli.Billiards;
using static System.Math;

internal static class Palette
{
    // One continuous scale for signed quantities. The ends no longer wrap into one another.
    public static int[] Create(string name)
    {
        string? stops = name switch
        {
            "ember" => "090918 191333 302060 64418c 9764bd df8dbf fff0cd ffa14b f25437 d33350 79174d 33153e 0d0a21",
            "lagoon" => "010410 030818 07162e 103054 135276 238b99 53c7bc ace5c4 f4e7b0 ffc276 fff2cc",
            "deep" => "020613 050c20 111d36 152451 1d458f 3079a9 2cceca c1ffec 8ee3ff 539cfa 444398 2c194f 090b20",
            _ => null
        };
        if (stops == null) return BilliardPalette.Create(name);
        int[] keys = stops.Split(' ').Select(s => Convert.ToInt32(s, 16)).ToArray();
        int[] lut = new int[8192];
        for (int i = 0; i < lut.Length; i++)
        {
            double pos = i * (keys.Length - 1d) / (lut.Length - 1);
            int k = Min((int)pos, keys.Length - 2);
            double f = pos - k;
            int Channel(int shift) => (int)Round((1 - f) * (keys[k] >> shift & 255) + f * (keys[k + 1] >> shift & 255));
            lut[i] = Channel(16) << 16 | Channel(8) << 8 | Channel(0);
        }
        return lut;
    }
}

internal sealed partial class Renderer
{
    private void Map(double t, byte[] pixels)
    {
        bool pin = shot.Id == "pinwheel", pearl = shot.Id == "pearl";
        var g = pin ? default : shot.Table(t);
        BilliardTable? stadium = null;
        if (pin)
        {
            double cap = Shot.Cap(recipe, t);
            stadium = new BilliardTable(recipe.Table with { CapX = cap });
        }
        var view = recipe.Map;
        double span = view?.Width ?? (pearl ? .5 : .456), vertical = view?.Height ?? 1.94;
        int m = shot.Ss, samples = m * m;

        // Reflection about the vertical axis maps (s,p) to (.5-s,-p), negating the
        // signed measurement. Pearl averages both time directions and is also even in p.
        Parallel.For(0, height / 2, parallel, j =>
        {
            for (int i = 0; i < (pearl ? width / 2 : width); i++)
            {
                double sum = 0, squares = 0;
                int r = 0, b = 0, green = 0, rr = 0, bb = 0, gg = 0;
                for (int a = 0; a < m; a++)
                    for (int h = 0; h < m; h++)
                    {
                        double s = .25 + span * ((i + (a + .5) / m) / width - .5);
                        double p = vertical * ((j + (h + .5) / m) / height - .5);
                        double value;
                        if (pin)
                        {
                            var ball = stadium!.Launch(s, p);
                            for (int k = 0; k < view!.Collisions; k++) stadium.Hit(ref ball);
                            value = .5 + .5 * ball.Momentum / stadium.HalfWidth;
                        }
                        else if (pearl)
                        {
                            double stretch = Growth(g, g.Launch(s, p), 22) + Growth(g, g.Launch(s, -p), 22);
                            value = shot.Gain * Exp(-.093 * stretch);
                        }
                        else
                        {
                            var q = g.Launch(s, p);
                            for (int k = 0; k < 6; k++) g.Hit(ref q);
                            value = .5 + .5 * q.p;
                        }
                        sum += value;
                        squares += value * value;
                        int index = (int)Clamp(8191 * value, 0, 8191);
                        int rgb = colors[index], other = colors[pearl ? index : 8191 - index];
                        r += rgb >> 16;
                        green += rgb >> 8 & 255;
                        b += rgb & 255;
                        rr += other >> 16;
                        gg += other >> 8 & 255;
                        bb += other & 255;
                    }
                // Dim only unresolved subpixel mixtures, leaving broad areas and clean edges vivid.
                double variance = Max(0, (squares - sum * sum / samples) / samples);
                double scale = 1 / (samples * (1 + 6 * variance));
                Set(pixels, j * width + i, r, green, b, scale);
                Set(pixels, (height - j) * width - 1 - i, rr, gg, bb, scale);
                if (pearl)
                {
                    Set(pixels, (j + 1) * width - 1 - i, r, green, b, scale);
                    Set(pixels, (height - j - 1) * width + i, r, green, b, scale);
                }
            }
        });
        if (!pearl) ShadeBands(pixels);
    }

    // Downweight only regions with many closely spaced transitions. The neighbourhood
    // is wide enough to keep an isolated sharp boundary at almost full brightness.
    private void ShadeBands(byte[] pixels)
    {
        int radius = Max(4, width / 145);
        double[] scores = new double[width * height];
        Parallel.For(0, height, parallel, row =>
        {
            int offset = row * width;
            double running = 0;
            double Gradient(int i)
            {
                if (i <= 0 || i >= width || row == 0) return 0;
                int p = 4 * (offset + i), q = p - 4 * width;
                int sum = 0;
                for (int c = 0; c < 3; c++)
                    sum += Abs(pixels[p + c] - pixels[p - 4 + c]) + Abs(pixels[p + c] - pixels[q + c]);
                return sum;
            }
            for (int x = -radius; x < width; x++)
            {
                running += Gradient(x + radius) - Gradient(x - radius - 1);
                if (x >= 0) scores[offset + x] = running;
            }
        });
        Parallel.For(0, width, parallel, col =>
        {
            double total = 0;
            int nx = Min(col + radius, width - 1) - Max(col - radius, 0) + 1;
            for (int y = -radius; y < height; y++)
            {
                if (y + radius < height) total += scores[(y + radius) * width + col];
                if (y > radius) total -= scores[(y - radius - 1) * width + col];
                if (y < 0) continue;
                int ny = Min(y + radius, height - 1) - Max(y - radius, 0) + 1;
                double amount = Max(0, total / (nx * ny) - 19) / 78;
                double scale = .405 + .595 / (1 + amount * amount);
                int p = (y * width + col) * 4;
                for (int c = 0; c < 3; c++)
                    pixels[p + c] = (byte)Round(pixels[p + c] * scale);
            }
        });
    }

    private static void Set(byte[] pixels, int index, int r, int g, int b, double scale)
    {
        int start = index * 4;
        pixels[start] = (byte)Round(b * scale);
        pixels[start + 1] = (byte)Round(g * scale);
        pixels[start + 2] = (byte)Round(r * scale);
        pixels[start + 3] = 255;
    }

    // Log growth of a small heading change transported through free flight and reflection.
    private static double Growth(Arena arena, Ray q, int steps)
    {
        double offset = 0, angle = 1;
        for (int i = 0; i < steps; i++)
        {
            arena.Hit(ref q);
            offset += q.L * angle;
            angle -= 2 * q.k * offset / q.speedIn;
        }
        return Log(1 + Sqrt(offset * offset + angle * angle));
    }
}
