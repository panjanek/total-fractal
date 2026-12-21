// Damped particle in three softened wells. P = drag, height, central spring, initial vx.
const vec2 m0 = vec2(0,1), m1 = vec2(-.86602540378,-.5), m2 = vec2(.86602540378,-.5);
vec2 well(vec2 r) {
    float inv = inversesqrt(dot(r,r)+P.y*P.y);
    return -r*(inv*inv*inv);
}
vec4 rhs(vec4 s) {
    vec2 g = well(s.xy-m0)+well(s.xy-m1)+well(s.xy-m2);
    return vec4(s.zw,g-P.x*s.zw-P.z*s.xy);
}

vec3 field(vec2 q) {
    vec4 s = initial(q,vec4(q,P.w,0));
    // At a tie for closest, all distances in the plane are at least sqrt(3)/2.
    // Once below this lower bound on boundary potential, damping rules out a switch.
    float barrier = -3.*inversesqrt(.75+P.y*P.y);
    for (int i=0; i<=steps; ++i) {
        vec2 a=s.xy-m0, b=s.xy-m1, c=s.xy-m2;
        vec3 inv = inversesqrt(vec3(dot(a,a),dot(b,b),dot(c,c))+P.y*P.y);
        float E = .5*(dot(s.zw,s.zw)+P.z*dot(s.xy,s.xy))-dot(inv,vec3(1));
        if (E<barrier) {
            float t = min(duration,float(i)*stepSize);
            float v = .17+.82*(1.-exp(-.36*P.x*t));
            if (inv.x>max(inv.y,inv.z)) return ember(v);
            if (inv.y>inv.z) {
                vec3 rgb = ice(v);
                return vec3(rgb.r,mix(rgb.g,rgb.b,.5),rgb.b*.94);
            }
            return magma(v);
        }
        if (i==steps) break;
        float h=dt(i);
        vec4 k1 = rhs(s), k2 = rhs(s+.5*h*k1), k3 = rhs(s+.5*h*k2), k4 = rhs(s+h*k3);
        s += (h/6.)*(k1+2.*(k2+k3)+k4);
    }
    return vec3(.005,.007,.023);
}
