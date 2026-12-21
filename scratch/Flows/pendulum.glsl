// Absolute angles measured from the downward vertical. g = L1 = 1.
// P = m2/(m1+m2), L2, initial angular velocity of the second arm, display.
vec4 rhs(vec4 s) {
    float a = s.x-s.y;
    float c = cos(a), d = sin(a);
    // Solve the 2x2 mass matrix for (alpha1, L2*alpha2).
    float u = -sin(s.x) - P.x*P.y*s.w*s.w*d;
    float v = -sin(s.y) + s.z*s.z*d;
    vec2 acc = vec2(u-P.x*c*v, (v-c*u)/P.y)/(1.-P.x*c*c);
    return vec4(s.zw, acc);
}

vec3 field(vec2 q) {
    vec4 s = initial(q,vec4(q,0.,P.z));
    if (P.w==1.) s.y = mod(s.y+pi,2.*pi)-pi;
    for (int i=0; i<steps; i++) {
        float h = dt(i);
        vec4 a = rhs(s), b = rhs(s+.5*h*a), c = rhs(s+.5*h*b), d = rhs(s+h*c);
        vec4 next = s + (h/6.)*(a+2.*(b+c)+d);
        if (P.w==1. && abs(next.y)>=pi) {
            float frac = clamp((sign(next.y)*pi-s.y)/(next.y-s.y),0.,1.);
            float t = float(i)*stepSize+h*frac;
            float v = 1.-exp(-.095*t);
            return next.y>0. ? ice(v) : ember(v);
        }
        s = next;
    }
    if (P.w==1.) return vec3(.009,.014,.042);
    float v = .5+.5*cos(s.y);
    float u = .5+.5*sin(s.x);
    if (P.w==2.) {
        vec3 teal = stops6(vec3[6](vec3(.006,.015,.057),vec3(.01,.08,.19),vec3(.024,.23,.33),
            vec3(.04,.55,.57),vec3(.42,.85,.77),vec3(1.,.98,.83)),v);
        vec3 rose = stops6(vec3[6](vec3(.02,.012,.06),vec3(.19,.035,.16),vec3(.52,.06,.24),
            vec3(.91,.27,.25),vec3(.98,.64,.34),vec3(1.,.98,.83)),v);
        return mix(teal,rose,smoothstep(.22,.78,u))*(.78+.22*cos(s.x-s.y));
    }
    return mix(ice(v),ember(v),u);
}
