// All three-note chords: x,y = the two intervals above the root, in octaves. Roughness of 3 notes x p0 partials (Plomp-Levelt, Sethares).
// p1: 0 roughness, 1 where the chord slides to if every note moves to reduce roughness. p2 palette, p3 gain, p4 rolloff, p5 steps, p6 rate
float rough(float f1,float f2,float a){ float s=.24/(.0207*min(f1,f2)+18.96), d=abs(f2-f1)*s; return a*(exp(-3.5*d)-exp(-5.75*d)); }
float drough(float f1,float f2,float a){ // d/dlog2 f2 with f1 fixed
  float lo=min(f1,f2),s=.24/(.0207*lo+18.96),df=f2-f1,d=abs(df)*s; float g=a*(-3.5*exp(-3.5*d)+5.75*exp(-5.75*d)); return g*sign(df)*s*f2*.6931; }
float total(vec2 q){ int K=int(p[0]); float f[3]=float[3](261.6,261.6*exp2(q.x),261.6*exp2(q.y)),r=0.;
  for(int i=0;i<3;++i)for(int j=i+1;j<3;++j)for(int a=1;a<=K;++a)for(int b=1;b<=K;++b) r+=rough(f[i]*float(a),f[j]*float(b),pow(p[4],float(a+b-2))); return r; }
vec2 grad(vec2 q){ int K=int(p[0]); float f[3]=float[3](261.6,261.6*exp2(q.x),261.6*exp2(q.y)); vec3 g=vec3(0);
  for(int i=0;i<3;++i)for(int j=i+1;j<3;++j)for(int a=1;a<=K;++a)for(int b=1;b<=K;++b){ float A=pow(p[4],float(a+b-2)); g[j]+=drough(f[i]*float(a),f[j]*float(b),A); g[i]+=drough(f[j]*float(b),f[i]*float(a),A);} 
  return g.yz-g.x; }
vec3 field(vec2 q){
  if(p[1]<.5) return pal(int(p[2]),1.-exp(-p[3]*total(q)));
  vec2 z=q; for(int i=0;i<int(p[5]);++i){ vec2 g=grad(z); z-=p[6]*(1.-.97*float(i)/p[5])*g/(1.+length(g)*4.); }
  float d=length(z-q); uvec2 c=uvec2(ivec2(round(z*48.)+400.)); float r=total(z);
  vec3 col=pal(int(p[2]),.15+.8*rnd(c.x*131u+c.y*7919u));
  return col*(.35+.65*exp(-d*9.));
}
