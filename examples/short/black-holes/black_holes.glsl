// Black-hole short, run by the lab in scratch/Inventions. make.py writes one row of numbers per frame to
// the data buffer and p[0] is the frame. With motion blur a frame has p[1] rows. Rays are traced as in flow_black_holes.comp. On top of that come
// a starry sky, glowing discs and orbit trails in the plane z = 0, and a wave that turns stars into colour.
const int ROW = 128;
int row;
int holes;
vec4 body[8];
float d(int k) { return data[row+k]; }
vec3 d3(int k) { return vec3(d(k),d(k+1),d(k+2)); }

vec3 cyclicRamp(float phase) {
    vec3 sea = vec3(.008,.045,.12);
    vec3 c = mix(sea, vec3(.0,.70,.70), smoothstep(0.,.20,phase));
    c = mix(c,vec3(.99,.97,.68),smoothstep(.20,.40,phase));
    c = mix(c,vec3(.97,.28,.085),smoothstep(.40,.58,phase));
    c = mix(c,vec3(.35,.028,.23),smoothstep(.58,.78,phase));
    return mix(c,sea,smoothstep(.78,1.,phase));
}

// Takes white out of a colour and keeps its brightest channel, so pastels become pure colours.
vec3 vivid(vec3 c, float amount) {
    float white = amount*min(c.r,min(c.g,c.b));
    return (c-white)/(1.-white);
}

float cellRnd(ivec3 c, uint s) { return rnd(uint(c.x)*73856093u^uint(c.y)*19349663u^uint(c.z)*83492791u^s*2654435761u); }
float noise(vec3 x) {
    ivec3 i = ivec3(floor(x)); vec3 f = fract(x); f = f*f*(3.-2.*f);
    float r = 0.;
    for (int k=0; k<8; ++k) {
        ivec3 o = ivec3(k&1,(k>>1)&1,k>>2);
        vec3 w = mix(1.-f,f,vec3(o));
        r += w.x*w.y*w.z*cellRnd(i+o,1u);
    }
    return r;
}
float fbm(vec3 x) { return .5*noise(x)+.27*noise(2.1*x+7.)+.15*noise(4.3*x+3.)+.08*noise(8.7*x+1.); }

// Points of light in the cells of a cube map, in linear light.
vec3 starLayer(vec3 u, float n, float share, float size, uint seed) {
    vec3 a = abs(u);
    int face = a.x>a.y && a.x>a.z ? 0 : a.y>a.z ? 1 : 2;
    float s = face==0 ? u.x : face==1 ? u.y : u.z;
    vec2 g = (face==0 ? u.yz : face==1 ? u.zx : u.xy)/abs(s)*n;
    ivec3 c = ivec3(floor(g), face*2+(s>0.?1:0));
    if (cellRnd(c,seed) > share) return vec3(0);
    vec2 at = .3+.4*vec2(cellRnd(c,seed+1u),cellRnd(c,seed+2u));
    vec2 e = (fract(g)-at)/(n*size);
    float power = .25+pow(cellRnd(c,seed+3u),4.)*2.5;
    return power*exp(-dot(e,e))*mix(vec3(1.,.72,.5),vec3(.62,.8,1.),cellRnd(c,seed+4u));
}
vec3 stars(vec3 u) {
    vec3 c = starLayer(u,24.,.5,.0021,11u)+.5*starLayer(u,48.,.3,.0016,23u);
    // The band of a galaxy, so that the bending shows between the stars as well.
    float b = dot(u,normalize(vec3(.55,.62,.56)));
    float cloud = fbm(5.*u), dust = fbm(9.*u+20.);
    float band = exp(-b*b/.05)*smoothstep(.22,.75,cloud);
    c += band*mix(vec3(.07,.11,.50),vec3(.85,.28,.24),smoothstep(.35,.7,cloud)*exp(-b*b/.012))*smoothstep(.72,.38,dust);
    return c+vec3(.0016,.0022,.0060)*(1.+2.*cloud);
}

// The colour sky of the CLI mode, in display values.
vec3 colourSky(vec3 u) {
    vec3 w = vec3(dot(u,d3(100)),dot(u,d3(104)),dot(u,d3(108)));
    float lon = atan(w.x,w.z), lat = asin(clamp(w.y,-1.,1.));
    float f = .15+.75*(.5+.5*sin(2.*lat+lon+d(111)));
    int id = int(d(6));
    vec3 c = vivid(id<0 ? cyclicRamp(f) : pal(id,f),d(121));
    vec2 cell = abs(fract(vec2(lon,lat)*12./PI)-.5)-.25;
    // The dark cells lean to red, or yellow would turn olive.
    return c*(1.-d(5)*smoothstep(0.,.02,cell.x*cell.y)*vec3(.88,1.12,1.));
}

// Linear light arriving from direction u. The wave starts at its axis and ends opposite.
vec3 sky(vec3 u) {
    float front = d(1);
    if (front <= 0.) return stars(u);
    vec3 c = colourSky(u);
    if (front >= 1.) return c*c;
    float a = acos(clamp(dot(u,d3(24)),-1.,1.))/PI, x = (front*1.12-a)/.12;
    vec3 rim = vec3(1.,.50,.08)*.75*exp(-60.*(x-.1)*(x-.1));
    return mix(stars(u),c*c,smoothstep(0.,1.,x))+rim*sin(PI*front);
}

float segment(vec2 x, vec2 a, vec2 b, out float t) {
    vec2 e = b-a; t = clamp(dot(x-a,e)/max(dot(e,e),1e-9),0.,1.);
    return length(x-a-t*e);
}

