// Two vortex pairs meet head-on (ideal 2-D fluid, 4 point vortices). x: offset between their paths, y: width of the second pair.
// Colour: the way out (angle) and partners swapped or not. p0 time cap, p1 palette, p2 palette for swaps, p3 strength ratio
void rate(vec2 z[4],float G[4],out vec2 v[4]){ for(int i=0;i<4;++i) v[i]=vec2(0); for(int i=0;i<4;++i)for(int j=i+1;j<4;++j){ vec2 d=z[i]-z[j]; vec2 k=vec2(-d.y,d.x)/dot(d,d); v[i]+=G[j]*k; v[j]-=G[i]*k; } }
vec3 field(vec2 q){
  float w=q.y,L=6.; float G[4]=float[4](1.,-1.,p[3],-p[3]); if(w<=.02) return vec3(0);
  vec2 z[4]=vec2[4](vec2(-L,-.5+0.),vec2(-L,.5),vec2(L,q.x+w*.5),vec2(L,q.x-w*.5)); G[0]=-1.;G[1]=1.; G[2]=-p[3];G[3]=p[3]; G[0]=-1.;G[1]=1.;G[2]=-p[3];G[3]=p[3];
  float t=0.,E=0.; vec2 a[4],b[4],c[4],d[4],y[4]; int s=0;
  for(;s<6000&&t<p[0];++s){
    float m=1e9; for(int i=0;i<4;++i)for(int j=i+1;j<4;++j){ vec2 e=z[i]-z[j]; m=min(m,dot(e,e)); }
    float h=min(.12*m,.15); rate(z,G,a); for(int i=0;i<4;++i)y[i]=z[i]+.5*h*a[i]; rate(y,G,b); for(int i=0;i<4;++i)y[i]=z[i]+.5*h*b[i]; rate(y,G,c); for(int i=0;i<4;++i)y[i]=z[i]+h*c[i]; rate(y,G,d);
    for(int i=0;i<4;++i) z[i]+=h/6.*(a[i]+2.*(b[i]+c[i])+d[i]); t+=h;
    if(t>4.){ float R=0.; for(int i=0;i<4;++i) R=max(R,length(z[i]-.25*(z[0]+z[1]+z[2]+z[3]))); if(R>14.) break; }
  }
  float d01=length(z[0]-z[1]),d03=length(z[0]-z[3]); bool swap=d03<d01; vec2 v[4]; rate(z,G,v); float ang=atan(v[0].y,v[0].x)/TAU;
  if(t>=p[0]||s>=6000) return vec3(1,.97,.9);
  return palc(int(swap?p[2]:p[1]),ang+.5+.0*t)*(.55+.45*cos(t*p[4]));
}
