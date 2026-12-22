using V = OpenTK.Mathematics.Vector3;
using OpenTK.Mathematics;
using static Ease;

sealed class Film
{
    readonly Study s;
    readonly Orbit orbit;
    readonly List<Spark> points = new(65536);
    readonly Vector4[] waves = new Vector4[4];
    readonly double[] times;
    public Film(Study study, Orbit recording)
    {
        s = study;
        orbit = recording;
        // Exact crossing times in screen seconds for phase-locked flashes.
        times = orbit.Hits.Select(hit =>
        {
            double lo = 0, hi = s.Duration;
            for (int j = 0; j < 35; j++)
            {
                double m = (lo + hi) * .5;
                if (study.Time(m) < hit.At) lo = m; else hi = m;
            }
            return hi;
        }).ToArray();
        Console.WriteLine($"First contacts: {string.Join(", ", times.Take(6).Select(t => t.ToString("F3")))} s");
    }

    public byte[] Frame(Raster render, double seconds)
    {
        float t = s.SceneTime(seconds);
        double now = s.Time(seconds);
        points.Clear();
        Array.Clear(waves);
        if (t < 23.2) Trail(now, t, seconds);
        int echo = 0;
        float crowd = Ramp(16, 31, t), condensed = Ramp(26, 35, t);
        float dot = Mix(27, 8.2f, crowd) - condensed * 1.6f;
        float energy = Mix(2.85f, 1.35f, crowd) * Mix(1, .48f, condensed);
        for (int i = 0; i < times.Length && times[i] <= seconds; i++)
        {
            Mark hit = orbit.Hits[i];
            bool front = hit.Speed > 0;
            float age = (float)(seconds - times[i]);
            if (s.Opening && i == 0) age *= .63f;
            float accent = (1 - Ramp(0, .54f, age)) * (1 - Ramp(15, 24, t));
            float speed = Math.Clamp(MathF.Abs(hit.Speed) / (s.Id == 3 ? .4f : 1.35f), 0, 1);
            V tint = front ? V.Lerp(new V(.09f, .35f, 1), new V(.11f, 1, .82f), speed)
                        : V.Lerp(new V(1, .095f, .07f), new V(1, .74f, .17f), speed);
            if (s.Id == 3)
                tint = front ? V.Lerp(new V(.13f, .26f, 1), new V(.19f, 1, .97f), speed)
                    : V.Lerp(new V(1, .08f, .23f), new V(1, .58f, .33f), speed);
            float brightness = energy * (1 + .62f * (1 - Ramp(0, .35f, age))) + 3 * accent;
            points.Add(new Spark(hit.P, dot * (1 + .45f * accent), tint * brightness, 0));
            if (age < 1.1f && echo < waves.Length && t < 20)
            {
                V q = (hit.P - s.Center) / s.Half;
                float r = age / 1.1f;
                waves[echo++] = new(V.Dot(q, s.U), V.Dot(q, s.Up), .027f + .157f * (1 - (1 - r) * (1 - r)),
                    (front ? 1 : -1) * MathF.Pow(1 - r, 1.85f) * (1 - Ramp(12, 20, t)));
            }
        }
        return render.Draw(s, t, points, waves);
    }

    void Trail(double now, float t, double seconds)
    {
        float fade = 1 - Ramp(17, 23.2f, t);
        double speed = (s.Time(seconds + .005) - s.Time(seconds - .005)) / .01 / s.Period;
        // Persistence increases with playback rate. Integrate along the orbit
        // rather than connecting two frame positions across a curved turn.
        double length = Math.Min(8, Math.Min(1.25, .78 + 1.6 * speed) + .39 * speed);
        double last = Math.Max(orbit.Start, now - s.Period * length);
        double dt = s.Period / 3000;
        double shutter = Ramp(8, 16, t) * speed / 29;
        float alpha = fade / (float)(1 + .28 * length * length);
        V white = new(1, .9f, .69f), blue = new(.14f, .38f, .76f);
        for (double at = now; at >= last; at -= dt)
        {
            V q = orbit.At(at);
            float fraction = (float)((now - at) / (length * s.Period));
            float intensity = MathF.Pow(1 - fraction, 1.65f);
            if (shutter > .001)
                intensity *= Ramp(0, (float)(length > 2 ? shutter * 1.7 : shutter), (float)((now - at) / s.Period));
            float side = Ramp(-.05f, .05f, V.Dot(q - s.Center, s.N) / s.Half);
            V color = V.Lerp(V.Lerp(new(.58f, .78f, 1), white, side), blue, MathF.Pow(fraction, .72f));
            points.Add(new(q, Mix(19, 6, fraction), color * (alpha * intensity * Mix(.36f, .69f, side)), 1));
        }
        float head = 1 - Ramp(12, 17.4f, t);
        if (head <= 0) return;
        // A short exposure prevents the fast-moving nucleus from strobing.
        double blur = Math.Min(now - orbit.Start, s.Period * speed / 65);
        int count = 1 + (int)(blur / dt);
        for (int i = 0; i < count; i++)
            points.Add(new(orbit.At(now - i * blur / count), 77, new V(1, .81f, .5f) * (head * 3.1f / count), 2));
    }
}
