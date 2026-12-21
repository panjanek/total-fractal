#define ABC
// ABC vector field on (R/2pi Z)^3. P=(A,B,C,section height in turns).
vec3 vel(vec3 q){
    return P.zxy*cos(q.yzx)+P.xyz*sin(q.zxy);
}
vec3 wrap(vec3 q) { return q-tau*round(q/tau); }
#ifdef INTEGRATE
void generate(int k){
    // Cover both crossing directions, including isolated islands.
    float u=(float(k)+.5)/float(orbits);
    vec3 q=tau*vec3(u,float(bitfieldReverse(uint(k)))/4294967296.,fract(float(k)*.618034));
    float path=0.;
    for(int j=0;j<hits;++j) {
        points[j*orbits+k]=vec4(q,path);
        for(int i=0;i<4;i++){
            vec3 a=vel(q), b=vel(q+.5*dt*a), c=vel(q+.5*dt*b), d=vel(q+dt*c);
            vec3 delta=(dt/6.)*(a+2.*(b+c)+d);
            q+=delta;
            path+=delta.z;
        }
        q=wrap(q);
    }
}
#elif defined SCATTER
void scatter(int i){
    if(i>=(hits-1)*orbits) return;
    vec3 q=points[i].xyz,d=wrap(points[i+orbits].xyz-q);
    float dz=tau*P.w-q.z;
    dz-=tau*round(dz/tau);
    bool up=d.z>0.;
    if(variant==0 && !up) return;
    if(variant==2 && up) return;
    if(!(up ? dz>=0. && dz<d.z : dz<=0. && dz>d.z)) return;
    // Refine the section hit on the cubic trajectory through these two states.
    vec3 a=vel(q)*(4.*dt),b=vel(q+d)*(4.*dt);
    vec3 c=3.*d-2.*a-b,e=a+b-2.*d;
    float s=dz/d.z;
    for(int j=0;j<3;j++)
        s=clamp(s+(dz-s*(a.z+s*(c.z+s*e.z)))/(a.z+s*(2.*c.z+s*3.*e.z)),0.,1.);
    vec3 hit=q+s*(a+s*(c+s*e));
    float wz=points[(hits-1)*orbits+(i%orbits)].w/(4.*dt*float(hits-1));
    float u=float(i%orbits)/float(orbits);
    float t=variant==0 ? .22+.46*wz : .5+.39*wz;
    if(variant==1) t=up ? .21 : .76;
    if(variant==3) t=u;
    if(variant==4) t=abs(vel(hit).z)*.5;
    if(variant==5) t=.5+.46*sin(tau*u*5.);
    vec3 ink=fireIce(t);
    vec2 p=hit.xy-tau*round((hit.xy-view.xy)/tau);
    float mx=view.z*(float(res.x)+2.)/float(res.y), my=view.z*(float(res.y)+2.)/float(res.y);
    for(float y=p.y-tau;y<=p.y+tau+.001;y+=tau)
    for(float x=p.x-tau;x<=p.x+tau+.001;x+=tau)
        if(abs(x-view.x)<mx && abs(y-view.y)<my) plot(vec2(x,y),ink);
}
#endif
