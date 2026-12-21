layout(local_size_x=8,local_size_y=8) in;
layout(std430,binding=0) buffer Image { uint failures; uint outPixel[]; };
uniform ivec2 res, offsetPx;
uniform int ss, steps;
uniform vec3 view;
uniform int primaryMap, secondaryMap;
uniform float duration, stepSize;
const float colorScale = 1.;
const float pi = 3.14159265359;
#include "palette.glsl"

// Last partial step allows the horizon to move continuously in a movie.
float dt(int i) { return i == steps-1 ? max(0.,duration-stepSize*float(i)) : stepSize; }

vec3 field(vec2 q);
vec3 failedSample() {
    atomicAdd(failures, 1u);
    return vec3(0);
}

void main() {
    ivec2 ij = ivec2(gl_GlobalInvocationID.xy) + offsetPx;
    if (any(greaterThanEqual(ij, res))) return;
    vec3 rgb = vec3(0);
    for (int j=0; j<ss; ++j)
    for (int i=0; i<ss; ++i) {
        vec2 uv = vec2(ij) + (vec2(i,j)+.5)/float(ss);
        vec2 q = view.xy + (2.*uv-vec2(res))*(view.z/float(res.y));
        vec3 c = field(q);
        if (any(isnan(c)) || any(isinf(c))) c = failedSample();
        c = clamp(c,0.,1.);
        rgb += c*c;
    }
    outPixel[ij.x+ij.y*res.x] = packUnorm4x8(vec4(sqrt(rgb.bgr)/float(ss),1.));
}
