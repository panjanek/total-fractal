// How hard is a sequence to sort? x_i = frac(a i^2 + b i), i<=N. p0 N, p1 measure: 0 inversions, 1 longest rising run (patience), 2 records
// 3 quicksort comparisons (first element pivots). p2 palette p3 lo p4 hi
vec3 field(vec2 q){
  int N=int(p[0]), md=int(p[1]); float x[128]; 
  for(int i=0;i<N;++i){ double k=double(i+1); double u=double(q.x)*k*k+double(q.y)*k; if(p[5]>.5) u=double(q.x)*k*k*k+double(q.y)*k; x[i]=float(u-floor(u)); }
  float v=0.;
  if(md==0){ int c=0; for(int i=0;i<N;++i) for(int j=i+1;j<N;++j) c+=x[i]>x[j]?1:0; v=float(c)/float(N*(N-1)/2); }
  else if(md==1){ float t[128]; int L=0; for(int i=0;i<N;++i){ int lo=0,hi=L; while(lo<hi){ int m=(lo+hi)/2; if(t[m]<x[i]) lo=m+1; else hi=m; } t[lo]=x[i]; if(lo==L) ++L; } v=float(L)/(2.*sqrt(float(N))); }
  else if(md==2){ int c=0; float m=-1.; for(int i=0;i<N;++i) if(x[i]>m){m=x[i];++c;} v=float(c)/log(float(N)+1.); }
  else { // depth of insertion in an unbalanced search tree = quicksort comparisons
    int c=0; for(int i=1;i<N;++i){ float lo=-1.,hi=2.; for(int j=0;j<i;++j) if(x[j]>lo&&x[j]<hi){ ++c; if(x[j]<x[i]) lo=x[j]; else hi=x[j]; } } v=float(c)/(float(N)*log(float(N))); }
  return pal(int(p[2]),(v-p[3])/(p[4]-p[3]));
}
