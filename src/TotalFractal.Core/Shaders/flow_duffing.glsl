// Stroboscopic section of x'' + delta*x' - x + x^3 = A cos(omega*t).
// In bifurcation mode driveRange is the half-width around view.x.
uniform float driveRange, omega, damping, samplePhase;
uniform bool bifurcation;
layout(local_size_x=128) in;
// std430 pads the counter to eight bytes to align the vec2 array.
layout(std430,binding=0) buffer Samples { uint failures; vec2 points[]; };
layout(std430,binding=5) buffer Density { uint counts[]; };
uniform int orbits, hits, steps, warmup, offset;
uniform ivec2 res;
uniform vec3 view;
const float tau = 6.28318530718;

bool valid(vec2 s) {
    if (!any(isnan(s)) && !any(isinf(s))) return true;
    atomicAdd(failures,1u);
    return false;
}

float amplitude(int k) {
    if (bifurcation) return view.x+driveRange*(2.*(float(k)+.5)/float(orbits)-1.);
    return driveRange;
}
vec2 rhs(vec2 s, float drive) {
    return vec2(s.y, s.x*(1.-s.x*s.x)-damping*s.y+drive);
}
vec2 advance(vec2 s, float amp, int n, float phase) {
    float dp = phase*tau/float(n), h=dp/omega;
    float f0 = amp;
    for (int i=0; i<n; i++) {
        float fm = amp*cos((float(i)+.5)*dp);
        float f1 = amp*cos((float(i)+1.)*dp);
        vec2 a = rhs(s,f0), b = rhs(s+.5*h*a,fm);
        vec2 c = rhs(s+.5*h*b,fm), d = rhs(s+h*c,f1);
        s += (h/6.)*(a+2.*(b+c)+d);
        f0 = f1;
    }
    return s;
}
