#version 450 core
layout(location=0) out vec4 outColor;
uniform sampler2D hdr;
uniform vec2 size;
uniform float scene, supersample;
void main(){
    vec2 uv=gl_FragCoord.xy*supersample/size;
    vec3 light=textureLod(hdr,uv,log2(supersample)).rgb;
    float lod=log2(size.y/720.);
    for(int i=1;i<=4;i++){
        float l=clamp(1.63*float(i)+lod,0.,9.);
        light+=textureLod(hdr,uv,l).rgb*(.12-.015*float(i));
    }
    light*=1.-scene*.42*dot(uv-.5,uv-.5);
    // Filmic shoulder retaining the hue of overlapping dots.
    float peak=max(light.r,max(light.g,light.b));
    vec3 col=light/max(peak,1.e-6);
    col=mix(col,vec3(1.),.73*smoothstep(1.7,9.,peak));
    col*=1.-exp(-peak);
    outColor=vec4(pow(col,vec3(.76)),1.);
}
