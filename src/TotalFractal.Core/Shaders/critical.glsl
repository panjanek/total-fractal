// Start point of parameter-plane views (included by coeffs.comp and plane.comp).
#include "map.glsl"
//
// A parameter-plane picture iterates every pixel's map from one start point. The Mandelbrot set uses the
// critical point z = 0 of z^2 + c: every attracting cycle attracts it, so "does the critical orbit stay
// bounded" tells whether the map has a bounded attractor. A general map of the plane has a critical
// curve, det J(x, y) = 0, and its centre - where grad det J = 0 - is the natural generalisation. Each
// pixel uses its own map's centre, as the Mandelbrot set does.
//   Quadratic maps: det J is a conic, its centre has a closed form (conicCentre). For z^2 + c it is z = 0,
//   for z^2 + bz + c it is -b/2, and otherwise it is the point the map contracts most. When the conic has
//   no centre (det J linear or constant), the origin.
//   Cubic maps: det J is a quartic with up to nine stationary points. Newton's method on grad det J = 0
//   runs from the centre of the quadratic part's conic, from the origin, from eight points on a ring of
//   radius 0.5 around it, and from the two roots of f' of the complex cubic f(z) = A0 + A1 z + A2 z^2 +
//   A3 z^3 nearest to the map (exact for complex maps such as z^3 + Az + B or a degree morph, where the
//   ring misses a far second critical point or ends on the saddle between the two). The first critical
//   point c1 is the end inside |z| < 10 where |det J| is smallest - the most critical:
//     - of the first two starts the origin wins only if strictly more critical;
//     - a ring end wins only if clearly more critical (|det J| below half, and by 1e-5).
//   Ties keep the earlier start, so neighbouring pixels choose alike: complex maps' critical points all
//   have det J = 0. c1 is z = 0 for z^3 + c and odd maps, near it for maps near them, near the conic's
//   centre for a quadratic map with small cubic terms, and +-sqrt(-A/3) for z^3 + Az + B (the first two
//   starts end on the saddle z = 0 there). From the quadratic centre alone, maps near z^3 + c whose small
//   quadratic part has a far-off centre ended on far stationary points, and their slices came out empty.
//   The second critical point c2 is the most critical end at least 0.05 from c1 and inside the escape
//   radius (|z| < 1000). When there is none and the complex cubic's second root is out there or at
//   infinity (A3 -> 0: quadratic maps, the start of a degree morph), c2 is a point at |z| = 1000, whose
//   orbit escapes at once - the limit of a critical point running off. Otherwise c2 = c1 (the points
//   have merged, as in z^3 + c). plane.comp's two-tone slices draw both.

// The centre of the conic det J = 0 of the map's quadratic part (the whole map, for quadratic maps).
vec2 conicCentre(float a[MAP_N])
{
    // The Jacobian's entries as c + p x + q y.
    float c11 = a[1], p11 = 2.0 * a[3], q11 = a[4];
    float c12 = a[2], p12 = a[4], q12 = 2.0 * a[5];
    float c21 = a[7], p21 = 2.0 * a[9], q21 = a[10];
    float c22 = a[8], p22 = a[10], q22 = 2.0 * a[11];
    // det J = A x^2 + B x y + C y^2 + D x + E y + const
    float A = p11 * p22 - p12 * p21;
    float B = p11 * q22 + q11 * p22 - p12 * q21 - q12 * p21;
    float C = q11 * q22 - q12 * q21;
    float D = p11 * c22 + c11 * p22 - p12 * c21 - c12 * p21;
    float E = q11 * c22 + c11 * q22 - q12 * c21 - c12 * q21;
    float det = 4.0 * A * C - B * B;
    float s = abs(A) + abs(B) + abs(C);
    if (!(abs(det) > 1.0e-6 * s * s))
        return vec2(0.0);
    vec2 z = vec2(B * E - 2.0 * C * D, B * D - 2.0 * A * E) / det; // [2A B; B 2C] z = -(D, E)
    return dot(z, z) < 1.0e4 ? z : vec2(0.0);
}

