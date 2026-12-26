// A ball falls through p0 rows of round pegs. x: where it is dropped, y: sideways push. Colour: the slot it lands in, shaded by time.
// p1 bounce, p2 peg radius, p3 palette, p4 palette gain
vec3 field(vec2 q){
  vec2 r=vec2(q.x,1.2), v=vec2(q.y,0.); float t=0.,h=.004,R=p[2]; int rows=int(p[0]); float yb=-float(rows)*.866-.4; int hits=0;
  for(int s=0;s<30000&&r.y>yb;++s){
    v.y-=h; r+=h*v; t+=h; // unit gravity
    float j=round(-r.y/.866); if(j>=0.&&j<float(rows)){ float off=mod(j,2.)*.5; vec2 c=vec2(round(r.x-off)+off,-j*.866), d=r-c; float l=length(d);
      if(l<R&&dot(v,d)<0.){ vec2 n=d/l; float vn=dot(v,n); 
        float back=(R-l)/max(1e-4,-vn); r-=v*min(back,h); v-=(1.+p[1])*vn*n; r+=v*min(back,h); ++hits; } }
  }
  float slot=r.x; return pal(int(p[3]),.5+.5*sin(slot*p[4]))*(.55+.45*cos(t*p[5]));
}
