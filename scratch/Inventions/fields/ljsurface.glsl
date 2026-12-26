// An atom is shot at a crystal face (p6 layers of fixed atoms, Lennard-Jones). x: where it aims within the cell(s), y: angle (p0=0) or energy (p0=1).
// Colour: the way it leaves, dark-striped by the time it lingered. p1 energy, p2 cap, p3 palette, p4 lattice step, p5 stripe rate, p7 angle for mode 1
vec3 field(vec2 q){
  float a=p[4],E=p[0]<.5?p[1]:q.y,th=p[0]<.5?q.y:p[7]; if(E<=0.) return vec3(0); float sp=sqrt(2.*E); vec2 d=vec2(sin(th),-cos(th)); vec2 v=sp*d, r=vec2(q.x*a,0)-d*(4./max(.15,cos(th))); r.y=4.; r.x=q.x*a-tan(th)*4.;
  int Lm=int(p[6]); float t=0.; vec2 f=vec2(0); float h=.004; int s=0; float mn=0.; int turns=0; float pv=v.y;
  for(;s<30000&&t<p[2];++s){
    v+=.5*h*f; r+=h*v; f=vec2(0);
    for(int l=0;l<Lm;++l){ float off=(l&1)==1?.5:0.; float k=round(r.x/a-off); for(int i=-2;i<=2;++i){ vec2 e=r-vec2((k+float(i)+off)*a,-float(l)*a*.866); float u=1./dot(e,e),u3=u*u*u; f+=e*(24.*u*u3*(2.*u3-1.)); } }
    float m=length(f); if(m>400.) f*=400./m;
    v+=.5*h*f; t+=h; if(v.y*pv<0.) ++turns; pv=v.y; if(r.y>4.&&v.y>0.) break; if(r.y<-8.) return vec3(.02);
  }
  if(t>=p[2]||s>=30000) return vec3(1,.97,.9);
  float ang=atan(v.x,v.y)/PI+.5; return pal(int(p[3]),ang)*(.6+.4*cos(t*p[5]))*(turns>1?1.:.8);
}
