// A Hopfield memory holds p0 random pictures of p1 bits. The plane is a slice through all inputs (random directions). Colour: what it recalls, shaded by time.
vec3 field(vec2 q){
  int M=int(p[0]),N=int(p[1]); uint sd=uint(p[3])*9176u; float s[96],h[24]; float b=p[4];
  #define XI(m,i) (rnd(sd+uint((m)*97+(i)))<.5?-1.:1.)
  for(int i=0;i<N;++i) s[i]=tanh(p[5]*(q.x*(rnd(sd+uint(i)+9000u)*2.-1.)+q.y*(rnd(sd+uint(i)+9500u)*2.-1.)+p[6]*(rnd(sd+uint(i)+9900u)*2.-1.)));
  int k=0; for(;k<60;++k){ for(int m=0;m<M;++m){ float o=0.; for(int i=0;i<N;++i) o+=XI(m,i)*s[i]; h[m]=o/float(N); } float d=0.; for(int i=0;i<N;++i){ float o=0.; for(int m=0;m<M;++m) o+=XI(m,i)*h[m]; o-=s[i]*float(M)/float(N); o=tanh(b*o); d=max(d,abs(o-s[i])); s[i]=o; } if(d<.01) break; }
  uint id=0u; for(int i=0;i<24;++i) id=id*2u+(s[i]>0.?1u:0u); float t=rnd(id*2654435761u); return pal(int(p[2]),.1+.85*t)*(1.-.75*float(k)/60.);
}
