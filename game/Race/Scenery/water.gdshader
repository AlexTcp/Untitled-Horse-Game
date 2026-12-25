shader_type spatial;
// Still or choppy water. It mirrors the painted sky, and the ripples give it its broken bands of light.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 deep : source_color = vec3(0.15, 0.28, 0.30);
uniform float chop = 0.5;                // height of the ripples
uniform float swell = 0.0;               // long waves that run toward the shore, with foam on them

varying vec3 world;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float ripples(vec2 p) {
	return noise(p * vec2(0.55, 1.5) + vec2(TIME * 0.35, TIME * 0.6)) + 0.6 * noise(p * vec2(1.7, 3.9) - vec2(TIME * 0.5, TIME * 0.8));
}

void fragment() {
	vec2 p = world.xz;
	float foot = max(length(dFdx(p)), length(dFdy(p)));
	// Ripples smaller than a pixel are not drawn one by one: the water only gets duller.
	float seen = clamp(1.1 - foot * 0.9, 0.0, 1.0);
	float e = 0.15 + foot;
	float h = ripples(p);
	vec2 slope = vec2(ripples(p + vec2(e, 0.0)) - h, ripples(p + vec2(0.0, e)) - h) / e;
	vec3 bump = normalize(vec3(-slope.x * chop * 0.10 * seen, 1.0, -slope.y * chop * 0.10 * seen));
	float wind = noise(p * vec2(0.012, 0.045) + TIME * 0.02);              // broad cat's paws
	ALBEDO = deep * (0.82 + 0.36 * wind);
	if (swell > 0.0) {
		float roll = fract((p.y + 10.0 * noise(p * 0.02)) / 26.0 + TIME * 0.05);
		float foam = smoothstep(0.90, 1.0, roll) * smoothstep(0.35, 0.65, noise(p * vec2(0.06, 0.2) + TIME * 0.05));
		ALBEDO = mix(ALBEDO, vec3(0.86, 0.88, 0.86), foam * swell);
	}
	ROUGHNESS = mix(0.22, 0.07, seen) + 0.10 * wind;
	SPECULAR = 0.55;
	NORMAL = normalize((VIEW_MATRIX * vec4(bump, 0.0)).xyz);
}
