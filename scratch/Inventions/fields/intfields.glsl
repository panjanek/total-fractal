// Integer textures. p0: which. p1 palette. p2 scale. p3 offset/param
int gcd(int a,int b){ while(b!=0){ int t=a%b;a=b;b=t;} return abs(a); }
int zeck(int n){ int f[46]; f[0]=1;f[1]=2; for(int i=2;i<45;++i) f[i]=f[i-1]+f[i-2]; int c=0; for(int i=44;i>=0;--i) if(f[i]<=n){n-=f[i];++c;} return c; }
int jac(int a,int n){ a=imod(a,n); int t=1; while(a!=0){ while((a&1)==0){a>>=1; int r=n&7; if(r==3||r==5)t=-t;} int x=a;a=n;n=x; if((a&3)==3&&(n&3)==3)t=-t; a%=n;} return n==1?t:0; }
vec3 field(vec2 q){
  ivec2 z=ivec2(floor(q)); int x=z.x,y=z.y,w=int(p[0]); float v=0.; int P=int(p[1]);
  if(w==0) v=float(bitCount(x*y)-bitCount(x)-bitCount(y))*.5*p[2]+.5;                 // carries in multiplication
  if(w==1) v=float(bitCount(uint(x*x+y*y)))*p[2];
  if(w==2) v=float(zeck(abs(x*y))-zeck(abs(x))-zeck(abs(y)))*p[2]+.5;                  // the same in Fibonacci digits
  if(w==3) v=float(zeck(abs(x*x+y*y)))*p[2];
  if(w==4) v=float(gcd(x*x+y*y,x*y+int(p[3])))*0.+log(float(gcd(x*x+y*y,x*y+int(p[3])+1)))*p[2];
  if(w==5){ int s=0; for(int i=1;i<=abs(y);++i){ s+=jac(i,2*abs(x)+1);} v=.5+float(s)*p[2]/sqrt(float(abs(x)+1)); }  // partial character sums
  if(w==6){ int a=abs(x)+1,b=abs(y)+1,c=0; while(a!=b&&c<4000){ if(a>b) a-=b; else b-=a; ++c;} v=log(float(c)+1.)*p[2]; }
  if(w==7){ int a=abs(x)+1,b=abs(y)+1,c=0; uvec2 k; while(c<400){ if(a==b) break; if(a>b) a=(a^b); else b=(a^b); if(a==0||b==0) break; ++c;} v=float(c)*p[2]; }
  if(w==8){ int a=abs(x)+1,b=abs(y)+1,c=0; for(;c<200&&a!=0&&b!=0;++c){ int s=a+b; int g=a^b; if((c&1)==0){ a=g>>1; b=s>>1;} else {a=s>>1;b=g>>1;} } v=float(c)*p[2]; }
  return pal(P,v);
}
