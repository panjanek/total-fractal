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
//   runs from the centre of the quadratic part's conic and from the origin, and the end point where
//   |det J| is smaller - the more critical one - wins (ends outside |z| < 10 do not count; if both do, the
//   quadratic part's centre). z = 0 for z^3 + c and for odd maps, near it for maps near them; for a
//   quadratic map with small cubic terms, near its conic's centre. (From the quadratic centre alone,
//   maps near z^3 + c whose small quadratic part has a far-off centre ended on far stationary points
//   with large det J, and their slices came out empty.)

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

vec2 criticalPoint(float a[MAP_N])
{
    vec2 z0 = conicCentre(a);
    vec2 za = stationaryPoint(a, z0), zb = stationaryPoint(a, vec2(0.0));
    bool oka = dot(za, za) < 100.0, okb = dot(zb, zb) < 100.0; // also false for NaN
    if (okb && (!oka || absDetJacobian(a, zb) < absDetJacobian(a, za)))
        return zb;
    return oka ? za : z0;
}
#else
#define criticalPoint conicCentre
#endif
