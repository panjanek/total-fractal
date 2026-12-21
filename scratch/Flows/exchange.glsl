// H=(p1^2+p2^2+x^2+w^2*y^2)/2 + beta*(x^4+y^4)/4 + coupling*x^2*y^2/2.
// Split the interaction energy equally when measuring each site's share.
vec2 force(vec2 x,vec2 w2) { return -x*(w2+P.y*x*x+P.x*x.yx*x.yx); }
vec2 energy(vec2 x,vec2 v,vec2 w2) {
    return .5*(v*v+x*x*(w2+.5*P.y*x*x+.5*P.x*x.yx*x.yx));
}
vec3 field(vec2 q) {
    vec4 s=initial(q,vec4(q,0.,0.));
    vec2 x=s.xy, v=s.zw, w2=vec2(1.,P.z*P.z);
    vec2 E=energy(x,v,w2);
    float invE=1./max(1e-12,E.x+E.y), start=E.y*invE;
    float share=start, duty=0., mean=0., peak=0.;
    // Fourth-order symmetric composition of three kick-drift-kick steps.
    const float a=1.35120719196, b=1.-2.*a;
    vec2 acc=force(x,w2);
    for(int i=0;i<steps;i++){
        float h=dt(i);
        v+=.5*a*h*acc;
        x+=a*h*v;
        v+=.5*(1.-a)*h*force(x,w2);
        x+=b*h*v;
        v+=.5*(1.-a)*h*force(x,w2);
        x+=a*h*v;
        acc=force(x,w2);
        v+=.5*a*h*acc;
        E=energy(x,v,w2);
        share=E.y*invE;
        duty+=h*smoothstep(-.03,.03,(E.y-E.x)*invE);
        mean+=h*share;
        peak=max(peak,abs(share-start));
    }
    if (P.w>2.5) return magma(pow(clamp(peak,0.,1.),.74));
    float fraction=P.w>1.5 ? mean/duration : (P.w>.5 ? duty/duration : share);
    float t=2.*clamp(fraction,0.,1.)-1.;
    vec3 col=t>0. ? ice(.075+.91*pow(t,.70)) : ember(.075+.91*pow(-t,.70));
    return col;
}
