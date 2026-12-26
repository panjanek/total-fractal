// Looking through a heap of glass marbles. p0 layers type: 4 = tetrahedron, 8 = cube corners, 6 = octahedron. p1 index, p2 yaw, p3 pitch, p4 distance, p5 gap factor, p6 palette, p7 mode
vec3 cen(int i,int n){ float g=p[5]; if(n==4){ vec3 s=vec3(i<2?1.:-1.,(i&1)==0?1.:-1.,0.); s.z=s.x*s.y; return g*s/sqrt(2.);} if(n==8) return g*vec3((i&1)==0?1.:-1.,(i&2)==0?1.:-1.,(i&4)==0?1.:-1.); vec3 e=vec3(0); e[i%3]=i<3?1.:-1.; return g*1.41421356*e; }
vec3 field(vec2 q){
  int n=int(p[0]); float cy=cos(radians(p[2])),sy=sin(radians(p[2])),cp=cos(radians(p[3])),sp=sin(radians(p[3])); mat3 M=mat3(cy,0,-sy,0,1,0,sy,0,cy)*mat3(1,0,0,0,cp,sp,0,-sp,cp);
  vec3 x=M*vec3(0,0,-p[4]),d=M*normalize(vec3(q,2.4)); int in_=-1,k=0; float len=0.; float eta=p[1];
  for(;k<120;++k){
    if(in_>=0){ vec3 c=cen(in_,n),e=x-c; float b=dot(e,d),t=-2.*b; x+=t*d; len+=t; vec3 nn=normalize(x-c); vec3 r=refract(d,-nn,eta); if(dot(r,r)<.5) d=reflect(d,nn); else { d=normalize(r); in_=-1; } }
    else { float best=1e9; int bi=-1; for(int i=0;i<n;++i){ vec3 e=x-cen(i,n); float b=dot(e,d),D=b*b-dot(e,e)+1.; if(D<=0.) continue; float t=-b-sqrt(D); if(t>1e-4&&t<best){best=t;bi=i;} } if(bi<0) break; x+=best*d; vec3 nn=normalize(x-cen(bi,n)); if(p[7]>.5) d=reflect(d,nn); else { d=normalize(refract(d,nn,1./eta)); in_=bi; } }
  }
  if(k==120) return vec3(1,.97,.9); vec3 u=transpose(M)*d; if(k==0) return pal(int(p[6]),.06+.05*q.y); float lon=atan(u.x,u.z)/TAU,lat=asin(clamp(u.y,-1.,1.))/PI;
  return palc(int(p[6]),lon+.5*lat+.25)*(.45+.55*smoothstep(-.3,.6,cos(lat*TAU*2.)*cos(lon*TAU*3.)));
}
