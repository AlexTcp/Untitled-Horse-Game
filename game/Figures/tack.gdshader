shader_type spatial;
// Tack. CUSTOM0.w is the piece: 0 leather, 1 steel, 2 the numbered cloth, 3 girth, 4 blinkers, 5 racing saddle, 6 its irons,
// 7 the stock saddle of a pony, 8 the blanket under it.
// The cloth's UV runs 0 to 1 on each side so that the number reads the right way round from both.
#include "noise.gdshaderinc"

uniform vec3 cloth : source_color;
uniform vec3 number_colour : source_color;
uniform int number = 1;
uniform sampler2D numbers : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float wet = 0.0;
uniform float mud = 0.0;
uniform vec3 mud_colour : source_color = vec3(0.37, 0.29, 0.22);

varying vec4 rest;

void vertex() {
	rest = CUSTOM0;
}

void fragment() {
	int piece = int(rest.w + 0.5);
	vec3 c;
	float rough = 0.6;
	float metal = 0.0;
	if (piece == 0 || piece == 5) {
		c = vec3(0.105, 0.036, 0.016);
		rough = 0.42;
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
		if (at.x > 0.0 && at.x < 1.0 && at.y > 0.0 && at.y < 1.0) {
			vec2 cell = vec2(float((number - 1) % 4), float((number - 1) / 4));
			c = mix(c, number_colour, texture(numbers, (cell + at) / 4.0).a);
		}
		rough = 0.75;
	} else if (piece == 3) {
		c = vec3(0.62, 0.58, 0.50);
		rough = 0.8;
	} else {
		c = vec3(0.028, 0.060, 0.040);
		rough = 0.7;
	}
	if (mud > 0.0)
		c = mix(c, mud_colour, spattered(rest.zy, mud * (0.45 + 0.35 * smoothstep(1.5, 1.1, rest.y))) * 0.8);      // the number stays readable
	ALBEDO = c * mix(1.0, 0.72, wet);
	ROUGHNESS = mix(rough, rough * 0.55, wet);
	METALLIC = metal;
	SPECULAR = 0.4;
}
