// Tiling billiards: light through a tiling by copies of one triangle with refractive index -1 at every edge. Folded up, a ray is a
// point on a circle cut in arcs (a,b,1-a-b): each arc is flipped in place, then the circle turns by p1. Colour: steps to close.
// p0: 0 triangle parameters (barycentric picture), 1 (turn, start) for the fixed arcs p2,p3. p4 cap, p5 palette, p6 x0, p7 scale
vec3 field(vec2 q){
  double a,b,t=double(p[1]),x0=double(p[6]);
  if(p[0]<.5){ b=double(q.y/(sqrt(3.)*.5)); a=double(q.x)-b*.5LF+.5LF-0.0LF; if(a<0.||b<0.||a+b>1.) return vec3(.01,.012,.03); }
  else { a=double(p[2]); b=double(p[3]); t=double(q.x); x0=fract(double(q.y)); }
  double x=x0; int cap=int(p[4]),n=0; double w=0.;
  for(;n<cap;){
    double s = x<a ? a : x<a+b ? a+a+b : a+b+1.; x=s-x+t; x-=floor(x); ++n;
    if((n&1)==0 && abs(x-x0)<1e-6LF) break;
  }
  if(n==cap) return vec3(1,.98,.9);
  return pal(int(p[5]),fract(log(float(n))*p[7]));
}
