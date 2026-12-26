using System.Diagnostics;
using System.Globalization;
using TotalFractal.Infrastructure;
namespace Inventions;

/// <summary>--name value pairs with defaults.</summary>
public sealed class Args
{
    private readonly Dictionary<string, string> _o = new();
    public List<string> Free { get; } = new();
    public Args(string[] a)
    {
        for (int i = 0; i < a.Length; i++)
            if (a[i].StartsWith("--")) { string k = a[i][2..]; int e = k.IndexOf('='); if (e > 0) _o[k[..e]] = k[(e + 1)..]; else _o[k] = i + 1 < a.Length ? a[++i] : ""; }
            else Free.Add(a[i]);
    }
    public bool Has(string k) => _o.ContainsKey(k);
    public string S(string k, string d) => _o.TryGetValue(k, out var v) ? v : d;
    public int I(string k, int d) => _o.TryGetValue(k, out var v) ? (int)double.Parse(v, CultureInfo.InvariantCulture) : d;
    public double D(string k, double d) => _o.TryGetValue(k, out var v) ? double.Parse(v, CultureInfo.InvariantCulture) : d;
    public double[] V(string k, params double[] d) => _o.TryGetValue(k, out var v) ? v.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray() : d;
    public (int W, int H) Size(string d = "960x540") { var s = S("size", d).Split('x'); return (int.Parse(s[0]), int.Parse(s[1])); }
}

public static class Pal
{
    public static readonly string[] Names = ["ultra", "moon", "bronze", "tulip", "night", "dusk", "opal", "copper", "prism", "sunrise", "laguna", "ember", "ice", "candy", "forest", "mono"];
    private static readonly string[] Stops = [
        "040311 110e2a 2c1f60 4c3a9c 536ed4 50b8e4 86e9ea ecfde0 fcb475 fb6664 ffe9b6",
        "010614 041637 13255c 31388b 4a54af 3d9fc6 63dad8 bdeed5 fceba2 f97558 fff5d7",
        "01040c 061124 0a1f3a 14445b 148289 58c3b2 c3edde fbf0be fbb154 f9844b f9ac75 fff5c7",
        "060310 1d0d2a 472055 8d4382 e55876 ff8d74 ffc17f fffff2 8ee3de 4a8fda d2ffff",
        "030612 071433 103f66 117c94 28bec1 92ecdc fff9cc fdb65e f1673b bf334f 681f54 28183f 030612",
        "010415 071834 11416a 21879c 6cdfca fbf6c4 eb8b65 b9415e 571f4f 210e37 010415",
        "020512 071333 15245c 303e91 3363b1 288bbd 31aec5 5bcfcf 96e5d6 ccedcd ffeec5 ffffee",
        "020611 05152a 092c47 104761 14657b 1c888e 52a99d 93c5a5 e2d393 ffdf94 fff0bc fffff0",
        "020413 0e1130 251c5c 3c348f 365cbd 238abf 22b6c8 68dbce b5e7bb ffe09b ffa05b ff7157 ffe7b3 fffff1",
        "040414 17112f 2b194d 462575 684094 9354a4 bc619a e77c87 fe9668 ffb956 ffdb87 fff2b8 fffff3",
        "010610 031a2d 073653 085371 087689 17a6a4 53d4bc b7edc1 f4f2ac ffbb66 f97a52 ff9294 ffdcca fffff7",
        "050203 1c0808 4a1408 8a2a0a c9560f f08a24 ffc45a ffeeb0 fffdf0",
        "02040c 07183a 0c3a78 1b6fb8 45aee6 9adcf7 e4f8ff ffffff",
        "12041f 3b0a57 7d1b8a c93a93 ff6f91 ffa98f ffe0b0 d8fff0 7fe0e8 3f9fe0 2c5fc0",
        "030a08 08201a 0e4034 196b4d 4a9a5a 9cc665 e8e48a fff6cf",
        "000000 ffffff"];
    public static readonly uint[] Lut = Build();
    private static uint[] Build()
    {
        var o = new uint[Stops.Length * 1024];
        for (int k = 0; k < Stops.Length; k++)
        {
            int[] c = Stops[k].Split(' ').Select(x => Convert.ToInt32(x, 16)).ToArray();
            for (int i = 0; i < 1024; i++)
            {
                double t = i * (c.Length - 1.0) / 1023; int j = Math.Min((int)t, c.Length - 2); double f = t - j;
                uint M(int s) => (uint)Math.Round((1 - f) * ((c[j] >> s) & 255) + f * ((c[j + 1] >> s) & 255)) << s;
                o[k * 1024 + i] = M(16) | M(8) | M(0);
            }
        }
        return o;
    }
    public static int Id(string name) { int i = Array.IndexOf(Names, name); return i >= 0 ? i : int.Parse(name); }
    public static (float R, float G, float B) At(int id, double t)
    {
        t = Math.Clamp(double.IsNaN(t) ? 0 : t, 0, 1) * 1023; int i = Math.Min((int)t, 1022); float f = (float)(t - i);
        uint a = Lut[id * 1024 + i], b = Lut[id * 1024 + i + 1];
        float M(int s) => ((1 - f) * ((a >> s) & 255) + f * ((b >> s) & 255)) / 255f;
        return (M(16), M(8), M(0));
    }
    public static (float R, float G, float B) Hue(double t)
    {
        float C(double o) => (float)(.5 + .5 * Math.Cos(Math.Tau * (t + o)));
        return (C(0), C(.33), C(.67));
    }
}

