// A ring of p0 oscillators, each pulled by its two neighbours. It always settles into a twist: phases winding q times round the ring.
// The picture is a random 2-D slice through the space of all starts. Colour: q. p1 steps, p2 palette, p3 seed, p4 kind of slice
vec3 field(vec2 q){
  int N=int(p[0]); float a[96],b[96]; uint s=uint(p[3])*7717u; 
  for(int i=0;i<N;++i){ float u,w; if(p[4]<.5){ u=rnd(s+uint(i))<.5?0.:1.; w=rnd(s+uint(i)+500u)<.5?0.:1.; } else if(p[4]<1.5){ u=float(i*i%N)/float(N); w=float((i*i*i+i)%N)/float(N);} else { u=rnd(s+uint(i)); w=rnd(s+uint(i)+500u);} a[i]=TAU*(q.x*u+q.y*w+p[5]*float(i)/float(N)); }
  int T=int(p[1]); float h=.35; float en=0.; int k0=T;
  for(int k=0;k<T;++k){ float mx=0.; for(int i=0;i<N;++i){ float d=a[i+1<N?i+1:0]-a[i]; b[i]=sin(d); mx=max(mx,-cos(d)); }
    if(mx<-.05&&k0==T) k0=k; for(int i=0;i<N;++i) a[i]+=h*(b[i]-b[i>0?i-1:N-1]); if(k0<T) break; }
  float w=0.; for(int i=0;i<N;++i){ float d=(a[i+1<N?i+1:0]-a[i])/TAU; w+=d-round(d); } int Q=int(round(w));
  float t=float(k0)/float(T);
  return pal(int(p[2]),.5+float(Q)*p[6])*(1.-.6*sqrt(t));
}
