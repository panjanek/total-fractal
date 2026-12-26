// Roll a cube from the origin straight to the point. It tips over an edge at every grid line. Which way does it end up?
// A tip is a turn by p0 (degrees; 90 = a real die) about x or y. Colour by the orientation. p1: colour mode, p2 palette
vec4 qm(vec4 a,vec4 b){ return vec4(a.w*b.xyz+b.w*a.xyz+cross(a.xyz,b.xyz),a.w*b.w-dot(a.xyz,b.xyz)); }
vec3 rot(vec4 r,vec3 v){ return v+2.*cross(r.xyz,cross(r.xyz,v)+r.w*v); }
vec3 field(vec2 q){
  vec2 s=sign(q), a=abs(q); float h=radians(p[0])*.5; vec4 X=vec4(s.y*sin(h),0,0,cos(h)), Y=vec4(0,s.x*sin(h),0,cos(h)); // up tips about x
  vec4 r=vec4(0,0,0,1); int nx=0,ny=0; float ph=p[3];
  for(int i=0;i<4096;++i){
    float tx=(float(nx)+ph+.5)/a.x, ty=(float(ny)+ph+.5)/a.y; if(min(tx,ty)>1.) break;
    if(tx<ty){ ++nx; r=qm(Y,r);} else { ++ny; r=qm(X,r);} 
    if((i&31)==0) r=normalize(r);
  }
  vec3 u=rot(vec4(-r.xyz,r.w),vec3(0,0,1)), f=rot(vec4(-r.xyz,r.w),vec3(1,0,0));   // which body axis points up, which points east
  if(p[1]<.5) { return .5+.5*u; }
  if(p[1]<1.5) return pal(int(p[2]),.5+.5*dot(u,normalize(vec3(.31,.67,.67)))*.97+.015*f.x);
  return pal(int(p[2]),.5+.5*u.z);
}
