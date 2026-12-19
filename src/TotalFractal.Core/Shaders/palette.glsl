// Shared colour maps for escape.comp and coeffs.comp, pulled in with  #include "palette.glsl"
// (expanded by EmbeddedShaderSource). The including shader declares  uniform float colorScale;
// before the include. Palette ids match TotalFractal.Rendering.Palettes:
//   0 gradient (indigo->gold)  1 monochrome (amber)  2 viridis  3 magma  4 classic (cycling rainbow)
//   5 inferno  6 ice  7 ember  8 neon  9 ink (dark set on paper)  10 spectral (blue -> red, no dark end)
// Every palette except classic is a smooth function of the saturating ramp f = 1 - exp(-sn*colorScale),
// so colour settles to one value near the set however chaotic the escape counts there: no shimmer.

vec3 viridis(float t)
{
    const vec3 c0 = vec3(0.2777273272234177, 0.005407344544966578, 0.3340998053353061);
    const vec3 c1 = vec3(0.1050930431085774, 1.404613529898575, 1.384590162594685);
    const vec3 c2 = vec3(-0.3308618287255563, 0.214847559468213, 0.09509516302823659);
    const vec3 c3 = vec3(-4.634230498983486, -5.799100973351585, -19.33244095627987);
    const vec3 c4 = vec3(6.228269936347081, 14.17993336680509, 56.69055260068105);
    const vec3 c5 = vec3(4.776384997670288, -13.74514537774601, -65.35303263337234);
    const vec3 c6 = vec3(-5.435455855934631, 4.645852612178535, 26.3124352495832);
    return c0 + t * (c1 + t * (c2 + t * (c3 + t * (c4 + t * (c5 + t * c6)))));
}

vec3 magma(float t)
{
    const vec3 c0 = vec3(-0.002136485053939, -0.000749655052795, -0.005386127855323);
    const vec3 c1 = vec3(0.2516605407371642, 0.6775232436837668, 2.494026599312351);
    const vec3 c2 = vec3(8.353717279216625, -3.577719514958484, 0.3144679030132573);
    const vec3 c3 = vec3(-27.66873308576866, 14.26473078096533, -13.64921318813922);
    const vec3 c4 = vec3(52.17613981234068, -27.94360607168351, 12.94416944238394);
    const vec3 c5 = vec3(-50.76852536473588, 29.04658282127291, 4.23415299384598);
    const vec3 c6 = vec3(18.65570506591883, -11.48977351997711, -5.601961508734096);
    return c0 + t * (c1 + t * (c2 + t * (c3 + t * (c4 + t * (c5 + t * c6)))));
}

vec3 inferno(float t)
{
    const vec3 c0 = vec3(0.0002189403691192265, 0.001651004631001012, -0.01948089843709184);
    const vec3 c1 = vec3(0.1065134194856116, 0.5639564367884091, 3.932712388889277);
    const vec3 c2 = vec3(11.60249308247187, -3.972853965665698, -15.9423941062914);
    const vec3 c3 = vec3(-41.70399613139459, 17.43639888205313, 44.35414519872813);
    const vec3 c4 = vec3(77.162935699427, -33.40235894210092, -81.80730925738993);
    const vec3 c5 = vec3(-71.31942824499214, 32.62606426397723, 73.20951985803202);
    const vec3 c6 = vec3(25.13112622477341, -12.24266895238567, -23.07032500287172);
    return c0 + t * (c1 + t * (c2 + t * (c3 + t * (c4 + t * (c5 + t * c6)))));
}

