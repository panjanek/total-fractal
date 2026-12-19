using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using OpenTK.Mathematics;
using TotalFractal.Rendering;

namespace TotalFractal.Cli.Search;

/// <summary>
/// Writes a grid of labelled thumbnails - escape-count images coloured with the same magma ramp as the
/// renderer's colour map 3, or ready-made BGRA renders (orbit view) - the human-in-the-loop step: scan
/// the sheet, pick keyframe IDs.
/// </summary>
public static class ContactSheet
{
    public static void Save(string path, IReadOnlyList<float[]> images, IReadOnlyList<string> labels,
                            int w, int h, int columns = 8, float colorScale = Renderer.DefaultColorScale)
        => SaveCore(path, images.Count, labels, w, h, columns, (k, y, row) =>
        {
            float[] img = images[k];
            for (int x = 0; x < w; x++)
                row[x] = Colour(img[y * w + x], colorScale);
        });

    /// <summary>Contact sheet of ready-made BGRA thumbnails (bottom-up rows, e.g. orbit-view renders).</summary>
    public static void SaveBgra(string path, IReadOnlyList<byte[]> images, IReadOnlyList<string> labels,
                                int w, int h, int columns = 8)
        => SaveCore(path, images.Count, labels, w, h, columns, (k, y, row) =>
            Buffer.BlockCopy(images[k], y * w * 4, row, 0, w * 4));

    // fillRow(k, y, row): ARGB of image k's row y (row 0 = bottom of the view).
    private static void SaveCore(string path, int count, IReadOnlyList<string> labels, int w, int h, int columns,
                                 Action<int, int, int[]> fillRow)
    {
        if (count == 0)
            return;
        columns = Math.Min(columns, count);
        int rows = (count + columns - 1) / columns;
        const int labelH = 15, pad = 4;
        int cellW = w + pad, cellH = h + labelH + pad;

        using var bmp = new Bitmap(columns * cellW, rows * cellH, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
            g.Clear(Color.FromArgb(28, 28, 28));

        // Thumbnails via LockBits (row 0 of an image is the bottom of its view -> flip).
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            var row = new int[w];
            for (int k = 0; k < count; k++)
            {
                int ox = (k % columns) * cellW + pad / 2, oy = (k / columns) * cellH + pad / 2;
                for (int y = 0; y < h; y++)
                {
                    fillRow(k, y, row);
                    IntPtr dst = data.Scan0 + (oy + h - 1 - y) * data.Stride + ox * 4;
                    Marshal.Copy(row, 0, dst, w);
                }
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        using (var g = Graphics.FromImage(bmp))
        using (var font = new Font("Consolas", 8.5f))
        {
            for (int k = 0; k < count; k++)
            {
                int ox = (k % columns) * cellW + pad / 2, oy = (k / columns) * cellH + pad / 2;
                g.DrawString(labels[k], font, Brushes.Gainsboro, ox, oy + h + 1);
            }
        }

        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        bmp.Save(path, ImageFormat.Png);
    }

    /// <summary>ARGB of one escape count: bounded = black, else magma(1 - exp(-e * scale)).</summary>
    public static int Colour(float e, float colorScale)
    {
        if (e < 0f)
            return unchecked((int)0xFF000000);
        Vector3 m = Magma(1f - MathF.Exp(-e * colorScale));
        static int C(float v) => Math.Clamp((int)(v * 255f + 0.5f), 0, 255);
        return unchecked((int)0xFF000000) | (C(m.X) << 16) | (C(m.Y) << 8) | C(m.Z);
    }

    // Same polynomial fit as magma() in escape.comp.
    private static Vector3 Magma(float t)
    {
        var c0 = new Vector3(-0.002136485f, -0.000749655f, -0.005386128f);
        var c1 = new Vector3(0.2516605f, 0.6775232f, 2.4940266f);
        var c2 = new Vector3(8.3537173f, -3.5777195f, 0.3144679f);
        var c3 = new Vector3(-27.668733f, 14.264731f, -13.649213f);
        var c4 = new Vector3(52.17614f, -27.943606f, 12.944169f);
        var c5 = new Vector3(-50.768525f, 29.046583f, 4.234153f);
        var c6 = new Vector3(18.655705f, -11.489774f, -5.6019615f);
        return c0 + t * (c1 + t * (c2 + t * (c3 + t * (c4 + t * (c5 + t * c6)))));
    }
}
