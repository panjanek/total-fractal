// Planar circular restricted three-body problem in rotating coordinates.
// Separation, total GM and angular speed are 1. P = mass fraction, vx0, vy0, collision radius.
vec2 gravity(vec2 r) {
    float u = inversesqrt(dot(r,r));
    return -r*(u*u*u);
}

vec4 rhs(vec4 s) {
    vec2 r = s.xy+vec2(P.x,0);
    vec2 g = mix(gravity(r),gravity(r-vec2(1,0)),P.x);
    return vec4(s.zw, s.xy + 2.*vec2(s.w,-s.z) + g);
}
vec3 impact(bool left,vec2 normal,float t) {
    float light = .5+.5*dot(normal,vec2(-.6,.8));
    float shade = .08+.59*(1.-exp(-.21*t))+.32*light;
    return left ? ember(shade) : ice(shade);
}

vec3 field(vec2 q) {
    vec4 s = initial(q,vec4(q,P.yz));
    float t = 0.;
    for (int i=0; i<steps*32; ++i) {
        vec2 r = s.xy+vec2(P.x,0);
        float a = length(r), b = length(r-vec2(1,0));
        float nearR = min(a,b);
        float level = 1.-exp(-.21*t);
        if (nearR <= P.w) return impact(a<b,(a<b ? r : r-vec2(1,0))/P.w,t);
        if (dot(s.xy,s.xy)>16.) return .82*neon(.68*level);
        if (t >= duration) return vec3(.006,.011,.036);

        // Shrink the step in proportion to the local orbital time near either mass.
        float scale = nearR/.32;
        float h = min(duration-t,stepSize*min(1.,scale*sqrt(scale)));
        vec4 k1 = rhs(s), k2 = rhs(s+.5*h*k1), k3 = rhs(s+.5*h*k2), k4 = rhs(s+h*k3);
        vec4 ds = (h/6.)*(k1+2.*(k2+k3)+k4);
        // Intersect the short chord with the nearest disc, including grazing passes.
        // For these radii a step close enough to hit cannot reach the other disc.
        if (nearR < 1.4*P.w) {
            vec2 v = a<b ? r : r-vec2(1,0);
            float A = dot(ds.xy,ds.xy), B = dot(v,ds.xy), C = dot(v,v)-P.w*P.w;
            float disc = B*B-A*C;
            if (B<0. && disc>=0.) {
                float u = C/(-B+sqrt(disc));
                if (u<=1.) return impact(a<b,(v+u*ds.xy)/P.w,t+u*h);
            }
        }
        s += ds;
        t += h;
    }
    return vec3(0,1,0); // diagnostic for exhausted step budget
}
