shader_type spatial;
// One jockey, all of him. CUSTOM0 is the place on him at rest, and in w the piece: 0 jacket, 1 cap, 2 breeches, 3 boots,
// 4 skin, 5 goggles, 6 gloves, 7 the strap under the chin.
#include "noise.gdshaderinc"
#include "silks.gdshaderinc"
#include "face.gdshaderinc"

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
uniform vec3 hair : source_color = vec3(0.16, 0.11, 0.08);
uniform vec3 eyes : source_color = vec3(0.24, 0.17, 0.11);
uniform vec3 lips : source_color = vec3(0.62, 0.34, 0.29);
uniform float age = 0.25;
uniform float beard = 0.0;
uniform float joy = 0.0;                    // 1 beams
uniform vec3 crown;                         // the middle of the helmet at rest
uniform float wind = 0.0;                   // 0 to 1: how much the jacket blows out
uniform float flutter = 0.0;                // runs on with the race
uniform float wet = 0.0;
uniform float mud = 0.0;
uniform vec3 mud_colour : source_color = vec3(0.37, 0.29, 0.22);

varying vec4 rest;

// A place on the head as the face wants it: at rest he looks a little downward.
vec3 on_head(vec3 at) {
	vec3 from = at - vec3(0.0, 0.447, 0.478);
	return vec3(from.x, 0.9988 * from.y + 0.0499 * from.z, 0.9988 * from.z - 0.0499 * from.y);
}

// Folds in thin cloth, from a height in metres: the light falls on them, the outline stays.
vec3 creased(vec3 normal, vec3 place, float height) {
	vec3 across = dFdx(place);
	vec3 down = dFdy(place);
	vec3 one = cross(down, normal);
	vec3 two = cross(normal, across);
	float size = dot(across, one);
	return normalize(abs(size) * normal - sign(size) * (dFdx(height) * one + dFdy(height) * two));
}

void vertex() {
	rest = CUSTOM0;
	if (joy > 0.0 && abs(rest.w - 4.0) < 0.5)
		VERTEX += NORMAL * joy * cheeks(on_head(rest.xyz));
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
	float dark = 1.0;
	float px = max(length(fwidth(rest.xyz)), 0.0002);
	float near = 1.0 - smoothstep(0.004, 0.011, px);
	if (piece == 0) {
		// Loose silk lies in folds: round the arms, and slanting down the body.
		vec2 at = UV.x > 1.5 ? vec2(fract(UV.x) * 4.0, UV.y * 13.0 + 0.8 * sin(UV.x * TAU)) : vec2(UV.x * 15.0 + UV.y * 4.0, UV.y * 5.0);
		float fold = noise(at) + 0.45 * noise(at * 2.1 + 7.0);
		NORMAL = creased(NORMAL, VERTEX, 0.0050 * fold * (1.0 - smoothstep(0.005, 0.014, px)));
		c = UV.x > 1.5 ? silk_sleeve(vec2(fract(UV.x), UV.y), sleeves, sleeve_main, sleeve_second) : silk_body(UV, pattern, main_colour, second_colour);
		rough = 0.50;
		shine = 0.40;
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
		vec3 h = on_head(rest.xyz);
		float mouth;
		c = face(h, skin, hair, eyes, lips, age, joy, near, dark, mouth);
		// Not shaved since yesterday, and hair below the cap behind the ears.
		float jaw = smoothstep(-0.026, -0.042, h.y + 0.30 * max(0.0, 0.050 - h.z)) * smoothstep(-0.128, -0.112, h.y) * smoothstep(-0.010, 0.010, h.z);
		c = mix(c, hair * (0.75 + 0.5 * noise(vec2(atan(h.x, h.z) * 60.0, h.y * 420.0))), clamp(jaw * (1.0 - 0.85 * mouth) * beard, 0.0, 0.92));
		c = mix(c, hair * (0.8 + 0.4 * noise(vec2(atan(h.x, h.z) * 50.0, h.y * 60.0))), smoothstep(-0.050, -0.030, h.y) * smoothstep(0.004, -0.014, h.z) * step(abs(h.x), 0.0765));
		rough = 0.6;
	} else if (piece == 5) {
		c = vec3(0.02, 0.02, 0.025);
		rough = 0.12;
		shine = 0.7;
	} else if (piece == 7) {
		c = vec3(0.035, 0.035, 0.040);
		rough = 0.6;
	} else {
		c = vec3(0.70, 0.66, 0.58);
	}
	if (mud > 0.0) {
		// It flies in from the front, so face, chest and knees take most of it.
		float front = clamp(0.55 + rest.z * 1.0 - rest.y * 0.25, 0.15, 1.05);
		c = mix(c, mud_colour * (0.8 + 0.4 * noise(rest.zy * 37.0)), spattered(rest.zy + rest.x * vec2(1.7, 0.9), mud * front));
	}
	float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = c * dark * mix(1.0, 0.78, wet) * (1.0 + 0.25 * edge);
	ROUGHNESS = mix(rough, rough * 0.5, wet);
	SPECULAR = shine;
	RIM = 0.15;
	RIM_TINT = 0.6;
}
