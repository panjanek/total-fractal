// "3x+1" on the Gaussian integers. Base b=2+i (norm 5): if b divides z, z -> z/b. Otherwise z -> (m z + u)/b with
// the one unit u in {1,i,-1,-i} that makes it divisible. p0,p1: multiplier m. p2: colour variant. p3: steps cap. p4 cells/unit
ivec2 mul(ivec2 a,ivec2 b){ return ivec2(a.x*b.x-a.y*b.y,a.x*b.y+a.y*b.x); }
ivec2 divb(ivec2 z){ return ivec2(2*z.x+z.y,2*z.y-z.x)/5; }
ivec2 stepz(ivec2 z,ivec2 m,out int r){
  r=imod(z.x-2*z.y,5); if(r==0) return divb(z);
  z=mul(z,m); int c=imod(-(z.x-2*z.y),5);                       // units mod b: 1->1, i->3, -1->4, -i->2
  z+= c==1?ivec2(1,0): c==3?ivec2(0,1): c==4?ivec2(-1,0): ivec2(0,-1);
  return divb(z);
}
vec3 field(vec2 q){
  ivec2 z=ivec2(floor(q+.5)), m=ivec2(int(p[0]),int(p[1])); int cap=int(p[3]),n=0,r; float arg=0.,lg=log(length(vec2(z))+1.);
  float mx=length(vec2(z));
  for(;n<cap && dot(vec2(z),vec2(z))>40.;++n){ z=stepz(z,m,r); mx=max(mx,length(vec2(z))); if(mx>2e8) break; }
  if(mx>2e8) return pal(9,float(n)/float(cap));
  // which cycle? its smallest member under a fixed order
  int best=1<<30; for(int i=0;i<60;++i){ z=stepz(z,m,r); if(i>20){ int k=(z.x*z.x+z.y*z.y)*4096+(z.x+20)*64+z.y+20; best=min(best,k);} }
  float h=rnd(uint(best)*7u+3u), t=float(n)/float(cap);
  if(p[2]<.5) return pal(8,t);
  if(p[2]<1.5) return hue(h)*(.25+.75*t);
  return pal(int(p[2]),fract(float(n)*.037+h*.3));
}
