// Stroboscopic section of x'' + delta*x' - x + x^3 = A cos(omega*t).
// P = A (half-width for the bifurcation diagram), omega, delta, phase in turns.
layout(local_size_x=128) in;
layout(std430,binding=0) buffer Samples { vec2 points[]; };
layout(std430,binding=5) buffer Density { uint counts[]; };
uniform int orbits, hits, steps, warmup, offset;
uniform ivec2 res;
uniform vec3 view;
uniform vec4 P;
const float tau = 6.28318530718;

float amplitude(int k) {
#ifdef BIFURCATION
    return view.x+P.x*(2.*(float(k)+.5)/float(orbits)-1.);
#else
    return P.x;
#endif
}
vec2 rhs(vec2 s, float drive) {
    return vec2(s.y, s.x*(1.-s.x*s.x)-P.z*s.y+drive);
}
vec2 advance(vec2 s, float amp, int n, float phase) {
    float dp = phase*tau/float(n), h=dp/P.y;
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

#ifdef INTEGRATE
void main() {
    int k = offset+int(gl_GlobalInvocationID.x);
    if(k>=orbits) return;
    float a=amplitude(k);
    vec2 s = vec2(3.2*((float(k)+.5)/float(orbits)-.5),
                  2.*(float(bitfieldReverse(uint(k)))/4294967296.-.5));
#ifdef BIFURCATION
    // Adjacent amplitudes should still explore both starting wells.
    s.x = 3.2*(float(uint(k)*2654435769u)/4294967296.-.5);
#endif
    for (int i=-warmup; i<hits; ++i) {
        s = advance(s,a,steps,1.);
        if (i>=0) points[i*orbits+k] = s;
    }
}
#else
void splat(int i, float w) {
    atomicAdd(counts[i],uint(256.*w+.5));
}
void main() {
    int i = offset+int(gl_GlobalInvocationID.x);
    if (i>=orbits*hits) return;
    vec2 s=points[i];
    if (steps>0 && P.w>0.) s=advance(s,amplitude(i%orbits),int(ceil(P.w*float(steps))),P.w);
#ifdef BIFURCATION
    s = vec2(view.x+view.z*float(res.x)/float(res.y)*(2.*(float(i%orbits)+.5)/float(orbits)-1.),s.x);
#endif
    vec2 uv = (s-view.xy)*(.5*float(res.y)/view.z)+.5*(vec2(res)-1.);
    if (!all(greaterThanEqual(uv,vec2(0))) || any(greaterThanEqual(uv,vec2(res-1)))) return;
    ivec2 ij=ivec2(uv);
    int o=ij.y*res.x+ij.x;
    vec2 w=fract(uv);
    splat(o,(1.-w.x)*(1.-w.y));
    splat(o+1,w.x*(1.-w.y));
    splat(o+res.x,(1.-w.x)*w.y);
    splat(o+res.x+1,w.x*w.y);
}
#endif
