namespace TotalFractal.Cli.Sections;

internal readonly record struct Exposure(Hit[] Hits, Gravity Field, FrameState State, double Weight);

// Sample the physical sweep. A moving, normalized Hann window reduces sparkle
// when nearby trajectories decorrelate. The renderer projects all samples through
// one camera, and never constructs a return tuple between different integrations.
internal sealed class SectionSweep(SectionRecipe recipe, int workers, string? cache)
{
    private readonly Dictionary<int, Exposure> resident = new();
    private readonly SectionRecipe physics = recipe.Samples == 0 ? recipe : recipe with { Frames = recipe.Samples };

    private double Position(int frame) => recipe.Samples == 0 ? frame :
        (double)frame * (physics.Frames - 1) / (recipe.Frames - 1);

    private Exposure Sample(int index, int threads)
    {
        var r = physics;
        FrameState state = r.At(index);
        if (r.Interlace)
        {
            // Reserve disjoint launch IDs even when some starts need retries.
            if (r.Fan == 0) r = r with { Seed = r.Seed + index * r.Orbits * (r.Retries + 1) };
            else
            {
                // A golden-ratio shift within one angular bin fills the gaps
                // between neighboring samples. Keep each corner in phase.
                double phase = (index * .618033988749895 + .5) % 1 - .5;
                int bins = r.Launch == "corners" ? r.Orbits / 4 : r.Orbits;
                state = state with { LaunchYaw = state.LaunchYaw + phase * r.Fan / bins };
            }
        }
        Gravity field = r.Field(state);
        var recorder = new SectionRecorder(r, threads);
        return new Exposure(recorder.Fixed(field, state, cache), field, state, 1);
    }

    public IEnumerable<Exposure> At(int index, int end)
    {
        int radius = recipe.Window;
        double center = Position(index);
        int first = Math.Max(0, (int)Math.Floor(center) - radius);
        int last = Math.Min(physics.Frames - 1, (int)Math.Ceiling(center) + radius);
        foreach (int i in resident.Keys.Where(i => i < first).ToArray()) resident.Remove(i);

        // Integrate several upcoming single-orbit frames in parallel. For an
        // ensemble, give each sample a share of the same worker budget.
        int parallel = Math.Clamp(workers / recipe.Orbits, 1, 16);
        if (!resident.ContainsKey(last))
        {
            int through = Math.Min(Math.Min(physics.Frames - 1, (int)Math.Ceiling(Position(end - 1)) + radius), last + parallel - 1);
            int[] missing = Enumerable.Range(first, through - first + 1).Where(i => !resident.ContainsKey(i)).ToArray();
            var fresh = new Exposure[missing.Length];
            Parallel.For(0, missing.Length, new ParallelOptions { MaxDegreeOfParallelism = parallel }, k =>
            {
                fresh[k] = Sample(missing[k], Math.Max(1, workers / parallel));
            });
            for (int k = 0; k < fresh.Length; k++) resident.Add(missing[k], fresh[k]);
        }

        double Weight(int i) => 1 + Math.Cos(Math.PI * (i - center) / (radius + 1));
        double sum = 0;
        for (int i = first; i <= last; i++) sum += Weight(i);
        for (int i = first; i <= last; i++)
            yield return resident[i] with { Weight = Weight(i) / sum };
    }
}
