shader_type spatial;
// One jockey, all of him. CUSTOM0 is the place on him at rest, and in w the piece: 0 jacket, 1 cap, 2 breeches, 3 boots,
// 4 skin, 5 goggles and strap, 6 gloves.
#include "silks.gdshaderinc"

uniform int pattern = 0;
uniform vec3 main_colour : source_color;
uniform vec3 second_colour : source_color;
uniform int sleeves = 0;
uniform vec3 sleeve_main : source_color;
uniform vec3 sleeve_second : source_color;
uniform int cap = 0;
uniform vec3 cap_main : source_color;
uniform vec3 cap_second : source_color;
uniform vec3 skin : source_color = vec3(0.70, 0.48, 0.36);
uniform vec3 crown;                         // the middle of the helmet at rest
uniform float wind = 0.0;                   // 0 to 1: how much the jacket blows out
uniform float flutter = 0.0;                // runs on with the race
uniform float wet = 0.0;
uniform float mud = 0.0;

varying vec4 rest;

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 345.45));
	p += dot(p, p + 34.345);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void vertex() {
	rest = CUSTOM0;
	if (rest.w < 0.5) {
		// Loose cloth fills with wind and shivers toward the back.
		bool arm = UV.x > 1.5;
		float loose = arm ? sin(PI * clamp(UV.y, 0.0, 1.0)) : smoothstep(1.0, 0.35, UV.y) * smoothstep(0.0, 0.12, UV.y);
		float ripple = sin(rest.z * 38.0 + flutter * 23.0 + rest.x * 9.0) + 0.6 * sin(rest.z * 61.0 + flutter * 37.0 - rest.x * 14.0);
		VERTEX += NORMAL * wind * loose * (arm ? 0.008 + 0.004 * ripple : 0.018 + 0.006 * ripple);
	}
}

void fragment() {
	int piece = int(rest.w + 0.5);
	vec3 c;
	float rough = 0.7;
	float shine = 0.3;
	if (piece == 0) {
		c = UV.x > 1.5 ? silk_sleeve(vec2(fract(UV.x), UV.y), sleeves, sleeve_main, sleeve_second) : silk_body(UV, pattern, main_colour, second_colour);
		rough = 0.42;
		shine = 0.45;
	} else if (piece == 1) {
		vec3 at = rest.xyz - crown;
		vec2 around = vec2(at.x, -at.z);
		float up = atan(at.y - 0.05 * at.z, length(around)) / (0.5 * PI);
		bool button = length(around) < 0.022;
		bool peak = at.z > 0.100 && up < 0.42;
		vec2 uv = vec2(atan(around.x, around.y) / TAU + 0.5, clamp(up, 0.0, 1.0));
		c = button ? cap_second : peak ? cap_main : silk_cap(uv, cap, cap_main, cap_second);
		rough = 0.36;
		shine = 0.5;
	} else if (piece == 2) {
		c = vec3(0.80, 0.78, 0.73);
		rough = 0.65;
	} else if (piece == 3) {
		c = rest.y > -0.06 ? vec3(0.16, 0.075, 0.035) : vec3(0.018, 0.016, 0.016);      // a brown top to the boot
		rough = 0.22;
		shine = 0.6;
	} else if (piece == 4) {
		c = skin;
		rough = 0.6;
	} else if (piece == 5) {
		c = vec3(0.02, 0.02, 0.025);
		rough = 0.12;
		shine = 0.7;
	} else {
		c = vec3(0.70, 0.66, 0.58);
	}
	if (mud > 0.0) {
		float front = clamp(0.55 + rest.z * 0.9 - rest.y * 0.3, 0.0, 1.0);
		float spots = noise(rest.zy * 34.0 + rest.x * 21.0) * 0.6 + noise(rest.zy * 90.0 + rest.x * 47.0) * 0.4;
		c = mix(c, vec3(0.13, 0.085, 0.055), smoothstep(1.02, 0.92, spots + (1.0 - mud * front) * 0.72) * 0.85);
	}
	float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = c * mix(1.0, 0.78, wet) * (1.0 + 0.25 * edge);
	ROUGHNESS = mix(rough, rough * 0.5, wet);
	SPECULAR = shine;
	RIM = 0.15;
	RIM_TINT = 0.6;
}
