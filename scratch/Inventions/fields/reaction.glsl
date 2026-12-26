// The simplest chemical reaction: atom C hits molecule AB (Lennard-Jones, equal masses). x: how AB is turned (turns), y: how far off centre C flies.
// Colour: who leaves (three palettes) and when. p0 speed, p1 time cap, p2..p4 palettes, p5 vibration, p6 mass of C, p7 mode
void F(vec2 r[3],out vec2 f[3]){ f[0]=f[1]=f[2]=vec2(0); for(int i=0;i<3;++i)for(int j=i+1;j<3;++j){ vec2 d=r[i]-r[j]; float s=1./dot(d,d),s3=s*s*s; vec2 k=d*(24.*s*s3*(2.*s3-1.)); f[i]+=k; f[j]-=k; } }
vec3 field(vec2 q){
  float l=1.122462+p[5]; vec2 e=.5*l*cis(TAU*q.x); float mc=p[6]; vec2 r[3]=vec2[3](e,-e,vec2(-5.,q.y)),v[3]=vec2[3](vec2(0),vec2(0),vec2(p[0],0)),f[3];
  F(r,f); float t=0.,h0=.006; int near=0;
  for(int s=0;s<20000&&t<p[1];++s){
    float h=h0; v[0]+=.5*h*f[0];v[1]+=.5*h*f[1];v[2]+=.5*h*f[2]/mc; r[0]+=h*v[0];r[1]+=h*v[1];r[2]+=h*v[2]; F(r,f); v[0]+=.5*h*f[0];v[1]+=.5*h*f[1];v[2]+=.5*h*f[2]/mc; t+=h;
    if(t>3.){ float a=length(r[0]-r[1]),b=length(r[1]-r[2]),c=length(r[0]-r[2]); if(max(a,max(b,c))>7.) break; }
  }
  float a=length(r[0]-r[1]),b=length(r[1]-r[2]),c=length(r[0]-r[2]); int out_= a<b&&a<c?2: b<c?0:1;
  if(t>=p[1]) return vec3(1,.96,.88);
  if(min(a,min(b,c))>3.) return vec3(.03);
  vec2 w=v[out_]; float ang=atan(w.y,w.x)/TAU; int P=int(p[2+out_]);
  return pal(P,.2+.7*(.5+.5*sin(TAU*ang*p[7]+t*p[8])));
}
