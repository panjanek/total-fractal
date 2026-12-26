// |sum e(a n^3 + b n^2 + c n)| over n<=N, a = x or p.. mode p1: 0 (n^2,n) 1 (n^3,n) 2 (n^3,n^2) 3 (n^4,n) ; p0 N; p2 palette; p3 gain; p4 angle mix
vec3 field(vec2 q){
  int N=int(p[0]), md=int(p[1]); vec2 s=vec2(0); double a=double(q.x),b=double(q.y); float turn=0.;
  for(int n=1;n<=N;++n){
    double m=double(n), u; if(md==0) u=a*m*m+b*m; else if(md==1) u=a*m*m*m+b*m; else if(md==2) u=a*m*m*m+b*m*m; else u=a*m*m*m*m+b*m;
    float t=float(u-floor(u)); s+=cis(TAU*t);
  }
  float r=length(s)/sqrt(float(N));
  float v=1.-exp(-r*p[3]);
  vec3 c=pal(int(p[2]),v);
  if(p[4]>0.) c=mix(c,c*(.35+.9*hue(atan(s.y,s.x)/TAU)),p[4]);
  return c;
}
