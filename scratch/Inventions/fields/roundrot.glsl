// A rotation done in integers: (x,y) -> (floor(L x) - y, x), L = 2 cos(2 pi p0). Colour: how long the lattice point takes to come home.
// Whether every point comes home is an open problem. p1 cap, p2 palette, p3 cycles, p4 0 period 1 extent
vec3 field(vec2 q){
  ivec2 z0=ivec2(floor(q+.5)), z=z0; double L=2.*double(cos(TAU*p[0])); if(p[5]!=0.) L=double(p[5]);
  int cap=int(p[1]),n=0; float mx=0.;
  for(;n<cap;){ z=ivec2(int(floor(L*double(z.x)))-z.y,z.x); ++n; mx=max(mx,length(vec2(z))); if(z==z0) break; }
  if(n==cap) return vec3(0.02,0.02,.04);
  if(p[4]>.5) return pal(int(p[2]),fract(log(mx+1.)*p[3]));
  return pal(int(p[2]),fract(log(float(n))*p[3]));
}
