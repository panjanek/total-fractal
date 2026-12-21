// theta'' + drag * theta' + sin(theta) = torque + A cos(omega*t+phase).
// q.y is amplitude. Frequency uses xScale around the view centre.
uniform float xScale;
vec2 rate(vec2 s, float f) { return vec2(s.y, f-P.x*s.y-sin(s.x)); }
vec3 field(vec2 q) {
    float w = view.x+xScale*(q.x-view.x), A=q.y;
    if (w < .15 || A < 0.) return vec3(.014,.02,.036);
    int n = int(ceil(2.*pi/(w*stepSize)));
    int cycles = int(round(duration)), warm = int(P.z*cycles);
    float h = (2.*pi)/(float(n)*w);
    vec2 s = vec2(0.);
    float signedTravel=0., absoluteTravel=0., turns2=0.;
    float phase=2.*pi*P.w, da=2.*pi/float(n);
    for(int k=0;k<cycles;++k) {
        float old=s.x, f0=P.y+A*cos(phase);
        for(int i=0;i<n;++i) {
            float fm=P.y+A*cos(phase+da*(float(i)+.5));
            float f1=P.y+A*cos(phase+da*float(i+1));
            vec2 a=rate(s,f0), b=rate(s+.5*h*a,fm), c=rate(s+.5*h*b,fm), d=rate(s+h*c,f1);
            vec2 ds=(h/6.)*(a+2.*(b+c)+d);
            s+=ds;
            if(k>=warm) absoluteTravel+=abs(ds.x);
            f0=f1;
        }
        float delta=(s.x-old)/(2.*pi);
        if(k>=warm) {
            signedTravel+=delta;
            turns2+=delta*delta;
        }
        s.x-=2.*pi*round(s.x/(2.*pi));
    }
    float invN=1./float(cycles-warm);
    float rot=signedTravel*invN, travel=absoluteTravel*invN/(2.*pi);
    float wander=sqrt(max(0.,turns2*invN-rot*rot));
    if(variant==5){
        float u=abs(rot);
        vec3 quiet=mix(vec3(.016,.012,.05),vec3(.18,.10,.26),1.-exp(-.39*travel));
        float a=fract((u-1.)*.25)*4.;
        vec3 teal=vec3(.025,.55,.60),peach=vec3(1.,.51,.19);
        vec3 pale=vec3(.97,.83,.57),lilac=vec3(.51,.32,.71);
        vec3 c=mix(teal,peach,smoothstep(0.,1.,a));
        c=mix(c,pale,smoothstep(1.,2.,a));
        c=mix(c,lilac,smoothstep(2.,3.,a));
        c=mix(c,teal,smoothstep(3.,4.,a));
        if(rot<0.) c=vec3(.92,.24,.31);
        float value=(.65+.35*cos(2.*pi*rot))*(1.-.44*exp(-.44*travel));
        return mix(quiet,c*value,smoothstep(.02,.85,u))+.12*min(1.,wander);
    }
    if(variant==3 || variant==4){
        // Resolve distinct spin-locked bands. Direction is encoded by a second ramp.
        float u=abs(rot);
        float work=1.-exp(-.65*travel);
        vec3 quiet=mix(vec3(.012,.009,.054),vec3(.29,.146,.34),work);
        float wave=.5-.5*cos(1.7*u-.74);
        float band=.22+.58*wave;
        vec3 c=rot<0. ? ember(band) : ice(band);
        if(variant==4) {
            float phase=(rot>0. ? 1. : -1.)*u*.99;
            c=mix(vec3(.066,.32,.49),vec3(.51,.89,.83),smoothstep(-.85,.5,cos(phase-1.6)));
            c=mix(c,vec3(1.,.51,.19),smoothstep(-.15,.88,cos(phase+2.6)));
        }
        float value=(.78+.22*cos(2.*pi*rot))*(.50+.50*work);
        return mix(quiet,c*value,smoothstep(.04,.9,u))+.17*min(1.,wander);
    }
    if(variant==1) {
        float u=abs(rot);
        vec3 band=.5+.5*cos(u*2.35+vec3(-2.2,-4.,-5.67));
        band*=band;
        if(rot<0.) band=band.brg;
        vec3 quiet=mix(vec3(.006,.009,.025),vec3(.105,.18,.26),1.-exp(-travel*.6));
        vec3 ink=mix(quiet,band,smoothstep(.03,.86,u));
        return (ink+.14*min(1.,wander))*(.62+.36*cos(2.*pi*rot)) + .15*min(1.,wander);
    }
    if(variant==2) {
        float u=abs(rot);
        float f0=1.-exp(-.65*travel);
        vec3 quiet=mix(vec3(.01,.015,.03),vec3(.2,.19,.32),f0);
        float t=1.-exp(-u*.47);
        float shade=.42+.55*t+.10*cos(2.*pi*rot);
        vec3 c=rot<0. ? ice(shade) : ember(shade);
        return mix(quiet,c,smoothstep(.03,1.,u))*(.62+.38*f0)+vec3(.04,.18,.18)*min(1.,wander);
    }
    float f=1.-exp(-.86*abs(rot));
    vec3 lock=rot<0. ? ice(.23+.81*f) : ember(.23+.81*f);
    vec3 swing=mix(vec3(.006,.015,.055),vec3(.39,.20,.53),1.-exp(-.62*travel));
    swing+=vec3(.14,.20,.12)*min(1.,wander);
    return mix(swing,lock,smoothstep(.01,.65,abs(rot)));
}
