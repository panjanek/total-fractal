#version 450 core
layout(location=0) out vec4 hdr;
uniform vec2 size;
uniform vec3 eye, right, up, back;
uniform float lens, time;
uniform vec3 origin, U, V, N;
uniform vec3 planets[3];
uniform float radius, extent, scene, grid, reveal;
uniform int variant;
uniform vec4 wave[4]; // plane xy, radius, brightness with sign of crossing

float sq(float z){return z*z;}
float hash(vec3 p){
    p=fract(p*vec3(.1031,.103,.0973));
    p+=dot(p,p.yzx+33.33);
    return fract((p.x+p.y)*p.z);
}
float valueNoise(vec3 p){
    vec3 i=floor(p),f=fract(p);
    f=f*f*(3.-2.*f);
    vec3 e=vec3(1.,0.,0.);
    return mix(mix(mix(hash(i),hash(i+e.xyy),f.x),mix(hash(i+e.yxy),hash(i+e.xxy),f.x),f.y),
               mix(mix(hash(i+e.yyx),hash(i+e.xyx),f.x),mix(hash(i+e.yxx),hash(i+e.xxx),f.x),f.y),f.z);
}
float turbulence(vec3 p){
    float v=.56*valueNoise(p);
    p=p.yzx*2.08+15.3;
    v+=.26*valueNoise(p);
    p=p.yzx*2.12+9.1;
    return v+.12*valueNoise(p)+.06*valueNoise(p*2.05);
}
vec3 world(vec3 n,vec3 ray,int index){
    float i=float(index);
    float phi=time*(.084+i*.019)+i*1.7;
    vec3 q=n;
    q.xy=mat2(cos(phi),sin(phi),-sin(phi),cos(phi))*q.xy;
    float tilt=i==0.?-.32:(i==1.?.23:.61);
    q.xz=mat2(cos(tilt),sin(tilt),-sin(tilt),cos(tilt))*q.xz;
    float a=turbulence(q*3.1+i*31.);
    float j=turbulence(q*8.+a*1.9);
    float lat=q.z+.16*(a-.5)+.055*(j-.5);
    float belts=turbulence(vec3(q.xy*3.,lat*17.)+j*.5);
    float clouds=turbulence(q*13.+vec3(belts*2.,j,lat*30.));
    float layer=.46*belts+.32*clouds+.22*j;
    vec3 dark,mid,high;
    if(index==0){
        dark=vec3(.094,.021,.015); mid=vec3(.65,.168,.069); high=vec3(1.05,.68,.39);
        layer+=.12*sin(16.*lat+.3);
    }else if(index==1){
        dark=vec3(.005,.062,.15); mid=vec3(.028,.325,.54); high=vec3(.56,.95,1.);
        layer=mix(layer,a,.6)+.07*sin(8.*lat);
    }else{
        dark=vec3(.068,.038,.15); mid=vec3(.25,.23,.49); high=vec3(.91,.82,.79);
        layer=mix(layer,j,.22)+.078*sin(20.*lat);
    }
    vec3 albedo=mix(mix(dark,mid,smoothstep(.22,.51,layer)),high,smoothstep(.48,.75,layer));
    vec3 L=normalize(vec3(-.69,-.38,.83));
    float day=dot(n,L);
    float falloff=smoothstep(-.16,.045,day);
    float rim=1.-clamp(dot(n,-ray),0.,1.);
    vec3 color=albedo*(.041+falloff*(.1+max(day,0.)*.88));
    color+=vec3(.016,.03,.067)*(.64+.36*n.z);
    color+=mix(mid,high,.52)*pow(rim,2.4)*(.16+.51*falloff);
    color+=vec3(.63,.8,1.)*pow(rim,6.)*(.25+.49*falloff);
    return color;
}
vec3 sky(vec3 r){
    // A very sparse field on the sky sphere, fixed in world coordinates.
    vec3 q=r*52.;
    vec3 id=floor(q);
    vec3 star=id+vec3(hash(id),hash(id+113.),hash(id+71.));
    float sparkle=exp(-430.*dot(q-star,q-star))*smoothstep(.72,1.,hash(id+3.1));
    float mist=.5+.5*valueNoise(r*4.);
    return .44*sparkle*vec3(.6,.81,1.)+mist*vec3(.004,.009,.021);
}
float line(float d,float px,float w){
    return 1.-smoothstep(max(0.,w-.55),w+.55,abs(d)/px);
}
float lattice(vec2 x,vec2 dx,float stepSize){
    vec2 d=abs(fract(x*stepSize+.5)-.5)/stepSize;
    return max(line(d.x,dx.x,.5),line(d.y,dx.y,.5));
}
void main(){
    gl_FragDepth=1.;
    if (scene<=0. && grid<=0.) {hdr=vec4(0.,0.,0.,1.);return;}
    vec2 xy=(gl_FragCoord.xy-.5*size)/size.y;
    vec3 dir=-back+(xy.x*right+xy.y*up)/lens;
    vec3 ray=normalize(dir);
    float maxDist=1000.;
    vec3 bg=sky(ray);
    // Analytic ray intersections keep silhouettes round at any camera angle.
    for(int i=0;i<3;i++){
        vec3 delta=planets[i]-eye;
        float along=dot(delta,ray);
        vec3 off=ray*along-delta;
        float d=length(off)/radius;
        if(along<=0.||along>maxDist+radius||d>1.8) continue;
        vec3 air=(i==0?vec3(1.,.36,.18):(i==1?vec3(.15,.64,1.):vec3(.63,.5,1.)));
        if(d>1.){
            bg+=air*(.11*exp(-(d-1.)*8.)+.22*exp(-(d-1.)*44.));
        }else{
            float dz=radius*sqrt(max(0.,1.-d*d));
            float z=along-dz;
            vec3 normal=(off-ray*dz)/radius;
            if(z<maxDist){
                maxDist=z;
                bg=world(normal,ray,i);
                gl_FragDepth=scene>.06?z*dot(ray,-back)/50.:1.;
            }
        }
    }
    bg*=scene;
    float timeOfHit=dot(origin-eye,N)/dot(dir,N);
    vec3 local=eye-origin+timeOfHit*dir;
    vec2 p=vec2(dot(local,U),dot(local,V))/extent;
    vec2 deriv=max(vec2(1e-6),fwidth(p)*size.y/720.);
    if(timeOfHit>0. && grid>0.){
        float visibility=timeOfHit*length(dir)<maxDist ? 1.:1.-scene;
        vec2 box=(1.-abs(p))/deriv;
        float open=smoothstep(18.5,24.7,time);
        float dist=min(box.x,box.y);
        float mask=mix(smoothstep(-.8,.8,dist),1.,open);
        float border=line(dist,1.,1.)*(1.-open);
        float minor=lattice(p,deriv,8.);
        float major=lattice(p,deriv,2.);
        float edge=max(abs(p.x),abs(p.y));
        float corner=smoothstep(.87,.884,min(abs(p.x),abs(p.y)));
        float front=mix(1.-smoothstep(reveal-.14,reveal,edge),1.,open);
        float lines=(.062*minor+.078*major)*mask;
        float ink=(.013+.015*min(1.,edge)+.022*(1.-open)*exp(-.027*max(dist,0.)))*mask+lines+border*(.31+.48*corner);
        vec3 tint=variant==3?vec3(.43,.64,1.):vec3(.28,.65,.92);
        bg*=1.-.24*mask*grid*front*visibility;
        bg+=visibility*grid*tint*(ink*front+.07*(1.-open)*mask*exp(-sq((edge-reveal+.075)/.062)));
        for(int i=0;i<4;i++){
            if(wave[i].w==0.)break;
            vec3 hue=wave[i].w>0.?vec3(.11,.88,1.):vec3(1.,.42,.09);
            float d=length(p-wave[i].xy);
            float dr=abs(d-wave[i].z);
            float pulse=exp(-dr*420.)*1.8+.28*exp(-dr*81.);
            if (variant==2) {
                vec2 delta=abs(p-wave[i].xy);
                float bars=line(delta.x,deriv.x,.9)+line(delta.y,deriv.y,.9);
                pulse+=.64*bars*(1.-smoothstep(wave[i].z*10.,wave[i].z*10.+.24,d));
            }
            bg+=visibility*mask*hue*abs(wave[i].w)*pulse;
        }
    }
    hdr=vec4(bg,1.);
}
