// A square die is dropped flat-on (height y) with spin x and bounces on a table with no friction until it rests. Colour: the face on top.
// p0 bounce, p1 corners (4 = square), p2 palette, p3 shade
vec3 field(vec2 q){
  int n=int(p[1]); float y=q.y+1., vy=0., th=p[4], w=q.x; float I=n==4?1./3.:.25+.25*pow(cos(PI/float(n)),2.); // half diagonal 1, mass 1, square 2/3 a^2..
  int b=0; float e=p[0]; float A=TAU/float(n), lowE=cos(A*.5);
  if(q.y<0.) return vec3(.01);
  for(int s=0;s<60000;++s){
    float h=min(.01,.05/(1.+abs(w))); float y1=y+h*vy-.5*h*h, th1=th+h*w; 
    float ph=mod(th1,A)-.5*A; float lo=cos(ph); // lowest corner depth; corner x offset = sin(ph)
    if(y1<lo){ // bisect the moment of contact
      float a=0.,c=h; for(int i=0;i<14;++i){ float m=.5*(a+c); float ym=y+m*vy-.5*m*m, pm=mod(th+m*w,A)-.5*A; if(ym<cos(pm)) c=m; else a=m; }
      y=y+a*vy-.5*a*a; vy-=a; th+=a*w; ph=mod(th,A)-.5*A; float rx=sin(ph); // contact point is rx to one side
      float vc=vy-w*(-rx)*-1.; vc=vy+w*rx; if(vc<0.){ float J=-(1.+e)*vc/(1.+rx*rx/I); vy+=J; w+=J*rx/I; ++b; }
      float E=.5*vy*vy+.5*I*w*w+y; if(E<1.0) break; if(b>400) break;
    } else { y=y1; vy-=h; th=th1; }
  }
  int face=imod(int(floor(th/A)),n); vec3 c=pal(int(p[2]),(float(face)+.5)/float(n)*.86+.08);
  return c*(1.-p[3]*float(min(b,24))/24.);
}
