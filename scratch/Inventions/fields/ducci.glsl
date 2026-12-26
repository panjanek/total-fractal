// The game of differences on a ring of n numbers: x_i -> |x_i - x_{i+1}|. p0: n. p1: 0 plane (1,qx,qy,p2..) ; 1 plane around the
// self-similar tuple. p3 palette, p4 cap, p5: 0 steps, 1 steps + who is largest
vec3 field(vec2 q){
  int n=int(p[0]); double x[12]; for(int i=0;i<12;++i) x[i]=double(p[2])*double(i);
  if(p[1]<.5){ x[0]=0.; x[1]=1.; x[2]=double(q.x); x[3]=double(q.y); for(int i=4;i<n;++i) x[i]=double(p[2]+p[6]*float(i-4)); }
  else { double g=1.8392867552141612; x[0]=1.; x[1]=g; x[2]=g*g; x[3]=g*g*g; x[1]+=double(q.x); x[2]+=double(q.y); }
  int cap=int(p[4]), k=0; float lead=0.; double m0=0.; for(int i=0;i<n;++i) m0=max(m0,abs(x[i]));
  for(;k<cap;++k){
    double f=x[0],m=0.; for(int i=0;i<n;++i){ double y=abs(x[i]-(i+1<n?x[i+1]:f)); x[i]=y; m=max(m,y);} 
    if(m<=m0*1e-9) break;
    int w=0; for(int i=1;i<n;++i) if(x[i]>x[w]) w=i; lead=lead*.72+.28*float(w)/float(n);
  }
  float t=float(k)/float(cap);
  return p[5]<.5?pal(int(p[3]),t):pal(int(p[3]),fract(.55*t*3.+.6*lead));
}
