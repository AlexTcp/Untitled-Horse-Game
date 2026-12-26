shader_type spatial;
// Tack. CUSTOM0.w is the piece: 0 leather, 1 steel, 2 the numbered cloth, 3 girth, 4 blinkers, 5 racing saddle, 6 its irons,
// 7 the stock saddle of a pony, 8 the blanket under it, 9 a sheepskin roll on the nose, 10 the barn's halter, 11 its brass,
// 12 and 13 bandages before and behind, 14 the blossoms of a winner's blanket (UV.x from the heart of each to its rim, UV.y
// its own number), 15 the green under them.
// The cloth's UV runs 0 to 1 on each side so that the number reads the right way round from both.
#include "noise.gdshaderinc"

uniform vec3 cloth : source_color;
uniform vec3 number_colour : source_color;
uniform int number = 1;
uniform sampler2D numbers : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 bridle : source_color = vec3(0.36, 0.20, 0.12);
uniform vec3 hood : source_color;
uniform vec3 trim : source_color;
uniform vec3 roll : source_color = vec3(0.9);
uniform vec3 wrap_front : source_color = vec3(0.9);
uniform vec3 wrap_hind : source_color = vec3(0.9);
uniform vec3 flower_one : source_color = vec3(0.48, 0.12, 0.17);
uniform vec3 flower_other : source_color = vec3(0.95, 0.92, 0.84);
uniform vec3 flower_heart : source_color = vec3(0.88, 0.69, 0.30);
uniform float wet = 0.0;
uniform float mud = 0.0;
uniform vec3 mud_colour : source_color = vec3(0.37, 0.29, 0.22);

varying vec4 rest;

// The normal of a surface with this height, in metres, drawn on it.
vec3 raised(vec3 n, vec3 at, float height) {
	vec3 dx = dFdx(at), dy = dFdy(at);
	vec3 r1 = cross(dy, n), r2 = cross(n, dx);
	float det = dot(dx, r1);
	return normalize(abs(det) * n - sign(det) * (dFdx(height) * r1 + dFdy(height) * r2));
}

void vertex() {
	rest = CUSTOM0;
}

