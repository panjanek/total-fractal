// Outer billiards: the ball flies round the OUTSIDE of a polygon, jumping through its right-hand tangent corner to the same distance beyond.
// p0 corners, p1 cap, p2 palette, p3 colour cycles, p4 kite parameter (>0: a kite instead of a regular polygon), p5 0 period, 1 reach
vec3 field(vec2 q){
  int n=int(p[0]),cap=int(p[1]); dvec2 v[12]; if(p[4]>0.){ n=4; v[0]=dvec2(0,1);v[1]=dvec2(-1,0);v[2]=dvec2(0,-1);v[3]=dvec2(p[4],0);} else for(int i=0;i<n;++i) v[i]=dvec2(cis(TAU*float(i)/float(n)+PI*.5));
  bool in_=true; dvec2 z=dvec2(q),z0=z; for(int i=0;i<n;++i){ dvec2 a=v[i],b=v[i+1<n?i+1:0],e=b-a,d=z-a; if(e.x*d.y-e.y*d.x<0.) in_=false; } if(in_) return vec3(.95,.92,.85);
  int k=0; double far=0.; for(;k<cap;){ int j=0; for(int i=1;i<n;++i){ dvec2 a=v[j]-z,b=v[i]-z; if(a.x*b.y-a.y*b.x<0.) j=i; } z=2.*v[j]-z; ++k; far=max(far,dot(z,z)); if((k&1)==0||(n&1)==1){ dvec2 e=z-z0; if(dot(e,e)<1e-12LF) break; } }
  if(k==cap) return vec3(1.,.985,.93);
  return pal(int(p[2]),fract((p[5]>.5?.5*log(float(far)):log(float(k)))*p[3]+p[6]));
}