// Light and opacity of the orbital plane at x, seen along the unit direction u.
vec4 plane(vec3 x, vec3 u) {
    vec3 c = vec3(0), trails = vec3(0); float solid = 0., clearing = 1.;
    for (int i=0; i<holes; ++i) {
        vec2 e = x.xy-body[i].xy; float r = length(e), m = body[i].w;
        vec3 tint = d3(60+4*i);
        clearing *= smoothstep(3.,6.,r/m);
        if (d(3) > 0. && r > 2.*m && r < 6.5*m) {
            float s = r/m, edge = smoothstep(2.,2.7,s)*(1.-smoothstep(3.,6.5,s));
            float turn = atan(e.y,e.x)+2.6*log(s)-2.2*d(11);
            float grain = fbm(vec3(1.7*cos(turn),1.7*sin(turn),3.2*s));
            float speed = .5*sqrt(2.6/max(s,2.6)), towards = dot(vec2(-e.y,e.x)/r,-u.xy);
            float beam = pow(sqrt(1.-speed*speed)/(1.-speed*towards),3.);
            float glow = edge*(.12+3.2*grain*grain)*pow(2.6/s,2.)*beam;
            c += d(3)*glow*2.3*mix(tint*tint,vec3(1.,.9,.75),.03+.5*smoothstep(.8,3.,glow));
            solid = max(solid,d(3)*edge*clamp(.2+grain,0.,1.)*.9);
        }
        if (d(4) > 0.) {
            // The trail is the hole's own path over the past frames, read from their rows.
            int length_ = int(d(92)), stepRows = max(1,int(d(93)));
            float best = 1e9, age = 0.;
            vec2 a = body[i].xy;
            for (int k=1; k<=length_; ++k) {
                int past = row-k*stepRows*ROW;
                if (past < 0) break;
                vec2 b = vec2(data[past+28+4*i],data[past+29+4*i]);
                float t, w = segment(x.xy,a,b,t);
                if (w < best) { best = w; age = (float(k-1)+t)/float(length_); }
                a = b;
            }
            float w = d(94), fade = (1.-age)*(1.-age);
            trails += d(4)*tint*tint*fade*(1.6*exp(-best*best/(w*w))+.2*exp(-best/(4.*w)));
        }
    }
    return vec4(c+trails*clearing,solid);
}

vec3 bend(vec3 x) {
    float U = 1.; vec3 g = vec3(0);
    for (int i=0; i<holes; ++i) {
        vec3 e = x-body[i].xyz;
        float q = 1./dot(e,e), w = body[i].w*sqrt(q);
        U += w; g -= w*q*e;
    }
    return 2.*U*U*U*g;
}

vec3 field(vec2 q) {
    // Motion blur: every sample of a pixel sees its own moment of the exposure. p[2] scatters them.
    int moments = max(1,int(p[1]+.5)), moment = 0;
    if (moments > 1) {
        ivec2 at = ivec2(fract((q-view.xy)*float(res.y)/(2.*view.z)+.5*vec2(res))*float(ss));
        moment = (at.x+at.y*ss)*int(p[2]+.5)%moments;
    }
    row = (int(p[0]+.5)*moments+moment)*ROW;
    holes = int(d(0));
    for (int i=0; i<holes; ++i) body[i] = vec4(d3(28+4*i),d(31+4*i));
    q = cmul(q*d(23),cis(d(98)))+vec2(d(95),d(96));
    vec3 x = d3(8), v = normalize(d3(20)+q.x*d3(12)+q.y*d3(16)), glow = vec3(0);
    float through = 1., path = 0., start = length(x), far = d(7);
    bool glowing = d(3) > 0. || d(4) > 0.;
    vec3 ground = vec3(0);
    for (int i=0; i<4000; ++i) {
        float U = 1., nearest = 1e9; int near = 0;
        for (int k=0; k<holes; ++k) {
            float r = distance(x,body[k].xyz);
            U += body[k].w/r;
            if (r < nearest) { nearest = r; near = k; }
        }
        if (nearest < .1*body[near].w) {
            float lit = d(63+4*near);
            vec3 c = d3(60+4*near)*(.35+.65*exp(-.02*max(0.,path-start)));
            // A faint pattern on the hole itself: where the ray falls in.
            vec3 e = normalize(x-body[near].xyz);
            vec2 cell = abs(fract(vec2(atan(e.x,e.z),asin(clamp(e.y,-1.,1.)))*6./PI)-.5)-.25;
            // Its dark cells are a deeper shade of the colour, not a greyer one.
            c = mix(c,c*c*vec3(.8),d(112)*smoothstep(0.,.02,cell.x*cell.y));
            ground = c*c*lit;
            break;
        }
        if (dot(x,x) > far*far && dot(x,v) > 0.) { ground = sky(normalize(v)); break; }
        if (path > 400.) break;
        v *= U*U/length(v);
        float ds = d(2)*nearest, h = ds/(U*U);
        vec3 a = bend(x), old = x;
        vec3 vb = v+.5*h*a, b = bend(x+.5*h*v);
        vec3 vc = v+.5*h*b, c = bend(x+.5*h*vb);
        vec3 vd = v+h*c, e = bend(x+h*vc);
        x += h*(v+2.*(vb+vc)+vd)/6.;
        v += h*(a+2.*(b+c)+e)/6.;
        path += ds;
        if (glowing && old.z*x.z < 0. && through > .01) {
            vec4 s = plane(mix(old,x,old.z/(old.z-x.z)),normalize(v));
            glow += through*s.rgb; through *= 1.-s.a;
        }
    }
    vec3 light = 1.-exp(-glow)+through*ground;
    light = mix(light*d(15),vec3(1.,.97,.9),d(97));
    return sqrt(clamp(light,0.,1.));
}
