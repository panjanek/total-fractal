#version 450 core
// Every field file defines vec3 field(vec2 q): the colour (display space) of the plane point q.
layout(local_size_x=8,local_size_y=8) in;
layout(std430,binding=0) buffer Image { uint outPixel[]; };
layout(std430,binding=1) readonly buffer Data { float data[]; };
layout(std430,binding=2) readonly buffer Lut { uint lut[]; };
uniform ivec2 res, offsetPx;
uniform int ss, dataCount;
uniform vec3 view;
uniform float p[16];
const float PI=3.14159265358979, TAU=6.28318530717959;
vec3 lutAt(int i){ uint c=lut[i]; return vec3(float((c>>16)&255u),float((c>>8)&255u),float(c&255u))/255.; }
vec3 pal(int id,float t){ t=clamp(t,0.,1.)*1023.; int i=min(int(t),1022); return mix(lutAt(id*1024+i),lutAt(id*1024+i+1),t-float(i)); }
vec3 palc(int id,float t){ t=fract(t)*2.; return pal(id,t<1.?t:2.-t); }           // there and back
vec3 hue(float t){ return .5+.5*cos(TAU*(t+vec3(0.,.33,.67))); }
uint hash(uint x){ x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; x^=x>>16; return x; }
float rnd(uint x){ return float(hash(x)>>8)/16777216.; }
vec2 cmul(vec2 a,vec2 b){ return vec2(a.x*b.x-a.y*b.y,a.x*b.y+a.y*b.x); }
vec2 cdiv(vec2 a,vec2 b){ return vec2(dot(a,b),a.y*b.x-a.x*b.y)/dot(b,b); }
vec2 cis(float t){ return vec2(cos(t),sin(t)); }
int imod(int a,int m){ int r=a%m; return r<0?r+m:r; }
vec3 field(vec2 q);
void main(){
  ivec2 ij=ivec2(gl_GlobalInvocationID.xy)+offsetPx;
  if(any(greaterThanEqual(ij,res))) return;
  vec3 rgb=vec3(0);
  for(int j=0;j<ss;++j) for(int i=0;i<ss;++i){
    vec2 uv=vec2(ij)+(vec2(i,j)+.5)/float(ss);
    vec3 c=field(view.xy+(2.*uv-vec2(res))*(view.z/float(res.y)));
    if(any(isnan(c))||any(isinf(c))) c=vec3(1,0,1);
    c=clamp(c,0.,1.); rgb+=c*c;
  }
  outPixel[ij.x+ij.y*res.x]=packUnorm4x8(vec4(sqrt(rgb.bgr)/float(ss),1.));
}
