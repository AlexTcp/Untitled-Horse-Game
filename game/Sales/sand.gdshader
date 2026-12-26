shader_type spatial;
// The floor of the sales pavilion, seen from above by its distance from the middle: sand in the ring, raked in circles and
// trodden where the horses are led, and old bricks laid round it.

#include "res://game/Figures/noise.gdshaderinc"

uniform float edge = 5.0;           // where the ring ends
uniform float path = 3.45;          // where the horses walk

varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

// How high the sand lies.
float heaped(vec2 p) {
	float r = length(p);
	float trodden = smoothstep(1.05, 0.30, abs(r - path) + 0.30 * (noise(p * 1.3) - 0.5));
	float rake = 0.5 + 0.5 * sin(r * 78.0 + 2.4 * noise(p * 0.9));
	float steps = noise(p * 7.5) * noise(p * 13.0 + 7.0);
	return mix(rake * 0.010, steps * 0.075, trodden) + 0.004 * noise(p * 46.0);
}

void fragment() {
	float r = length(at);
	vec3 up = vec3(0.0, 1.0, 0.0);
	vec3 c;
	if (r < edge + 0.1) {
		float e = 0.018;
		float here = heaped(at);
		up = normalize(vec3(here - heaped(at + vec2(e, 0.0)), e, here - heaped(at + vec2(0.0, e))));
		float trodden = smoothstep(1.05, 0.30, abs(r - path) + 0.30 * (noise(at * 1.3) - 0.5));
		c = mix(vec3(0.62, 0.47, 0.32), vec3(0.50, 0.365, 0.24), trodden);
		c *= 0.86 + 0.20 * noise(at * 3.1) + 0.10 * (noise(at * 90.0) - 0.5) + 6.0 * (here - 0.012);
		ROUGHNESS = 0.96;
	} else {
		// Rings of bricks, each a little shifted.
		float ring = floor(r / 0.125);
		float turn = atan(at.y, at.x) / TAU + 0.5;
		float many = floor(ring * 0.125 * TAU / 0.27);
		vec2 cell = vec2(turn * many + 0.5 * mod(ring, 2.0) + hash(vec2(ring, 3.0)), r / 0.125);
		vec2 inside = abs(fract(cell) - 0.5);
		float joint = max(smoothstep(0.455, 0.485, inside.x), smoothstep(0.41, 0.47, inside.y));
		float own = hash(vec2(mod(floor(cell.x), many), ring));
		c = mix(vec3(0.235, 0.120, 0.085), vec3(0.330, 0.185, 0.125), own) * (0.85 + 0.3 * noise(at * 9.0));
		c = mix(c, vec3(0.085, 0.066, 0.055), joint);
		ROUGHNESS = mix(0.62, 0.95, joint);
	}
	ALBEDO = c;
	SPECULAR = 0.25;
	NORMAL = normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz);
}
