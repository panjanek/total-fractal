// Two players learn rock-paper-scissors by multiplicative weights with learning rate p0. The plane: player one's first leanings (logits); player two starts at p1,p2.
// Colour: who is where when one of them is sure (weight > 1-1e-p4) and how long it took. p3 palette, p5 tie bonus, p6 cap, p7 stripes
vec3 soft(vec2 u){ vec3 e=vec3(u,0.); e-=max(e.x,max(e.y,e.z)); e=exp(e); return e/(e.x+e.y+e.z); }
vec3 field(vec2 q){
  vec2 u=vec2(q.x*1.1547-q.y*0.+q.y*.57735,q.y*1.1547),v=vec2(p[1],p[2]); u=vec2(q.x+q.y*.57735,q.y*1.1547); int n=0,cap=int(p[6]); float w=0.; vec3 x,y;
  for(;n<cap;++n){ x=soft(u);y=soft(v); vec3 A=p[5]*y+y.zxy-y.yzx, B=-p[5]*x+x.zxy-x.yzx; u+=p[0]*(A.xy-A.z); v+=p[0]*(B.xy-B.z); w=max(max(x.x,max(x.y,x.z)),0.); if(w>1.-pow(10.,-p[4])) break; }
  int a=x.x>x.y?(x.x>x.z?0:2):(x.y>x.z?1:2), b=y.x>y.y?(y.x>y.z?0:2):(y.y>y.z?1:2);
  if(n==cap) return vec3(1,.97,.9);
  return pal(int(p[3]),(float(a*3+b)+.5)/9.)*(.62+.38*cos(float(n)*p[7]));
}
