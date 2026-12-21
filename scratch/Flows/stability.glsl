// Duffing parameter plane q=(drive frequency, amplitude). P = damping, x0, v0, warmup fraction.
// Evolve a tangent (dx,dv) to initial state at fixed drive phase, using the same RK4 stages.
vec4 rhs(vec4 s, float drive) {
    return vec4(s.y,s.x*(1.-s.x*s.x)-P.x*s.y+drive,s.w,(1.-3.*s.x*s.x)*s.z-P.x*s.w);
}

vec3 field(vec2 q) {
    vec4 s = vec4(P.yz,1,0);
    float elapsed=0., gain=0., f0=q.y;
    int warm = int(P.w*float(steps));
    for (int i=0; i<steps; i++) {
        float h=dt(i), t=float(i)*stepSize;
        float fm=q.y*cos(q.x*(t+h*.5)), f1=q.y*cos(q.x*(t+h));
        vec4 a=rhs(s,f0), b=rhs(s+.5*h*a,fm), c=rhs(s+.5*h*b,fm), d=rhs(s+h*c,f1);
        s += (h/6.)*(a+2.*(b+c)+d);
        f0=f1;
        if ((i+1)%8==0 || i+1==warm || i==steps-1) {
            float stretch = length(s.zw);
            if (!(stretch>0.)) return vec3(1,0,1);
            s.zw /= stretch;
            if (i>=warm) gain += log(stretch);
        }
        if (i>=warm) elapsed += h;
    }
    float rate=gain/elapsed;
    return rate<0. ? ice(1.-smoothstep(0.,.55*P.x,-rate))
                   : ember(1.-smoothstep(0.,.26,rate));
}
