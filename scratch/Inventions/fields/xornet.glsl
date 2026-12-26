// A 2-2-1 tanh network learns XOR by plain gradient descent (with momentum p2). p0 mode: 0 pixel = two starting weights; 1 pixel = (rate, momentum)
// p1 rate, p3 steps, p4 palette, p5 seed, p6 spread. Colour: which of the equivalent solutions it lands in, shaded by loss
vec3 field(vec2 q){
  float w[9],v[9],g[9]; uint s=uint(p[5])*977u; for(int i=0;i<9;++i){ w[i]=(rnd(s+uint(i))*2.-1.)*p[6]; v[i]=0.; }
  float lr=p[1],mo=p[2]; if(p[0]<.5){ w[0]=q.x; w[3]=q.y; } else { lr=q.x; mo=q.y; if(lr<0.||mo<0.||mo>=1.) return vec3(.02); }
  float L=0.,acc=0.; int T=int(p[3]); int k=0;
  for(;k<T;++k){
    for(int i=0;i<9;++i) g[i]=0.; L=0.;
    for(int e=0;e<4;++e){ float a=(e&1)==0?-1.:1., b=(e&2)==0?-1.:1., t=-a*b;
      float h=tanh(w[0]*a+w[1]*b+w[2]), m=tanh(w[3]*a+w[4]*b+w[5]), o=tanh(w[6]*h+w[7]*m+w[8]), d=(o-t); L+=d*d*.25;
      float D=d*(1.-o*o)*.5, H=D*w[6]*(1.-h*h), M=D*w[7]*(1.-m*m);
      g[0]+=H*a; g[1]+=H*b; g[2]+=H; g[3]+=M*a; g[4]+=M*b; g[5]+=M; g[6]+=D*h; g[7]+=D*m; g[8]+=D; }
    for(int i=0;i<9;++i){ v[i]=mo*v[i]-lr*g[i]; w[i]+=v[i]; }
    acc+=L; if(L<.004) break; if(isnan(L)) return vec3(0);
  }
  int id=(w[0]>0.?1:0)|(w[1]>0.?2:0)|(w[3]>0.?4:0)|(w[4]>0.?8:0)|(w[6]>0.?16:0)|(w[7]>0.?32:0);
  float t=float(k)/float(T);
  if(p[7]>.5) return pal(int(p[4]),fract(log(acc+1.)*p[8]));
  if(L>.05) return vec3(.02,.02,.05)+.25*pal(1,L);
  return pal(int(p[4]),.12+.85*rnd(uint(id)*31u+5u))*(1.-.75*sqrt(t));
}
