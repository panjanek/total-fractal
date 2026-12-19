namespace TotalFractal.Cli.Paths;

/// <summary>One frame of one walk: a path frame (Mix null) or a tour cross-fade's mix.</summary>
public readonly record struct WalkSlot(int F, PathMix? Mix)
{
    public float[] Coeffs(PathFile p) => Mix?.Coeffs ?? p.Frames[F].Coeffs;
    public float[] View(PathFile p) => Mix?.View ?? p.Frames[F].View;

    public void SetView(PathFile p, float[] view)
    {
        if (Mix != null)
            Mix.View = view;
        else
            p.Frames[F].View = view;
    }
}

/// <summary>
/// A path's walks as chains of (frame, mix) slots: a tour's cross-fade starts the next walk in the mixes,
/// and the main frames carry on with it once the fade is over. Modes that search, track or smooth along
/// a take do it walk by walk, so nothing blurs across the cut between two attractors.
/// </summary>
public static class WalkChains
{
    public static List<List<WalkSlot>> Of(PathFile path)
    {
        var chains = new List<List<WalkSlot>> { new() };
        int main = 0, mix = -1, n = path.Frames.Count;
        for (int f = 0; f < n; f++)
        {
            PathFrame fr = path.Frames[f];
            chains[main].Add(new WalkSlot(f, null));
            if (fr.Mix is { } m)
            {
                if (mix < 0)
                {
                    chains.Add(new List<WalkSlot>());
                    mix = chains.Count - 1;
                }
                chains[mix].Add(new WalkSlot(f, m));
                if (f + 1 == n || path.Frames[f + 1].Mix is null)
                    (main, mix) = (mix, -1);
            }
        }
        return chains;
    }
}
