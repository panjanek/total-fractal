// Start point of parameter-plane views (included by coeffs.comp and plane.comp).
#include "map.glsl"
//
// A parameter-plane picture iterates every pixel's map from one start point. The Mandelbrot set uses the
// critical point z = 0 of z^2 + c: every attracting cycle attracts it, so "does the critical orbit stay
// bounded" tells whether the map has a bounded attractor. A general quadratic map of the plane has a
// critical curve, det J(x, y) = 0, a conic. Its centre (where grad det J = 0) is the natural
// generalisation: for z^2 + c it is z = 0, for z^2 + bz + c it is -b/2, and otherwise it is the point the
// map contracts most. Each pixel uses its own map's centre, as the Mandelbrot set does. When the conic
// has no centre (det J linear or constant), the origin. Maps of higher degree use the centre of their
// quadratic part's conic for now: the origin for z^3 + c and for odd-symmetric maps.
vec2 criticalPoint(float a[MAP_N])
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
