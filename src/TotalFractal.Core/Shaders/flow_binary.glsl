// Circular restricted binary in rotating coordinates. Separation, total GM
// and angular speed are one. Zero softening gives point-mass gravity.
uniform float mu, exitRadius;

vec2 gravity(vec2 r, float eps2) {
    float u = inversesqrt(dot(r,r) + eps2);
    return -r*(u*u*u);
}

vec4 binaryRate(vec4 s, float eps2) {
    vec2 r = s.xy + vec2(mu,0);
    vec2 g = mix(gravity(r,eps2), gravity(r-vec2(1,0),eps2), mu);
    return vec4(s.zw, s.xy + 2.*vec2(s.w,-s.z) + g);
}

vec4 binaryStep(vec4 s, float h, float eps2) {
    vec4 a = binaryRate(s,eps2), b = binaryRate(s+.5*h*a,eps2);
    vec4 c = binaryRate(s+.5*h*b,eps2), d = binaryRate(s+h*c,eps2);
    return (h/6.)*(a+2.*(b+c)+d);
}
