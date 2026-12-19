// The map (x, y) -> (x', y') on the GPU: one step and its Jacobian. The shader loader defines MAP_N (the
// coefficient count), MAP_DEGREE and MAP_DEGREE_F (the degree as a float literal) for the map family the
// program is built for (MapFamily.GlslDefines). Coefficients come in blocks of rising degree, so the
// quadratic terms are always a[0..11]:
//   x' = a1 + a2 x + a3 y + a4 x^2 + a5 x y + a6 y^2   [cubic: + a13 x^3 + a14 x^2 y + a15 x y^2 + a16 y^3]
//   y' = a7 + a8 x + a9 y + a10 x^2 + a11 x y + a12 y^2 [cubic: + a17 x^3 + a18 x^2 y + a19 x y^2 + a20 y^3]
// The term order matches MapFamily.Step and MapFamily.Jacobian (CPU), and a quadratic program does the
// arithmetic the shaders did before there were families, in the same order. (The GPU compiler may still
// fuse it a little differently: orbits' stretch colouring moved 2 pixels by one level.)
//
// Smooth escape counts divide by escapeLogDegree(): far out, |z| grows like |z|^degree per step.

vec2 mapStep(float a[MAP_N], float x, float y)
{
    float nx = a[0] + a[1] * x + a[2] * y + a[3] * x * x + a[4] * x * y + a[5] * y * y;
    float ny = a[6] + a[7] * x + a[8] * y + a[9] * x * x + a[10] * x * y + a[11] * y * y;
#if MAP_DEGREE >= 3
    nx += a[12] * x * x * x + a[13] * x * x * y + a[14] * x * y * y + a[15] * y * y * y;
    ny += a[16] * x * x * x + a[17] * x * x * y + a[18] * x * y * y + a[19] * y * y * y;
#endif
    return vec2(nx, ny);
}

// The Jacobian at (x, y): (dx'/dx, dx'/dy, dy'/dx, dy'/dy).
vec4 mapJacobian(float a[MAP_N], float x, float y)
{
    float j11 = a[1] + 2.0 * a[3] * x + a[4] * y;
    float j12 = a[2] + a[4] * x + 2.0 * a[5] * y;
    float j21 = a[7] + 2.0 * a[9] * x + a[10] * y;
    float j22 = a[8] + a[10] * x + 2.0 * a[11] * y;
#if MAP_DEGREE >= 3
    j11 += 3.0 * a[12] * x * x + 2.0 * a[13] * x * y + a[14] * y * y;
    j12 += a[13] * x * x + 2.0 * a[14] * x * y + 3.0 * a[15] * y * y;
    j21 += 3.0 * a[16] * x * x + 2.0 * a[17] * x * y + a[18] * y * y;
    j22 += a[17] * x * x + 2.0 * a[18] * x * y + 3.0 * a[19] * y * y;
#endif
    return vec4(j11, j12, j21, j22);
}

// J v at (x, y): a tangent vector carried through one step.
vec2 mapJacobianTimes(float a[MAP_N], vec2 v, float x, float y)
{
    vec4 j = mapJacobian(a, x, y);
    return vec2(j.x * v.x + j.y * v.y, j.z * v.x + j.w * v.y);
}

// The log of the degree that smooth escape counts divide by, at the escape point (x, y). Quadratic maps: log 2.
// Cubic maps: the local degree log|f(z)| / log|z| from one more step, between 1.5 and 3 - a map whose cubic
// terms are small (a quadratic map lifted to cubic, a morph's start) still grows like |z|^2 at the bailout,
// and dividing by log 3 there left seams between the escape bands.
#if MAP_DEGREE >= 3
float escapeLogDegree(float a[MAP_N], float x, float y)
{
    vec2 f = mapStep(a, x, y);
    float d = log(dot(f, f)) / log(x * x + y * y);
    return log(clamp(d, 1.5, MAP_DEGREE_F));
}
#else
#define escapeLogDegree(a, x, y) log(MAP_DEGREE_F)
#endif
