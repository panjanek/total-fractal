// Binary of total GM = separation = angular frequency = 1. At entry the
// rotating and inertial coordinates agree. Softened gravity near primaries.
const float R=4.;
vec2 gravity(vec2 r){
    float u=inversesqrt(dot(r,r)+P.z*P.z);
    return -r*(u*u*u);
}
vec4 rhs(vec4 s){
    vec2 r=s.xy+vec2(P.x,0);
    vec2 g=mix(gravity(r),gravity(r-vec2(1,0)),P.x);
    return vec4(s.zw,s.xy+2.*vec2(s.w,-s.z)+g);
}
vec3 display(vec4 s,float t,float angle,float t0){
    // Inertial relative deflection and delay versus the same chord in free flight.
    vec2 v=s.zw+vec2(-s.y,s.x);
    float def=atan(v.y,v.x)+t-angle;
    float delay=t-t0;
    float f=.5+.5*delay/(1.1+abs(delay));
    if (mod(P.w,3.)>1.5) return f>.5 ? ember(.09+(f-.5)*1.8) : ice(.09+(.5-f)*1.8);
    if (variant==1) {
        // A cyclic ramp with matched ends at the angle wrap.
        float phase=fract(def/(2.*pi)+.08);
        vec3 sea=vec3(.008,.045,.12);
        vec3 c=mix(sea,vec3(.064,.55,.69),smoothstep(0.,.20,phase));
        c=mix(c,vec3(.99,.97,.68),smoothstep(.2,.40,phase));
        c=mix(c,vec3(.97,.28,.085),smoothstep(.40,.58,phase));
        c=mix(c,vec3(.35,.028,.23),smoothstep(.58,.78,phase));
        c=mix(c,sea,smoothstep(.78,1.,phase));
        if(mod(P.w,3.)>.5) return c;
        return c*(.48+.52*f)+vec3(.36,.44,.55)*pow(f,5.);
    }
    vec3 c=.5+.5*cos(def+vec3(.2,2.1,4.2));
    c=mix(vec3(.04,.12,.19),c*c,.93);
    if(mod(P.w,3.)>.5) return .06+.92*c;
    return mix(.28+.70*f,1.,.04)*c+vec3(.62,.67,.68)*pow(f,4.);
}
vec3 field(vec2 q) {
    // At P.w >= 3, q.y is launch speed and P.y is a fixed impact parameter.
    float b=P.w>=3. ? P.y : q.y;
    float speed=P.w>=3. ? q.y : P.y;
    if(abs(b)>=R || speed<=0.) return vec3(0);
    float chord=sqrt(R*R-b*b);
    vec2 dir=vec2(cos(q.x),sin(q.x));
    vec2 pos=-chord*dir+b*vec2(-dir.y,dir.x);
    vec4 s=vec4(pos,speed*dir+vec2(pos.y,-pos.x));
    float t=0.;
    for(int i=0;i<steps*24;i++){
        vec2 r=s.xy+vec2(P.x,0.), rr=r-vec2(1.,0.);
        float d=sqrt(min(dot(r,r),dot(rr,rr))+P.z*P.z);
        float qd=d/.4;
        float h=min(duration-t,stepSize*min(1.,qd*sqrt(qd)));
        vec4 a=rhs(s),u=rhs(s+.5*h*a),v=rhs(s+.5*h*u),w=rhs(s+h*v);
        vec4 ds=(h/6.)*(a+2.*(u+v)+w);
        vec2 next=s.xy+ds.xy;
        if(dot(next,next)>=R*R && dot(next,s.zw+ds.zw)>0.){
            float A=dot(ds.xy,ds.xy),B=dot(s.xy,ds.xy),C=dot(s.xy,s.xy)-R*R;
            float f=clamp((-B+sqrt(max(0.,B*B-A*C)))/A,0.,1.);
            return display(s+f*ds,t+f*h,q.x,2.*chord/speed);
        }
        s+=ds;
        t+=h;
        if(t>=duration) return vec3(.009,.013,.028);
    }
    return vec3(0,1,0);
}
