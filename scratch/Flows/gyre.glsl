// Driven double gyre, 0<x<2, 0<y<1. P = excursion, stream amplitude, period, start phase (turns).
// Integrate a particle and the derivative of its flow map, Y' = Dv Y.
struct State { vec2 q; mat2 Y; };
State rhs(State s, float a) {
    float x = s.q.x;
    float f = x + a*x*(x-2.), fx = 1.+2.*a*(x-1.);
    vec2 loc = pi*vec2(f,s.q.y), sn = sin(loc), cs = cos(loc);
    float k = pi*P.y, cc = cs.x*cs.y*fx, ssxy = sn.x*sn.y;
    vec2 v = k*vec2(-sn.x*cs.y, cs.x*sn.y*fx);
    mat2 J = (pi*k)*mat2(-cc, 2.*a/pi*cs.x*sn.y-ssxy*fx*fx, ssxy, cc);
    return State(v,J*s.Y);
}
State stepBy(State s, State v, float h) {
    return State(s.q+h*v.q,s.Y+h*v.Y);
}
float drive(float t) { return P.x*sin((2.*pi)*(P.w+t/P.z)); }
float ftle(vec2 q,float dir) {
    State s = State(q,mat2(1.));
    float l = drive(0.);
    for(int i=0; i<steps; i++) {
        float t = dir*(float(i)*stepSize), h=dir*dt(i);
        float m = drive(t+.5*h), r = drive(t+h);
        State a = rhs(s,l), b = rhs(stepBy(s,a,.5*h),m);
        State c = rhs(stepBy(s,b,.5*h),m), d = rhs(stepBy(s,c,h),r);
        s.q += (h/6.)*(a.q+2.*(b.q+c.q)+d.q);
        s.Y += (h/6.)*(a.Y+2.*(b.Y+c.Y)+d.Y);
        l = r;
    }
    // Largest eigenvalue of Y^T Y.
    vec2 a=s.Y[0], b=s.Y[1];
    float aa=dot(a,a), bb=dot(b,b);
    float lambda = .5*(aa+bb+length(vec2(aa-bb,2.*dot(a,b))));
    return .5*log(max(lambda,1.))/duration;
}

vec3 field(vec2 q) {
    if (q.x<0. || q.y<0. || q.x>2. || q.y>1.) return vec3(.005,.008,.024);
    float fw = ftle(q,1.), bw = ftle(q,-1.);
    vec3 c = ice(smoothstep(.025,.43,fw)), d = ember(smoothstep(.025,.43,bw));
    c = vec3(c.r,mix(c.g,c.b,.19),c.b);
    d = vec3(d.r,d.g*.87,d.b*.86+.075*d.r);
    return 1.-(1.-c)*(1.-d);
}