/// <summary>Linear RGB accumulation. Points up = +y. Threads own a layer each.</summary>
public sealed class Canvas
{
    public readonly int W, H; public readonly float[] R, G, B, D;
    public Canvas(int w, int h) { W = w; H = h; R = new float[w * h]; G = new float[w * h]; B = new float[w * h]; D = new float[w * h]; }
    public void Dot(double x, double y, double w = 1, float r = 1, float g = 1, float b = 1)
    {
        x -= .5; y -= .5;
        if (!(x >= 0 && y >= 0 && x < W - 1 && y < H - 1)) return;
        int i = (int)x, j = (int)y, k = j * W + i; float fx = (float)(x - i), fy = (float)(y - j), ww = (float)w;
        Put(k, ww * (1 - fx) * (1 - fy), r, g, b); Put(k + 1, ww * fx * (1 - fy), r, g, b);
        Put(k + W, ww * (1 - fx) * fy, r, g, b); Put(k + W + 1, ww * fx * fy, r, g, b);
    }
    private void Put(int k, float w, float r, float g, float b) { D[k] += w; R[k] += w * r; G[k] += w * g; B[k] += w * b; }
    public void Add(Canvas o)
    {
        Parallel.For(0, H, y => { for (int k = y * W; k < (y + 1) * W; k++) { D[k] += o.D[k]; R[k] += o.R[k]; G[k] += o.G[k]; B[k] += o.B[k]; } });
    }
    /// <summary>Quantile of the lit pixels' density.</summary>
    public double Quantile(double q) { var s = D.Where(v => v > 0).ToArray(); if (s.Length == 0) return 1; Array.Sort(s); return s[(int)Math.Min(s.Length - 1, q * s.Length)]; }
    public byte[] Tone(int palette, double exposure = 0, double gamma = 1, double knee = .05, bool colour = false, double q = .997)
    {
        double top = exposure > 0 ? exposure : Quantile(q);
        var o = new byte[W * H * 4];
        Parallel.For(0, H, y =>
        {
            for (int k = y * W; k < (y + 1) * W; k++)
            {
                double v = Math.Pow(Math.Min(1, Math.Log(1 + D[k] / (knee * top)) / Math.Log(1 + 1 / knee)), gamma);
                float r, g, b;
                if (colour && D[k] > 0) { float s = (float)(v / D[k]); r = MathF.Sqrt(Math.Min(1, R[k] * s)); g = MathF.Sqrt(Math.Min(1, G[k] * s)); b = MathF.Sqrt(Math.Min(1, B[k] * s)); }
                else (r, g, b) = Pal.At(palette, v);
                Img.Set(o, k, r, g, b);
            }
        });
        return o;
    }
    public static Canvas Run(int w, int h, int jobs, Action<int, Canvas> draw, int threads = 0)
    {
        if (threads <= 0) threads = Math.Clamp((int)(1.2e9 / (16.0 * w * h)), 2, Environment.ProcessorCount);
        var layers = Enumerable.Range(0, threads).Select(_ => new Canvas(w, h)).ToArray(); int next = -1;
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, t => { int j; while ((j = Interlocked.Increment(ref next)) < jobs) draw(j, layers[t]); });
        for (int i = 1; i < threads; i++) layers[0].Add(layers[i]);
        return layers[0];
    }
}

public static class Img
{
    public static void Set(byte[] o, int k, float r, float g, float b)
    {
        o[k * 4] = (byte)(255 * Math.Clamp(b, 0, 1) + .5f); o[k * 4 + 1] = (byte)(255 * Math.Clamp(g, 0, 1) + .5f); o[k * 4 + 2] = (byte)(255 * Math.Clamp(r, 0, 1) + .5f); o[k * 4 + 3] = 255;
    }
    public static void Save(byte[] bgraBottomUp, int w, int h, string path) { ScreenshotWriter.Save(bgraBottomUp, w, h, path); Console.WriteLine("wrote " + path); }
    /// <summary>One colour per pixel (ss x ss samples averaged in linear light), rows computed in parallel.</summary>
    public static void Field(Args a, Func<double, double, (float R, float G, float B)> f, double[] view, string path)
    {
        var (w, h) = a.Size(); int ss = a.I("ss", 1); view = a.V("view", view); var o = new byte[w * h * 4]; double s = 2 * view[2] / h;
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                float r = 0, g = 0, b = 0;
                for (int j = 0; j < ss; j++) for (int i = 0; i < ss; i++)
                    { var c = f(view[0] + (x + (i + .5) / ss - w * .5) * s, view[1] + (y + (j + .5) / ss - h * .5) * s); r += c.R * c.R; g += c.G * c.G; b += c.B * c.B; }
                Set(o, y * w + x, MathF.Sqrt(r) / ss, MathF.Sqrt(g) / ss, MathF.Sqrt(b) / ss);
            }
        });
        Save(o, w, h, path);
    }
}

public sealed class Video : IDisposable
{
    private readonly Process _p;
    public Video(string path, int w, int h, double fps, int crf = 17)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _p = Process.Start(new ProcessStartInfo("ffmpeg", $"-v error -y -f rawvideo -pix_fmt bgra -s {w}x{h} -r {fps.ToString(CultureInfo.InvariantCulture)} -i - -vf vflip -c:v libx264 -preset slow -crf {crf} -pix_fmt yuv420p -movflags +faststart \"{path}\"") { RedirectStandardInput = true, UseShellExecute = false })!;
    }
    public void Write(byte[] f) => _p.StandardInput.BaseStream.Write(f);
    public void Dispose() { _p.StandardInput.Close(); _p.WaitForExit(); }
}