void fragment() {
	int piece = int(rest.w + 0.5);
	vec3 c;
	float rough = 0.6;
	float metal = 0.0;
	float fine = 1.0 - smoothstep(0.002, 0.008, fwidth(rest.y) + fwidth(rest.z));
	if (piece == 0) {
		c = bridle * (0.9 + 0.2 * noise(rest.zy * 90.0));
		rough = 0.45;
	} else if (piece == 5) {
		c = vec3(0.105, 0.036, 0.016);
		rough = 0.42;
	} else if (piece == 9) {
		// Fleece: curls that catch the light.
		float curl = noise(rest.zy * 210.0 + rest.x * 150.0) * 0.6 + noise(rest.xy * 430.0 + rest.z * 300.0) * 0.4;
		c = roll * (0.70 + 0.48 * curl);
		NORMAL = raised(NORMAL, VERTEX, 0.0035 * curl * fine);
		rough = 1.0;
	} else if (piece == 10) {
		float down = dot(rest.xyz - vec3(0.0, 1.930, 1.150), vec3(0.0, -0.756, 0.655)), out_ = dot(rest.xyz - vec3(0.0, 1.930, 1.150), vec3(0.0, 0.655, 0.756));
		c = vec3(0.115, 0.045, 0.020) * (0.85 + 0.3 * noise(rest.zy * 70.0));
		rough = 0.36;
		// The brass plate with the name on the cheek piece.
		if (abs(rest.x) > 0.06 && down > 0.155 && down < 0.225 && out_ < -0.09) {
			float letters = step(0.45, noise(vec2(down * 420.0, 3.0))) * step(abs(down - 0.19), 0.026);
			c = vec3(0.72, 0.50, 0.20) * (1.0 - 0.35 * letters * fine);
			metal = 0.75;
			rough = 0.24;
		}
	} else if (piece == 11) {
		c = vec3(0.72, 0.50, 0.20);
		metal = 0.8;
		rough = 0.22;
	} else if (piece == 14) {
		c = mix(flower_one, flower_other, step(0.64, UV.y)) * (0.90 + 0.22 * fract(UV.y * 37.0));
		c *= mix(0.62, 1.10, smoothstep(0.20, 0.95, UV.x));
		c = mix(flower_heart, c, smoothstep(0.17, 0.27, UV.x));
		rough = 0.9;
	} else if (piece == 15) {
		c = vec3(0.075, 0.165, 0.050) * (0.6 + 0.9 * UV.y);
		rough = 0.9;
	} else if (piece >= 12) {
		// Turns of the bandage: each lies over the one before.
		vec2 axis = piece == 12 ? vec2(0.1265, 0.522) : vec2(0.1252, -0.736);
		float turn = atan(abs(rest.x) - axis.x, rest.z - axis.y) / TAU;
		float lap = fract(rest.y / 0.034 + turn);
		c = (piece == 12 ? wrap_front : wrap_hind) * (0.78 + 0.22 * smoothstep(0.0, 0.16, lap)) * (0.94 + 0.12 * noise(rest.zy * 300.0));
		NORMAL = raised(NORMAL, VERTEX, 0.0024 * smoothstep(0.0, 0.10, lap) * (1.0 - 0.6 * lap) * fine);
		rough = 0.95;
	} else if (piece == 7) {
		c = vec3(0.225, 0.092, 0.038) * (0.80 + 0.35 * noise(rest.zy * 46.0 + rest.x * 20.0));
		rough = 0.38;
	} else if (piece == 8) {
		// Woven, with two bands of the second colour round its edge.
		vec2 in_ = vec2(min(0.405 - rest.z, rest.z + 0.290), rest.y - 1.045);
		float edge = min(in_.x, in_.y * 0.9);
		c = mix(cloth, number_colour, smoothstep(0.018, 0.021, edge) * smoothstep(0.044, 0.041, edge) + smoothstep(0.056, 0.058, edge) * smoothstep(0.068, 0.066, edge));
		c *= 0.86 + 0.28 * noise(rest.zy * 420.0);
		rough = 0.95;
	} else if (piece == 1 || piece == 6) {
		c = vec3(0.62, 0.63, 0.65);
		rough = 0.28;
		metal = 0.8;
	} else if (piece == 2) {
		c = cloth;
		// The number stands toward the back of the cloth, clear of the rider's leg.
		vec2 at = (UV - vec2(rest.x > 0.0 ? 0.32 : 0.0, 0.10)) / vec2(0.68, 0.84);
		if (number > 0 && at.x > 0.0 && at.x < 1.0 && at.y > 0.0 && at.y < 1.0) {
			vec2 cell = vec2(float((number - 1) % 4), float((number - 1) / 4));
			c = mix(c, number_colour, texture(numbers, (cell + at) / 4.0).a);
		}
		rough = 0.75;
	} else if (piece == 3) {
		c = vec3(0.62, 0.58, 0.50);
		rough = 0.8;
	} else {
		// The hood in the stable's colours, its edges and the cup over the eye bound in the second.
		float down = dot(rest.xyz - vec3(0.0, 1.930, 1.150), vec3(0.0, -0.756, 0.655)), out_ = dot(rest.xyz - vec3(0.0, 1.930, 1.150), vec3(0.0, 0.655, 0.756));
		float cup = length(vec2(down - 0.190, out_ + 0.050));
		float bound = max(smoothstep(0.052, 0.050, cup) * smoothstep(0.036, 0.038, cup), smoothstep(0.303, 0.306, down - 0.06 * min(0.0, out_ + 0.05)));
		bound = max(bound, smoothstep(0.0085, 0.0070, abs(rest.x)) * step(-0.02, out_ + 0.03));
		c = mix(hood, trim, bound);
		rough = 0.75;
	}
	if (mud > 0.0)
		c = mix(c, mud_colour, spattered(rest.zy, mud * (0.45 + 0.35 * smoothstep(1.5, 1.1, rest.y))) * 0.8);      // the number stays readable
	ALBEDO = c * mix(1.0, 0.72, wet);
	ROUGHNESS = mix(rough, rough * 0.55, wet);
	METALLIC = metal;
	SPECULAR = 0.4;
}
