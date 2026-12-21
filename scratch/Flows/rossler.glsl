// P = a, b, central c, half-width of the c interval.
// Detect maxima from positive-to-negative crossings of the time derivative.
#ifdef INTEGRATE
vec3 rhs(vec3 s,float c) { return vec3(-s.y-s.z,s.x+P.x*s.y,P.y+s.z*(s.x-c)); }
float watch(vec3 s) { return variant==1 || variant==5 ? s.x : (variant==2 ? s.y : s.z); }
void generate(int k){
    float u=(float(k)+.5)/float(orbits);
    float c=P.z+P.w*(2.*u-1.);
    float phi=tau*float(bitfieldReverse(uint(k)))/4294967296.;
    vec3 s=vec3((1.+4.*fract(float(k)*.618034))*vec2(cos(phi),sin(phi)),.05);
    vec3 f=rhs(s,c);
    int peaks=0, j=0;
    vec4 history=vec4(0.), times=vec4(0.);
    int n=int(float(hits+warmup+lag+2)*8./dt);
    for(int i=0;i<n;++i){
        vec3 b=rhs(s+.5*dt*f,c),d=rhs(s+.5*dt*b,c),e=rhs(s+dt*d,c);
        vec3 t=s+(dt/6.)*(f+2.*(b+d)+e);
        if(!(dot(t,t)<1e6)) break;
        vec3 g=rhs(t,c);
        float l=watch(f),r=watch(g);
        if(l>0. && r<=0.){
            peaks++;
            if(peaks<=warmup) { s=t; f=g; continue; }
            // Evaluate the cubic Hermite interpolant near the root.
            float a=l/(l-r), v=1.-a;
            float peak=watch(s)*v*v*(1.+2.*a)+watch(t)*a*a*(3.-2.*a)+dt*a*v*(l*v-r*a);
            float now=(float(i)+a)*dt;
            if(peaks>warmup+lag) {
                points[j*orbits+k]=vec4(history[lag-1],peak,(now-times[lag-1])/float(lag),u);
                if(++j==hits) return;
            }
            history=vec4(peak,history.xyz); times=vec4(now,times.xyz);
        }
        s=t; f=g;
    }
    for(;j<hits;++j) points[j*orbits+k]=vec4(-1.,-1.,-1.,0.);
}
#elif defined SCATTER
void scatter(int i) {
    vec4 p=points[i];
    if(p.z<0.) return;
    float t=.5+.38*(p.z-5.8);
    if(variant>=4) t=p.w;
    vec2 q=variant==3 ? vec2(p.x,p.z) : p.xy;
    // Orthographic turntable. Depth encodes feedback c across the sampled interval.
    if(spin!=0. && P.w>0.) {
        float angle=tau*spin;
        q.x=view.x+cos(angle)*(q.x-view.x)+sin(angle)*1.45*view.z*(2.*p.w-1.);
    }
    plot(q,fireIce(t));
}
#endif
