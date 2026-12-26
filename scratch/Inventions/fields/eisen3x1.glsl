// "3x+1" on the Eisenstein integers a+b w. Base t=1-w (norm 3): if t divides z, z/t. Otherwise (m z + u)/t with u in {+1,-1} (times
// the unit p4). m = p0 + p1 w. p2 colour, p3 cap.
ivec2 mul(ivec2 a,ivec2 b){ return ivec2(a.x*b.x-a.y*b.y,a.x*b.y+a.y*b.x-a.y*b.y); }
ivec2 divt(ivec2 z){ return ivec2(2*z.x-z.y,z.x+z.y)/3; }        // 1/(1-w) = (2+w)/3
float nrm(ivec2 z){ vec2 v=vec2(z); return v.x*v.x-v.x*v.y+v.y*v.y; }
ivec2 unit(int k){ k=imod(k,6); return k==0?ivec2(1,0):k==1?ivec2(1,1):k==2?ivec2(0,1):k==3?ivec2(-1,0):k==4?ivec2(-1,-1):ivec2(0,-1); }
ivec2 stepz(ivec2 z,ivec2 m,out int r){
  r=imod(z.x+z.y,3); if(r==0) return divt(z);
  z=mul(z,m); int c=imod(z.x+z.y,3);                              // unit(k) = (-1)^k mod t
  z+=unit(int(p[4])*2+(c==1?3:0)); if(imod(z.x+z.y,3)!=0) z+=ivec2(0,0);
  return divt(z);
}
vec3 field(vec2 q){
  vec2 f=vec2(q.x+q.y/sqrt(3.),q.y*2./sqrt(3.)); ivec2 z=ivec2(floor(f)); vec2 d=f-vec2(z); // nearest lattice point
  float bd=1e9; ivec2 bz=z; for(int j=0;j<2;++j)for(int i=0;i<2;++i){ ivec2 c=z+ivec2(i,j); vec2 e=vec2(float(c.x)-.5*float(c.y),float(c.y)*sqrt(.75))-q; if(dot(e,e)<bd){bd=dot(e,e);bz=c;} }
  z=bz; ivec2 m=ivec2(int(p[0]),int(p[1])); int cap=int(p[3]),n=0,r; bool esc=false;
  for(;n<cap && nrm(z)>30.;++n){ z=stepz(z,m,r); if(nrm(z)>4e16){esc=true;break;} }
  if(esc) return pal(9,float(n)/float(cap));
  int best=1<<30; for(int i=0;i<60;++i){ z=stepz(z,m,r); if(i>20){ int k=int(nrm(z))*4096+(z.x+20)*64+z.y+20; best=min(best,k);} }
  float h=rnd(uint(best)*7u+3u), t=float(n)/float(cap);
  if(p[2]<.5) return pal(8,t);
  if(p[2]<1.5) return hue(h)*(.25+.75*t);
  return pal(int(p[2]),fract(float(n)*.037+h*.3));
}
