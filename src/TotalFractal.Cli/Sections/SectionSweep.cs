namespace TotalFractal.Cli.Sections;

internal readonly record struct Exposure(Hit[] Hits, Gravity Field, FrameState State, double Weight);

// Sample every physical frame. A moving, normalized Hann window reduces sparkle
// when nearby trajectories decorrelate. The renderer projects all samples through
// one camera, and never constructs a return tuple between different integrations.
internal sealed class SectionSweep(SectionRecipe recipe, int workers, string? cache)
{
    private readonly Dictionary<int, Exposure> resident = new();

    public IEnumerable<Exposure> At(int index, int end)
    {
        int radius = recipe.Window;
        int first = Math.Max(0, index - radius), last = Math.Min(recipe.Frames - 1, index + radius);
        foreach (int i in resident.Keys.Where(i => i < first).ToArray()) resident.Remove(i);

        // Integrate several upcoming single-orbit frames in parallel. For an
        // ensemble, give each sample a share of the same worker budget.
        int parallel = Math.Clamp(workers / recipe.Orbits, 1, 16);
        if (!resident.ContainsKey(last))
        {
            int through = Math.Min(Math.Min(recipe.Frames - 1, end - 1 + radius), last + parallel - 1);
            int[] missing = Enumerable.Range(first, through - first + 1).Where(i => !resident.ContainsKey(i)).ToArray();
            var fresh = new Exposure[missing.Length];
            var recorder = new SectionRecorder(recipe, Math.Max(1, workers / parallel));
            Parallel.For(0, missing.Length, new ParallelOptions { MaxDegreeOfParallelism = parallel }, k =>
            {
                FrameState state = recipe.At(missing[k]);
                Gravity field = recipe.Field(state);
                fresh[k] = new Exposure(recorder.Fixed(field, state, cache), field, state, 1);
            });
            for (int k = 0; k < fresh.Length; k++) resident.Add(missing[k], fresh[k]);
        }

        double Weight(int i) => 1 + Math.Cos(Math.PI * (i - index) / (radius + 1));
        double sum = 0;
        for (int i = first; i <= last; i++) sum += Weight(i);
        for (int i = first; i <= last; i++)
            yield return resident[i] with { Weight = Weight(i) / sum };
    }
}
