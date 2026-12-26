// An electron on a line of atoms whose strengths follow a number sequence. y: energy E. x: rotation number (p0=0,1) or strength V (others).
// Colour: number of nodes of the wave = which gap we are in; brightness: how fast the wave dies (Lyapunov exponent).
// p0: 0 Sturmian (0/1), 1 Harper cosine, 2 cos(pi a n^2), 3 Thue-Morse, 4 period doubling, 5 primes, 6 3x+1 parity from start p6, 7 Moebius-like, 8 Fibonacci word
// p1 V, p2 length, p3 palette, p4 colour cycles, p5 gain
bool prime(int n){ if(n<2) return false; for(int d=2;d*d<=n;++d) if(n%d==0) return false; return true; }
vec3 field(vec2 q){
  int md=int(p[0]),N=int(p[2]); float V=p[1],a=.5+q.x*p[8],E=q.y; if(md>=3) V=q.x; else if(a<0.||a>1.) return vec3(.006,.008,.025); float x=1.,y=0.,L=0.; int nodes=0; double ph=double(p[7]); uint c=uint(p[6]);
  for(int n=1;n<=N;++n){
    float v; if(md==0){ double u=double(a)*double(n)+ph; u-=floor(u); v=u<double(a)?1.:0.; }
    else if(md==1){ double u=double(a)*double(n)+ph; v=2.*cos(TAU*float(u-floor(u))); }
    else if(md==2){ double u=.5*double(a)*double(n)*double(n)+ph; v=2.*cos(TAU*float(u-floor(u))); }
    else if(md==3) v=float(bitCount(n)&1)*2.-1.; else if(md==4){ int z=findLSB(n); v=float(z&1)*2.-1.; }
    else if(md==5) v=prime(n)?1.:-1.; else if(md==6){ v=(c&1u)==1u?1.:-1.; c=(c&1u)==1u?(3u*c+1u)/2u:c/2u; if(c==1u) c=uint(p[6])+uint(n); }
    else if(md==7){ int m=n,s=1; for(int d=2;d*d<=m;++d) if(m%d==0){ m/=d; s=-s; if(m%d==0){s=0;break;} } if(s!=0&&m>1) s=-s; v=float(s); }
    else { double u=0.6180339887498949LF*double(n+1); u-=floor(u); v=u<0.6180339887498949LF?1.:-1.; }
    float z=(E-V*v)*x-y; if((z<0.)!=(x<0.)) ++nodes; y=x; x=z; float m=max(abs(x),abs(y)); if(m>1e8||m<1e-8){ L+=log(m); x/=m; y/=m; }
  }
  L=(L+.5*log(x*x+y*y))/float(N); float t=float(nodes)/float(N), b=1.-exp(-max(0.,L)*p[5]);
  vec3 col=palc(int(p[3]),t*p[4]); return mix(vec3(.006,.008,.025),col,b);
}
