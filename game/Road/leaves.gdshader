shader_type spatial;
render_mode specular_disabled, diffuse_burley;
// The trees of the map: trunks in the colour of their corners, crowns in the colour of the season, which turns under them.

#include "country.gdshaderinc"

uniform vec3 before[5] : source_color;
uniform vec3 after[5] : source_color;

varying vec2 at;
varying vec3 leaf;
varying vec3 form;

vec3 one_of(vec3 all[5], float which) {
	float n = which * 4.999;
	return all[int(n)];
}

void vertex() {
	// x: when its season turns. y: which of the colours. z: how light. w: how it stirs.
	vec4 own = INSTANCE_CUSTOM;
	at = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz;
	float turned = smoothstep(-0.01, 0.05, come(at, own.x * 4.0 - 1.0));
	leaf = mix(one_of(before, own.y), one_of(after, own.y), turned) * (0.80 + 0.40 * own.z);
	form = VERTEX * 1.0;
	float high = VERTEX.y;
	VERTEX.xz += vec2(sin(TIME * 1.3 + own.w * 40.0 + at.x), cos(TIME * 1.1 + own.w * 31.0 + at.y)) * 0.012 * high;
	// Crowns are not turned on a lathe.
	if (COLOR.a < 0.5)
		VERTEX += NORMAL * (noise(form.xz * 46.0 + own.w * 90.0 + form.y * 31.0) - 0.5) * 0.030;
}

void fragment() {
	bool crown = COLOR.a < 0.5;
	vec3 color = crown ? leaf : pow(COLOR.rgb, vec3(2.2));
	// Little strokes of the brush, and shade under the crown.
	if (crown) {
		float dab = noise(form.xy * 95.0 + at * 13.0) * 0.5 + noise(form.zy * 95.0 + at * 17.0) * 0.5;
		color *= 0.80 + 0.40 * dab;
	}
	ALBEDO = color * overcast(at);
	ROUGHNESS = 1.0;
}

void light() {
	// Leaves let the light through: their shade is green, not black.
	float to = dot(NORMAL, LIGHT) * 0.5 + 0.5;
	DIFFUSE_LIGHT += ATTENUATION * LIGHT_COLOR / PI * mix(smoothstep(0.25, 0.95, to), 1.0, 0.16);
}
