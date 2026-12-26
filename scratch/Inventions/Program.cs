using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using TotalFractal.Infrastructure;
using Inventions;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 0) { Console.WriteLine("lab gpu FIELD.glsl | lab NAME  (see README.md)"); return 1; }
var a = new Args(args[1..]); var sw = Stopwatch.StartNew();
if (args[0] == "gpu")
{
    var (w, h) = a.Size(); int frames = a.I("frames", 1);
    float[] data = a.Has("data") ? MemoryMarshal.Cast<byte, float>(File.ReadAllBytes(a.S("data", ""))).ToArray() : [];
    using var gl = new OffscreenContext(64, 64);
    using var g = new Gpu(a.Free[0], w, h, a.I("ss", 2), a.I("tile", 256), data);
    double[] v = a.V("view", 0, 0, 1), v1 = a.V("toview", v), p = a.V("p", 0), p1 = a.V("to", p);
    double Mix(double x, double y, double t) => x + (y - x) * t;
    double[] P(double t) => p.Select((x, i) => Mix(x, p1[i], t)).ToArray();
    // The view zooms exponentially, and its centre moves so the zoom target stays put on screen.
    double[] V(double t)
    {
        double z = v[2] * Math.Pow(v1[2] / v[2], t), u = v1[2] == v[2] ? t : (v[2] - z) / (v[2] - v1[2]);
        return [Mix(v[0], v1[0], u), Mix(v[1], v1[1], u), z];
    }
    if (frames == 1) Img.Save(g.Render(v, p), w, h, a.S("out", "out.png"));
    else
    {
        double fps = a.D("fps", 30); string motion = a.S("motion", "ease");
        using var mp4 = new Video(a.S("out", "out.mp4"), w, h, fps, a.I("crf", 17));
        for (int i = 0; i < frames; i++)
        {
            double t = motion == "loop" ? .5 - .5 * Math.Cos(Math.Tau * i / frames) : motion == "cycle" ? (double)i / frames : (double)i / (frames - 1);
            if (motion == "ease") t = t * t * (3 - 2 * t);
            mp4.Write(g.Render(V(t), P(t)));
        }
        Console.WriteLine("wrote " + a.S("out", "out.mp4"));
    }
}
else Lab.Run(args[0], a);
Console.WriteLine($"{args[0]} {string.Join(' ', a.Free)}: {sw.Elapsed.TotalSeconds:F1} s");
return 0;
