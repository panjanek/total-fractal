using V = OpenTK.Mathematics.Vector3;

static class Ease
{
    public const float Deg = MathF.PI / 180;
    public static float Mix(float a, float b, float u) => a + (b - a) * u;
    public static float Ramp(float a, float b, float t)
    {
        float u = Math.Clamp((t - a) / (b - a), 0, 1);
        return u * u * (3 - 2 * u);
    }
}

readonly record struct Camera(V Eye, V Right, V Up, V Back, float Focal)
{
    public static Camera Shot(Study s, float seconds)
    {
        float t = seconds, face = Ease.Ramp(13, 26.8f, t);
        float glide = Ease.Ramp(-5, 21, t);
        V target, back, right;
        float span;
        if (s.Id == 2 || s.Id == 4)
        {
            // Same initial point of view for the two cuts of one orbit.
            float heading = Ease.Mix(-22, 1, glide) * Ease.Deg;
            float elevation = (Ease.Mix(38, 23, glide) + 14 * (1 - Ease.Ramp(0, 3.8f, t))) * Ease.Deg;
            if (s.Opening) elevation += 13 * Ease.Deg * (1 - Ease.Ramp(1.2f, 4.85f, t));
            right = new V(MathF.Cos(heading), MathF.Sin(heading), 0);
            back = new V(MathF.Sin(heading) * MathF.Cos(elevation), -MathF.Cos(heading) * MathF.Cos(elevation), MathF.Sin(elevation));
            back = V.Normalize(V.Lerp(back, s.N, face));
            right = V.Normalize(V.Cross(V.Cross(back, V.Lerp(right, s.U, face)), back));
            var mid = new V(.115f, -.21f, -.08f);
            var end = s.Id == 2 ? s.Center : s.Center - s.Up * .72f;
            target = V.Lerp(mid, end, Ease.Ramp(13, 26.8f, t));
            span = Ease.Mix(2.42f, 3.8f, Ease.Ramp(0, 3.4f, t)) - .19f * glide;
            if (s.Opening)
            {
                // Begin near the projected center of the triangle. As the plane
                // unfolds, allow room for the longer caption and the return arc.
                float aside = 1 - Ease.Ramp(10, 18.5f, t);
                float pullback = Ease.Ramp(.85f, 4.85f, t);
                span = Ease.Mix(1.99f, 3.42f, pullback);
                float lift = Ease.Mix(-.11f, .072f, pullback);
                float offset = Ease.Mix(.086f, .29f, pullback);
                target -= (offset * right + lift * V.Cross(back, right)) * (span * aside);
            }
        }
        else
        {
            bool close = s.Id == 3;
            float a = (close ? Ease.Mix(-28, 33, glide) : Ease.Mix(57, 114, glide)) * (1 - face) * Ease.Deg;
            if (!close) a += 90 * face * Ease.Deg;
            float b = (close ? Ease.Mix(69, 61, glide) : Ease.Mix(51, 53, glide)) * (1 - face) * Ease.Deg;
            right = s.U * MathF.Cos(a) + s.Up * MathF.Sin(a);
            back = s.N * MathF.Cos(b) + (s.U * MathF.Sin(a) - s.Up * MathF.Cos(a)) * MathF.Sin(b);
            if (close)
            {
                float approach = Ease.Ramp(.25f, 8.35f, t);
                target = V.Lerp(new V(.105f, -.04f, 0), s.Center - V.UnitZ * .115f, approach);
                target = V.Lerp(target, s.Center, face);
                span = Ease.Mix(1.36f, .725f, approach);
            }
            else
            {
                target = V.Lerp(s.N * .105f, s.Center, face) - V.Cross(back, right) * (.166f * (1 - Ease.Ramp(2, 4.7f, t)));
                span = Ease.Mix(2.77f, 3.10f, Ease.Ramp(0, 3.5f, t));
            }
        }
        float finalHeight = s.Id switch { 1 => 2.845f, 2 => 1.15f, 4 => 1.615f, _ => .606f };
        if (s.Opening)
        {
            // Blend into a moving target. At 31 s the camera is square to
            // the plane. Its field of view keeps narrowing through the cut.
            float dt = t - 28;
            finalHeight = 1.215f - .0385f * dt + .001f * dt * dt;
        }
        span = Ease.Mix(span, finalHeight, Ease.Ramp(13, 28, t));
        if (s.Opening) target -= .069f * span * Ease.Ramp(18, 26, t) * V.Cross(back, right);
        float focal = Ease.Mix(1.77f, 2.6f, face);
        return new(target + back * (span * focal), right, V.Cross(back, right), back, focal);
    }
}
