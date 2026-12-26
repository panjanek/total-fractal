namespace Inventions;
public static partial class Lab
{
    public static void Run(string name, Args a)
    {
        var m = typeof(Lab).GetMethods().FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && m.GetParameters().Length == 1);
        if (m == null) { Console.WriteLine("unknown: " + name + "\nknown: " + string.Join(' ', typeof(Lab).GetMethods().Where(x => x.IsStatic && x.Name != "Run").Select(x => x.Name.ToLowerInvariant()))); return; }
        m.Invoke(null, [a]);
    }
}
