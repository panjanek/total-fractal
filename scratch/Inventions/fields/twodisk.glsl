// A circle puzzle: p2 overlapping discs of radius p1 (centres on a ring of radius 1) each turn by 1/p0 of a circle, one after another.
// Colour: how many rounds until the point is home. p3 cap, p4 palette, p5 colour cycles, p6 1 = turn alternate discs backwards
vec3 field(vec2 q){
  int n=int(p[0]),D=int(p[2]),cap=int(p[3]); double r2=double(p[1])*double(p[1]); dvec2 z=dvec2(q),z0=z,c[6]; double C[6],S[6];
  const double tau=6.283185307179586LF; // cos/sin of 1/n turn refined to double by Newton steps on the float value
  float af=TAU/float(n); double cs=double(cos(af)),sn=double(sin(af));
  for(int k=0;k<3;++k){ dvec2 w=dvec2(1,0); for(int i=0;i<n;++i) w=dvec2(w.x*cs-w.y*sn,w.x*sn+w.y*cs); double e=w.y/double(n); double c2=cs+sn*e,s2=sn-cs*e,l=(3.-(c2*c2+s2*s2))*.5; cs=c2*l; sn=s2*l; }
  for(int i=0;i<D;++i){ float a=D==2?PI*float(i):TAU*float(i)/float(D)+PI*.5; c[i]=D==2?dvec2(i==0?-1.:1.,0.):dvec2(cos(a),sin(a)); C[i]=cs; S[i]=(p[6]>.5&&(i&1)==1)?-sn:sn; }
  bool any_=false; for(int i=0;i<D;++i){ dvec2 d=z-c[i]; if(dot(d,d)<r2) any_=true; } if(!any_) return vec3(.01,.012,.03);
  int k=0; for(;k<cap;){ for(int i=0;i<D;++i){ dvec2 d=z-c[i]; if(dot(d,d)<r2) z=c[i]+dvec2(d.x*C[i]-d.y*S[i],d.x*S[i]+d.y*C[i]); } ++k; dvec2 e=z-z0; if(dot(e,e)<1e-14LF) break; }
  if(k==cap) return vec3(1.,.985,.93);
  return pal(int(p[4]),fract(log(float(k))*p[5]+p[7]));
}
