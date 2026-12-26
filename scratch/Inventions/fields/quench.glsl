// p0 atoms freeze into a crystallite (2-D Lennard-Jones with friction p1). All start in the same scatter except one, which starts at the pixel.
// Colour: the final energy and shape. p2 steps, p3 palette, p4 seed, p5 colour gain
vec3 field(vec2 q){
  int N=int(p[0]); vec2 r[10],v[10],f[10]; uint sd=uint(p[4])*193u; 
  for(int i=0;i<N;++i){ float a=TAU*(float(i)+.6*rnd(sd+uint(i)))/float(N-1); r[i]=(1.25+.9*rnd(sd+uint(i)+70u))*vec2(cos(a),sin(a)); v[i]=vec2(0); f[i]=vec2(0); } r[N-1]=q; float h=.008,U=0.;
  for(int s=0;s<int(p[2]);++s){
    for(int i=0;i<N;++i){ v[i]=(v[i]+h*f[i])*(1.-p[1]*h); r[i]+=h*v[i]; f[i]=vec2(0); } U=0.;
    for(int i=0;i<N;++i)for(int j=i+1;j<N;++j){ vec2 d=r[i]-r[j]; float k=1./max(.45,dot(d,d)),k3=k*k*k; vec2 g=d*(24.*k*k3*(2.*k3-1.)); f[i]+=g; f[j]-=g; U+=4.*k3*(k3-1.); }
  }
  // where the traveller sits: its number of neighbours and the angle of the whole crystallite
  int nb=0; vec2 c=vec2(0); for(int i=0;i<N;++i) c+=r[i]/float(N); for(int i=0;i<N-1;++i) if(length(r[i]-r[N-1])<1.45) ++nb; vec2 e=r[0]-r[N-1]; float ang=atan(e.y,e.x)/TAU;
  return palc(int(p[3]),ang*p[5]+float(nb)*.13)*clamp(.35+.65*(-U-float(N)*1.0)/(float(N)*.9),.12,1.);
}
