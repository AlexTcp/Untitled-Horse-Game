shader_type spatial;

// Polished walnut. Each board of the models carries its own tone, and how deep it lies in a corner, in its vertex colours.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 pale : source_color = vec3(0.60, 0.36, 0.21);
uniform vec3 dark : source_color = vec3(0.25, 0.125, 0.070);
// Which way the grain runs: 0 up, 1 along x, 2 along z.
uniform float lying = 0.0;
uniform float polish = 0.34;

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = lying > 1.5 ? vec2(at.x + at.y * 0.8, at.z) : lying > 0.5 ? vec2(at.y + at.z * 0.8, at.x) : vec2(at.x + at.z * 0.8, at.y);
	// Rings of the tree, cut lengthwise: long arches that wander.
	float bent = 1.7 * noise(vec2(p.x * 4.3 + 3.0, p.y * 0.75)) + 0.5 * noise(vec2(p.x * 12.0, p.y * 2.3 + 9.0));
	float ring = 0.5 + 0.5 * sin(p.x * 46.0 + bent * 7.5);
	float pores = noise(vec2(p.x * 390.0, p.y * 7.0));
	float shade = clamp(0.24 + 0.44 * ring * ring + 0.22 * noise(vec2(p.x * 90.0, p.y * 3.0)) + 0.16 * (pores - 0.5), 0.0, 1.0);
	ALBEDO = mix(dark, pale, shade) * COLOR.rgb;
	ROUGHNESS = polish + 0.12 * pores;
	SPECULAR = 0.5;
}
