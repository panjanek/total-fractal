// n people in a ring, every k-th leaves. Who survives? x: k (real), y: n. Colour: survivor's seat / n.
vec3 field(vec2 q){
  float k=q.x; int n=int(floor(q.y)); if(n<1||k<=0.) return vec3(0);
  float s=0.; for(int m=2;m<=n;++m){ s=mod(s+k,float(m)); }
  float t=s/float(n);
  return p[0]<.5?palc(int(p[1]),t):pal(int(p[1]),t);
}
