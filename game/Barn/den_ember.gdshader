shader_type spatial;

// What lies in the fire: logs that glow through the cracks of their bark, and the bed of coals under them.

#include "res://game/Figures/noise.gdshaderinc"

uniform float time = 0.0;
uniform float coals = 0.0;   // 1 for the bed
uniform float strength = 1.0;

varying vec3 at;

void vertex() {
	at = VERTEX;
}

void fragment() {
	vec2 p = coals > 0.5 ? at.xz * vec2(26.0, 30.0) : vec2(at.x * 24.0, (at.y + at.z) * 38.0);
	float lumps = noise(p) * 0.6 + noise(p * 2.7 + 9.0) * 0.4;
	float crack = 1.0 - smoothstep(0.02, 0.13, abs(noise(p * 0.9 + 21.0) - 0.5));
	float middle = exp(-pow(at.x / 0.24, 2.0));
	// Somewhere a draught wakes them up, somewhere else they fall asleep.
	float breath = 0.55 + 0.45 * noise(vec2(at.x * 5.0 + time * 0.23, time * 0.5 + at.z * 4.0));
	vec3 bark = COLOR.rgb * mix(vec3(0.055, 0.042, 0.036), vec3(0.17, 0.13, 0.105), lumps);
	float hot;
	if (coals > 0.5) {
		bark = mix(vec3(0.05, 0.045, 0.045), vec3(0.30, 0.28, 0.265), lumps) * COLOR.rgb;
		hot = middle * smoothstep(0.35, 0.75, lumps + 0.25 * breath) * 1.4;
	} else {
		// They burn from below.
		hot = middle * (0.95 * crack + 0.35 * smoothstep(0.50, 0.75, lumps)) * smoothstep(0.36, 0.17, at.y - 0.02 * lumps);
	}
	hot *= breath * strength;
	ALBEDO = bark;
	EMISSION = mix(vec3(0.95, 0.075, 0.006), vec3(1.0, 0.36, 0.05), clamp(hot, 0.0, 1.0)) * hot * 3.4;
	ROUGHNESS = 0.95;
	SPECULAR = 0.2;
}