#if MAP_DEGREE >= 3
// A Jacobian entry c + p x + q y + r x^2 + s x y + t y^2 at z: (value, d/dx, d/dy) and (d2/dx2, d2/dxdy, d2/dy2).
void jacobianJet(float c, float p, float q, float r, float s, float t, vec2 z, out vec3 f, out vec3 f2)
{
    f = vec3(c + p * z.x + q * z.y + r * z.x * z.x + s * z.x * z.y + t * z.y * z.y,
             p + 2.0 * r * z.x + s * z.y,
             q + s * z.x + 2.0 * t * z.y);
    f2 = vec3(2.0 * r, s, 2.0 * t);
}

// The same for a product f g.
void jetProduct(vec3 f, vec3 f2, vec3 g, vec3 g2, out vec3 h, out vec3 h2)
{
    h = vec3(f.x * g.x, f.y * g.x + f.x * g.y, f.z * g.x + f.x * g.z);
    h2 = vec3(f2.x * g.x + 2.0 * f.y * g.y + f.x * g2.x,
              f2.y * g.x + f.y * g.z + f.z * g.y + f.x * g2.y,
              f2.z * g.x + 2.0 * f.z * g.z + f.x * g2.z);
}

// Newton's method for grad det J = 0 from z: 12 steps, each at most 0.5 long.
vec2 stationaryPoint(float a[MAP_N], vec2 z)
{
    for (int k = 0; k < 12; ++k)
    {
        vec3 f11, s11, f12, s12, f21, s21, f22, s22, d1, e1, d2, e2;
        jacobianJet(a[1], 2.0 * a[3], a[4], 3.0 * a[12], 2.0 * a[13], a[14], z, f11, s11);
        jacobianJet(a[2], a[4], 2.0 * a[5], a[13], 2.0 * a[14], 3.0 * a[15], z, f12, s12);
        jacobianJet(a[7], 2.0 * a[9], a[10], 3.0 * a[16], 2.0 * a[17], a[18], z, f21, s21);
        jacobianJet(a[8], a[10], 2.0 * a[11], a[17], 2.0 * a[18], 3.0 * a[19], z, f22, s22);
        jetProduct(f11, s11, f22, s22, d1, e1);
        jetProduct(f12, s12, f21, s21, d2, e2);
        vec2 g = d1.yz - d2.yz;  // grad det J
        vec3 h = e1 - e2;        // its Hessian (xx, xy, yy)
        float det = h.x * h.z - h.y * h.y;
        if (!(abs(det) > 1.0e-7 * dot(h, h)))
            break;               // flat (z^3 + c at 0) or degenerate: stay
        vec2 st = vec2(h.z * g.x - h.y * g.y, h.x * g.y - h.y * g.x) / det;
        float l = length(st);
        z -= l > 0.5 ? st * (0.5 / l) : st;
    }
    return z;
}

float absDetJacobian(float a[MAP_N], vec2 z)
{
    vec4 j = mapJacobian(a, z.x, z.y);
    return abs(j.x * j.w - j.y * j.z);
}

// The ring of further Newton starts: radius 0.5 around the origin, every 45 degrees.
const vec2 CRITICAL_RING[8] = vec2[8](vec2(0.5, 0.0), vec2(0.353553, 0.353553), vec2(0.0, 0.5), vec2(-0.353553, 0.353553),
                                      vec2(-0.5, 0.0), vec2(-0.353553, -0.353553), vec2(0.0, -0.5), vec2(0.353553, -0.353553));

