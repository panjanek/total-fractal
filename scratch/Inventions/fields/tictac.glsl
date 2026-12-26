// Every game of tic-tac-toe has an address: the 1st move picks one of 9 squares, the 2nd one of the 9 squares inside it, ... A square already
// taken is skipped. Colour: who wins and how fast. p0 palX p1 palO p2 depth p3 rule (0 skip taken, 1 taken square = turn lost)
bool win(int b){ return (b&7)==7||(b&56)==56||(b&448)==448||(b&73)==73||(b&146)==146||(b&292)==292||(b&273)==273||(b&84)==84; }
vec3 field(vec2 q){
  if(q.x<0.||q.y<0.||q.x>=1.||q.y>=1.) return vec3(.01,.01,.025); dvec2 z=dvec2(q); int X=0,O=0,turn=0,k=0,mv=0;
  for(;k<int(p[2]);++k){ z*=3.; ivec2 c=ivec2(floor(z)); z-=dvec2(c); int m=1<<(c.x+3*c.y);
    if(((X|O)&m)!=0){ if(p[3]>.5) turn^=1; continue; }
    if(turn==0) X|=m; else O|=m; ++mv; if(win(turn==0?X:O)) return pal(int(turn==0?p[0]:p[1]),1.-float(mv-4)*.125-.02*float(k-mv)); turn^=1; if((X|O)==511) break; }
  if((X|O)==511) return vec3(.93,.9,.8); return vec3(.25);
}