// Six evenly spaced colour stops, Catmull-Rom interpolated: passes through every stop with no kinks
// (linear blends show visible creases in slow gradients, which video compression then exaggerates).
vec3 stops6(vec3 p[6], float t)
{
    t = clamp(t, 0.0, 1.0) * 5.0;
    int i = min(int(t), 4);
    float u = t - float(i);
    vec3 p0 = p[max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[min(i + 2, 5)];
    vec3 c = 0.5 * (2.0 * p1 + (p2 - p0) * u + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * u * u
                    + (3.0 * p1 - p0 - 3.0 * p2 + p3) * u * u * u);
    return clamp(c, 0.0, 1.0);
}

vec3 ice(float t)    // near-black navy -> deep blue -> cyan -> white
{
    return stops6(vec3[6](vec3(0.004, 0.012, 0.039), vec3(0.035, 0.110, 0.250), vec3(0.060, 0.300, 0.540),
                          vec3(0.150, 0.600, 0.810), vec3(0.620, 0.890, 0.960), vec3(1.000, 1.000, 1.000)), t);
}

vec3 ember(float t)  // black -> oxblood -> copper -> gold -> cream
{
    return stops6(vec3[6](vec3(0.012, 0.004, 0.000), vec3(0.180, 0.045, 0.010), vec3(0.490, 0.170, 0.025),
                          vec3(0.790, 0.440, 0.075), vec3(0.955, 0.765, 0.360), vec3(1.000, 0.970, 0.880)), t);
}

vec3 neon(float t)   // midnight -> violet -> hot pink -> cyan glow at the set
{
    return stops6(vec3[6](vec3(0.012, 0.008, 0.050), vec3(0.100, 0.045, 0.280), vec3(0.340, 0.080, 0.680),
                          vec3(0.840, 0.170, 0.640), vec3(1.000, 0.480, 0.700), vec3(0.560, 0.960, 1.000)), t);
}

vec3 ink(float t)    // paper -> warm greys -> sepia ink; the set itself is ink (see interiorColor)
{
    // Ends at a mid sepia, not black, so the ink-black set keeps a crisp edge against its halo.
    return stops6(vec3[6](vec3(0.965, 0.945, 0.905), vec3(0.940, 0.912, 0.860), vec3(0.870, 0.825, 0.745),
                          vec3(0.730, 0.660, 0.560), vec3(0.560, 0.475, 0.370), vec3(0.420, 0.335, 0.240)), t);
}

vec3 spectral(float t) // blue -> cyan -> gold -> orange -> crimson: no dark end, for colouring orbits by speed
{
    return stops6(vec3[6](vec3(0.100, 0.180, 0.850), vec3(0.100, 0.520, 0.950), vec3(0.200, 0.820, 0.860),
                          vec3(0.950, 0.880, 0.450), vec3(1.000, 0.500, 0.150), vec3(0.850, 0.100, 0.250)), t);
}

// Colour for points that never escape (the filled set itself).
vec3 interiorColor(int mode)
{
    if (mode == 9) return vec3(0.060, 0.045, 0.030); // ink: dark sepia, against the mid-tone halo
    return vec3(0.0);
}

// A palette as a function of a [0,1] value (escape ramp, or tone-mapped density in orbits_resolve.comp).
// Classic cycles once over the range here; colormap() below keeps its own escape-count cycling.
vec3 paletteRamp(float f, int mode)
{
    if (mode == 4) return 0.5 + 0.5 * cos(6.28318 * (vec3(0.00, 0.33, 0.67) + f));
    if (mode == 1) return mix(vec3(0.0), vec3(1.00, 0.66, 0.18), f);   // monochrome (amber)
    if (mode == 2) return clamp(viridis(f), 0.0, 1.0);
    if (mode == 3) return clamp(magma(f), 0.0, 1.0);
    if (mode == 5) return clamp(inferno(f), 0.0, 1.0);
    if (mode == 6) return ice(f);
    if (mode == 7) return ember(f);
    if (mode == 8) return neon(f);
    if (mode == 9) return ink(f);
    if (mode == 10) return spectral(f);
    return mix(vec3(0.10, 0.06, 0.30), vec3(1.00, 0.80, 0.30), f);     // 0 = indigo -> gold
}

// Map a smooth escape count to colour via the palette selected in flags.y.
vec3 colormap(float sn, int mode)
{
    if (mode == 4) // classic cycling rainbow (now fed the smooth count); colorScale/3 = 0.04 by default
        return 0.5 + 0.5 * cos(6.28318 * (vec3(0.00, 0.33, 0.67) + sn * colorScale / 3.0));

    float f = 1.0 - exp(-max(sn, 0.0) * colorScale); // non-cycling ramp -> [0,1)
    return paletteRamp(f, mode);
}
