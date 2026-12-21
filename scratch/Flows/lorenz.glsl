// P = rho, fixed y0, fraction of x0 added to y0, display
vec3 rhs(vec3 s) {
    return vec3(10.*(s.y-s.x), s.x*(P.x-s.z)-s.y, s.x*s.y-(8./3.)*s.z);
}

vec3 field(vec2 q) {
    vec3 s = initial(q,vec4(q.x, P.y+P.z*q.x, q.y, 0.)).xyz;
    float sum = 0.;
    for (int i=0; i<steps; i++) {
        float h = dt(i);
        vec3 a = rhs(s), b = rhs(s+.5*h*a), c = rhs(s+.5*h*b), d = rhs(s+h*c);
        sum += h*(s.x+(h/6.)*(a.x+b.x+c.x));
        s += (h/6.)*(a+2.*(b+c)+d);
    }
    float x = P.w>0. ? 2.*sum/duration : s.x;
    float t = pow(clamp(abs(x)/17.,0.,1.),.78);
    return x>0. ? ember(t) : ice(t);
}
