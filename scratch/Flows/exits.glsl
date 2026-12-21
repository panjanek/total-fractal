// Henon-Heiles above the saddle. At x=0, choose the positive momentum root.
// q=(y,py), P.x=E. Kick-drift-kick with a fixed step until the final partial step.
vec2 force(vec2 r) { return vec2(-r.x*(1.+2.*r.y),-r.y-r.x*r.x+r.y*r.y); }
vec3 field(vec2 q) {
    float px2 = 2.*P.x-dot(q,q)+(2./3.)*q.x*q.x*q.x;
    vec3 dark = vec3(.006,.003,.022);
    if (px2<0.) return dark;
    vec2 r = vec2(0,q.x), v = vec2(sqrt(px2),q.y);
    vec2 f = force(r);
    for(int i=0;i<steps;i++) {
        float h=dt(i);
        v += (.5*h)*f;
        r += h*v;
        f = force(r);
        v += (.5*h)*f;
        if(dot(r,r)>9.) {
            float k = .08+.91*(1.-exp(-.085*(float(i)*stepSize+h)));
            if (r.y>0.) return ice(k);
            return r.x>0. ? ember(k) : neon(k);
        }
    }
    return dark;
}
