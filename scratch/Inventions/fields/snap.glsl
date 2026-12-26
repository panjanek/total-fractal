// A chain of p0 atoms (Lennard-Jones bonds) is pulled apart. x: pulling speed (log2), y: strength of the shake it got at the start. Colour: which bond snaps.
vec3 field(vec2 q){
  int N=int(p[0]); float x[24],v[24],f[24]; float r0=1.122462; float u=exp2(q.x);
  for(int i=0;i<N;++i){ x[i]=r0*float(i); float w=float(i)/float(N-1); v[i]=(i==0||i==N-1)?0.:q.y*sin(PI*w*p[1])+w*u*p[6]; }
  float h=.01,t=0.; int s=0,br=-1; for(int i=0;i<N;++i) f[i]=0.;
  for(;s<int(p[2]);++s){
    v[N-1]=u; for(int i=1;i<N-1;++i){ v[i]+=h*f[i]; } for(int i=1;i<N;++i) x[i]+=h*v[i]; for(int i=0;i<N;++i) f[i]=0.;
    for(int i=0;i+1<N;++i){ float d=x[i+1]-x[i]; if(d>p[5]){ br=i; break; } float k=1./(d*d),k3=k*k*k,g=24.*k3*(2.*k3-1.)/d; f[i]-=g; f[i+1]+=g; }
    if(br>=0) break;
  }
  if(br<0) return vec3(1,.97,.9);
  float tt=float(s)*h*u; return pal(int(p[3]),(float(br)+.5)/float(N-1))*(1.-.5*fract(tt*p[4]));
}