vec2 cmul(vec2 p, vec2 q) { return vec2(p.x * q.x - p.y * q.y, p.x * q.y + p.y * q.x); }
vec2 cdiv(vec2 p, vec2 q) { return vec2(p.x * q.x + p.y * q.y, p.y * q.x - p.x * q.y) / dot(q, q); }
vec2 csqrt(vec2 z)
{
    float r = length(z);
    return vec2(sqrt(max(0.5 * (r + z.x), 0.0)), (z.y < 0.0 ? -1.0 : 1.0) * sqrt(max(0.5 * (r - z.x), 0.0)));
}

// The roots of f' = A1 + 2 A2 z + 3 A3 z^2 for the complex cubic f nearest to the map (least squares over
// its coefficients). r1 is the root that runs off to infinity as A3 -> 0; returns true when it is beyond
// |z| = 1000 (r1 is then not set).
bool derivativeRoots(float a[MAP_N], out vec2 r1, out vec2 r2)
{
    vec2 a1 = vec2(a[1] + a[8], a[7] - a[2]) * 0.5;
    vec2 a2 = vec2(a[3] - a[5] + 2.0 * a[10], a[9] - 2.0 * a[4] - a[11]) / 6.0;
    vec2 a3 = vec2(a[12] - 3.0 * a[14] + 3.0 * a[17] - a[19], a[15] + a[16] - 3.0 * a[13] - 3.0 * a[18]) / 20.0;
    vec2 s = csqrt(cmul(a2, a2) - 3.0 * cmul(a3, a1));
    if (dot(a2, s) < 0.0)
        s = -s;
    vec2 q = -(a2 + s);                     // the larger of -(A2 +- s): no cancellation
    r2 = dot(q, q) > 1.0e-30 ? cdiv(a1, q) : vec2(0.0);
    r1 = vec2(0.0);
    if (dot(q, q) >= 9.0e6 * dot(a3, a3))   // |r1| = |q| / |3 A3| >= 1000
        return true;
    r1 = cdiv(q, 3.0 * a3);
    return false;
}

// Is an end with |det J| = d clearly more critical than one with b?
bool moreCritical(float d, float b)
{
    return d < 0.5 * b - 1.0e-5;
}

void criticalPoints(float a[MAP_N], out vec2 c1, out vec2 c2)
{
    vec2 z0 = conicCentre(a), r1, r2;
    bool far = derivativeRoots(a, r1, r2);
    vec2 ends[12];
    float dets[12], near[12];   // |det J| at the ends inside |z| < 1000 / inside |z| < 10; -1: no end (also NaN)
    ends[0] = stationaryPoint(a, z0);
    ends[1] = stationaryPoint(a, vec2(0.0));
    for (int k = 0; k < 8; ++k)
        ends[k + 2] = stationaryPoint(a, CRITICAL_RING[k]);
    ends[10] = stationaryPoint(a, r2);
    ends[11] = far ? vec2(1.0e4) : stationaryPoint(a, r1);
    for (int k = 0; k < 12; ++k)
    {
        float r = dot(ends[k], ends[k]);
        dets[k] = r < 1.0e6 ? absDetJacobian(a, ends[k]) : -1.0;
        near[k] = r < 100.0 ? dets[k] : -1.0;
    }
    int best = near[0] >= 0.0 ? 0 : -1;
    if (near[1] >= 0.0 && (best < 0 || near[1] < near[0]))
        best = 1;
    for (int k = 2; k < 12; ++k)
        if (near[k] >= 0.0 && (best < 0 || moreCritical(near[k], near[best])))
            best = k;
    c1 = best < 0 ? z0 : ends[best];
    int second = -1;
    for (int k = 0; k < 12; ++k)
        if (dets[k] >= 0.0 && distance(ends[k], c1) > 0.05 && (second < 0 || moreCritical(dets[k], dets[second])))
            second = k;
    c2 = second >= 0 ? ends[second] : far ? vec2(-1000.0, 0.0) : c1;
}

vec2 criticalPoint(float a[MAP_N])
{
    vec2 c1, c2;
    criticalPoints(a, c1, c2);
    return c1;
}
#else
#define criticalPoint conicCentre
#endif
