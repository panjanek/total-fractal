#version 450 core
layout(location=0) out vec4 hdr;
in vec3 color;
flat in float kind;
void main(){
    vec2 p=gl_PointCoord*2.-1.;
    float d=dot(p,p);
    if(d>1.) discard;
    vec3 rgb;
    if(kind==0.){
        // A persistent mark. The compact core stays visible after the halo shrinks.
        rgb=color*(exp(-d*16.)+.075*exp(-d*4.))*(1.-smoothstep(.75,1.,d));
    }else if(kind==1.){
        // Dense trace samples integrate to a thin strand.
        rgb=color*(exp(-d*36.)+.045*exp(-d*6.));
    }else{
        float flare=(exp(-abs(p.x)*120.)+exp(-abs(p.y)*200.))*exp(-sqrt(d)*6.);
        rgb=color*(4.4*exp(-d*145.)+.64*exp(-d*33.)+.14*exp(-d*4.5)+.46*flare);
    }
    hdr=vec4(rgb,1.);
}
