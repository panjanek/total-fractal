using TotalFractal.Cli.Billiards;
using TotalFractal.Cli.Commands;
using TotalFractal.Cli.Output;
using System.Globalization;
using static System.Math;

// Square Orchid and Square Nautilus at constant camera distance.
internal static class Disk
{
    public static void Render(string[] args)
    {
        if (args.Length < 4 || args[0] is not ("square-orchid" or "square-nautilus") || args[2] is not ("test" or "full"))
            throw new ArgumentException("Expected square-orchid or square-nautilus, directory, test or full, then one or more diameter percentages.");
        bool orchid = args[0] == "square-orchid";
        var original = BilliardRecipe.Load($"examples/billiards/{args[0]}.billiard.json");
        string dir = args[1];
        Directory.CreateDirectory(dir);
        bool test = args[2] == "test";
        foreach (string size in args.Skip(3))
        {
            double radius = int.Parse(size, NumberStyles.None, CultureInfo.InvariantCulture) / 100.0;
            if (radius is <= 0 or >= 1) throw new ArgumentOutOfRangeException(nameof(size));
            const int fps = 30, frames = 30 * fps;
            const double yaw = -31, pitch = 14, distance = 9;
            double zoom = orchid ? .745 : .726;
            var r = original with
            {
                Name = original.Name + " " + size,
                Motion = "cycle",
                Frames = frames,
                Fps = fps,
                Sampling = original.Sampling with { Points = test ? 135000 : orchid ? 6600000 : 10400000 },
                Camera = new CameraKey(Yaw: yaw, Pitch: pitch, Zoom: zoom, Distance: distance, Lens: distance),
                Plot = original.Plot with { Gain = orchid ? .5 : .68 },
                To = new BilliardTarget { Camera = new CameraKey(Yaw: yaw + 360) },
                Width = test ? 480 : 1920,
                Height = test ? 270 : 1080
            };
            var obstacles = r.Table.Obstacles;
            obstacles[0] = new ObstacleSpec(0, 0, radius);
            var plan = new BilliardPlan(r, Environment.ProcessorCount);
            string prefix = Path.Combine(dir, args[0] + "-" + size);
            var job = new FrameJob { Width = r.Width, Height = r.Height, Fps = fps, Crf = 14, Video = prefix + ".mp4", Every = test ? 5 : 1 };
            using var path = new StreamWriter(prefix + ".csv");
            path.WriteLine("frame,x,y,yaw,margin");
            int result = FrameOutput.Write(job, frames, fps, r.Name, (i, buf, _) =>
            {
                var (x, y) = Centre(radius, (double)i / fps);
                obstacles[0] = new ObstacleSpec(x, y, radius);
                plan.Draw(i, buf);
                int row = r.Width * 4;
                int margin = r.Height;
                for (int p = 0; p < row * margin; p += 4) if (buf[p + 1] > 14) { margin = p / row; break; }
                for (int p = buf.Length - 4; p >= buf.Length - row * margin; p -= 4) if (buf[p + 1] > 14) { margin = (buf.Length - 4 - p) / row; break; }
                path.WriteLine($"{i},{x:R},{y:R},{yaw + 360.0 * i / frames},{margin}");
            });
            if (result != 0) throw new InvalidOperationException("Film render failed.");
        }
    }

    static (double x, double y) Centre(double r, double t)
    {
        // Five seconds at centre. Accelerate over 0.8 seconds and settle at centre at the loop point.
        const double ramp = .8, length = 25;
        static double Start(double a) => a / 2 - ramp * Sin(PI * a / ramp) / (2 * PI);
        double s = Clamp(t - 5, 0, length);
        double phase = s < ramp ? Start(s) : s > length - ramp ? length - ramp - Start(length - s) : s - ramp / 2;
        phase /= length - ramp;
        // Unfold the table into a line. Five wall hits, never two at the same instant.
        static double Reflect(double p) => 1 - Abs((p + 1) % 4 - 2);
        double limit = 1 - r - 1e-7;
        return (limit * Reflect(6 * phase), limit * Reflect(4 * phase));
    }
}
