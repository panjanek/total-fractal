// Periodic blue, cream and coral ramp from the original scattering study.
vec3 cyclicRamp(float phase) {
    vec3 sea = vec3(.008,.045,.12);
    vec3 c = mix(sea, vec3(.064,.55,.69), smoothstep(0.,.20,phase));
    c = mix(c,vec3(.99,.97,.68),smoothstep(.20,.40,phase));
    c = mix(c,vec3(.97,.28,.085),smoothstep(.40,.58,phase));
    c = mix(c,vec3(.35,.028,.23),smoothstep(.58,.78,phase));
    return mix(c,sea,smoothstep(.78,1.,phase));
}
