// Light past several extreme charged black holes at rest (Majumdar-Papapetrou): rays bend as in a medium of index U^2, U = 1+sum m/r.
// p0 holes, p1 ring radius, p2 mass, p3 yaw deg, p4 pitch deg, p5 distance, p6 layout (0 ring,1 cube/tetra,2 line), p7 palette, p8 sky mode
vec3 hole(int i,int n){
  float R=p[1]; if(p[6]<.5){ float a=TAU*float(i)/float(n)+PI*.5; return R*vec3(cos(a),sin(a),0.);} 
  if(p[6]<1.5){ if(n==4){ vec3 s=vec3(i<2?1.:-1.,(i&1)==0?1.:-1.,0.); s.z=s.x*s.y; return R*s/sqrt(3.);} return R*vec3((i&1)==0?1.:-1.,(i&2)==0?1.:-1.,(i&4)==0?1.:-1.)/sqrt(3.);} 
  return R*vec3(2.*float(i)/float(n-1)-1.,0.,0.);
}
vec3 field(vec2 q){
  int n=int(p[0]); float cy=cos(radians(p[3])),sy=sin(radians(p[3])),cp=cos(radians(p[4])),sp=sin(radians(p[4]));
  mat3 M=mat3(cy,0,-sy, 0,1,0, sy,0,cy)*mat3(1,0,0, 0,cp,sp, 0,-sp,cp);
  vec3 h[8]; for(int i=0;i<n;++i) h[i]=hole(i,n);
  vec3 x=M*vec3(0,0,-p[5]), d=M*normalize(vec3(q,1.8)); float m=p[2]; vec3 v; float len=0.; int near=0; float rm;
  { float U=1.; for(int i=0;i<n;++i) U+=m/length(x-h[i]); v=d*U*U; }
  float turn=0.; vec3 d0=d;
  for(int s=0;s<3000;++s){
    // leapfrog on H = (v^2 - U^4)/2
    rm=1e9; for(int i=0;i<n;++i){ float r=length(x-h[i]); if(r<rm){rm=r;near=i;} }
    if(rm<.02*m) break; float R=length(x); if(R>p[5]*1.6&&dot(x,v)>0.) break;
    float dt=.06*min(rm,1.5)/length(v); 
    vec3 y=x+.5*dt*v; float U=1.; vec3 g=vec3(0); for(int i=0;i<n;++i){ vec3 e=y-h[i]; float r=length(e); U+=m/r; g-=m*e/(r*r*r);} 
    v+=dt*2.*U*U*U*g; x=y+.5*dt*v; len+=dt*length(v);
  }
  if(rm<.02*m){ if(p[8]>.5) return pal(int(p[7]),.12+.76*(float(near)+.5)/float(n))*(.35+.65*exp(-.02*max(0.,len-p[5]))); return vec3(.008,.006,.02); }
  vec3 u=transpose(M)*normalize(v); float lon=atan(u.x,u.z), lat=asin(clamp(u.y,-1.,1.));
  float a=.5+.5*cos(lon*6.)*cos(lat*6.);
  vec3 c=pal(int(p[7]),.15+.75*(.5+.5*sin(lat*2.+lon)));
  float gx=abs(fract(lon*12./PI)-.5), gy=abs(fract(lat*12./PI)-.5); float line=smoothstep(.44,.5,max(gx,gy));
  c=mix(c,c*.12,smoothstep(.0,.02,(gx-.25)*(gy-.25))*.75);
  return c;
}
