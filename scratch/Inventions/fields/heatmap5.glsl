// R. Schwartz's projective heat map on pentagons, in two flag invariants. Colour: steps until the pentagon is (projectively) regular.
vec3 field(vec2 q){
  dvec2 z=dvec2(q); const double g=0.6180339887498949LF; int k=0; int cap=int(p[0]); double d=1.;
  for(;k<cap;++k){
    double x=z.x,y=z.y,xy=x*y,s=xy*xy-6.*xy;
    double A=s-x+6.,B=s-y+6.;
    z=dvec2((xy*y+2.*xy-3.)*A/((xy*y+4.*xy+x-y-5.)*B),(xy*x+2.*xy-3.)*B/((xy*x+4.*xy+y-x-5.)*A));
    d=max(abs(z.x-g),abs(z.y-g)); if(d<1e-4LF) break;
    double d2=max(abs(z.x+1./g),abs(z.y+1./g)); if(d2<1e-4LF) break;
  }
  bool star=max(abs(z.x+1./g),abs(z.y+1./g))<1e-3LF;
  if(k==cap) return vec3(.01,.01,.03);
  float t=float(k)-log2(max(1e-12,float(-log(float(max(d,1e-12LF))))))*0.;
  return pal(int(star?p[2]:p[1]),fract(t*p[3]));
}
