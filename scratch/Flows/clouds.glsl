layout(local_size_x=64) in;
layout(std430,binding=0) buffer Samples { vec4 points[]; };
layout(std430,binding=1) buffer Bins { uvec4 light[]; };
layout(std430,binding=2) writeonly buffer Image { uint outPixel[]; };
uniform ivec2 res;
uniform vec3 view;
uniform vec4 P;
uniform int orbits, hits, variant, lag, warmup, offset;
uniform float dt, exposure, spin;
const float tau = 6.28318530718;

#ifdef SCATTER
void add(int i,float w,vec3 c) {
    uvec4 a=uvec4(256.*w*vec4(c,1.)+.5);
    atomicAdd(light[i].r,a.r);
    atomicAdd(light[i].g,a.g);
    atomicAdd(light[i].b,a.b);
    atomicAdd(light[i].a,a.a);
}
void plot(vec2 q,vec3 c) {
    vec2 uv=(q-view.xy)*(.5*float(res.y)/view.z)+.5*(vec2(res)-1.);
    if (!all(greaterThan(uv,vec2(-1))) || any(greaterThanEqual(uv,vec2(res)))) return;
    ivec2 ij=ivec2(floor(uv));
    int o=ij.y*res.x+ij.x;
    vec2 w=fract(uv);
    if(ij.y>=0){
        if(ij.x>=0) add(o,(1.-w.x)*(1.-w.y),c);
        if(ij.x<res.x-1) add(o+1,w.x*(1.-w.y),c);
    }
    if(ij.y<res.y-1){
        if(ij.x>=0) add(o+res.x,(1.-w.x)*w.y,c);
        if(ij.x<res.x-1) add(o+res.x+1,w.x*w.y,c);
    }
}
vec3 fireIce(float t) {
    t=clamp(t,0.,1.);
    vec3 a=mix(vec3(.23,.18,.99),vec3(.04,.94,.98),smoothstep(.0,.35,t));
    vec3 b=mix(vec3(1.,.69,.13),vec3(1.,.065,.16),smoothstep(.66,1.,t));
    return mix(a,b,smoothstep(.35,.66,t));
}
#endif

// DYNAMICS

void main(){
    int i=offset+int(gl_GlobalInvocationID.x);
#ifdef INTEGRATE
    if(i<orbits) generate(i);
#elif defined SCATTER
    if(i<orbits*hits) scatter(i);
#elif defined RESOLVE
    if(i>=res.x*res.y) return;
    vec4 m=vec4(light[i])/256.;
    // Narrow reconstruction filter for moving section points or a single thin return curve.
#ifdef ABC
    const bool smoothBins=true;
#else
    bool smoothBins=P.w==0.;
#endif
    if(smoothBins && i%res.x>0 && i%res.x<res.x-1 && i>=res.x && i<res.x*(res.y-1)) {
        vec4 sides=vec4(light[i-1]+light[i+1]+light[i-res.x]+light[i+res.x]);
        vec4 corners=vec4(light[i-1-res.x]+light[i+1-res.x]+light[i-1+res.x]+light[i+1+res.x]);
        m=.55*m+(.095*sides+.0175*corners)/256.;
    }
    vec3 ink=m.rgb/max(.001,m.a);
    float gain=log(1.+m.a*exposure);
    vec3 col=vec3(.007,.015,.04)+(1.-exp(-ink*gain*1.25));
    outPixel[i]=packUnorm4x8(vec4(col.bgr,1.));
#endif
}
