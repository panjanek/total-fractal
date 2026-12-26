using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 0) throw new ArgumentException("Expected check, orbits, measure, disk, proof or films.");
if (args[0] == "disk") { Disk.Render(args[1..]); return; }
if (args[0] == "orbits") { Orbits.Validate(); return; }
if (args[0] == "check") { Arena.Check(); return; }
if (args[0] == "measure") { Orbits.Measure(args[1..]); return; }

if (args[0] == "films" || args[0] == "proof")
{
    if (args.Length < (args[0] == "films" ? 4 : 5)) throw new ArgumentException("Expected recipe, output directory, width and (for proof) times in [0,1].");
    var list = System.Text.Json.JsonSerializer.Deserialize<Spec[]>(File.ReadAllText(args[1]))!;
    Directory.CreateDirectory(args[2]);
    int w = int.Parse(args[3]), h = w * 9 / 16;
    if (w < 32 || w % 32 != 0) throw new ArgumentException("Use a positive multiple of 32 for width.");
    foreach (var item in list)
    {
        if (item.name != Path.GetFileName(item.name) || string.IsNullOrWhiteSpace(item.name)) throw new ArgumentException("Use a file stem for name.");
        if (args[0] == "films")
        {
            Console.WriteLine(item.name);
            new Drawing(item, w, h).Video(args[2]);
        }
        else
        {
            int j = 0;
            var draw = new Drawing(item, w, h);
            var buffer = new byte[w * h * 4];
            foreach (string stamp in args.Skip(4))
            {
                double t = double.Parse(stamp);
                if (!(t >= 0 && t <= 1)) throw new ArgumentOutOfRangeException(nameof(stamp));
                draw.Draw(t, buffer);
                TotalFractal.Infrastructure.ScreenshotWriter.Save(buffer, w, h, Path.Combine(args[2], item.name + "-" + (j++) + ".png"));
            }
        }
    }
    return;
}
throw new ArgumentException($"Unknown command '{args[0]}'.");

static class Lab
{
    public static Arena Table(string type, double f) => type switch
    {
        "oval" => new(1.48, f, stretch: 1.48),
        "wide" => new(1.46, f),
        "square" => new(1, f),
        "inside" => new(1, 0, .56, f),
        "tilt" => new(1, 0, .56, f, 27),
        "both" => new(1, f, .50, f),
        _ => throw new ArgumentException($"Unknown table {type}.")
    };
}
