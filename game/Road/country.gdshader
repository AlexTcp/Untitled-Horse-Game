shader_type spatial;
render_mode specular_schlick_ggx;
// The painted map on its relief. Two sets of colours lie under the lines of the pen, and the next season spreads over the old
// one from the road. See tools/prints/country_map.py.

#include "country.gdshaderinc"

uniform sampler2D ink : filter_linear_mipmap_anisotropic, repeat_disable; // red: black ink, green: burgundy, blue: water
uniform sampler2D before : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D after : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec2 size = vec2(48.0, 27.0);
uniform vec3 paper : source_color = vec3(0.965, 0.925, 0.831);
uniform vec3 black : source_color = vec3(0.20, 0.14, 0.10);
uniform vec3 burgundy : source_color = vec3(0.43, 0.09, 0.14);

varying vec2 at;
varying float turns;

void vertex() {
	at = VERTEX.xz;
	turns = UV2.x;
}

void fragment() {
	vec2 uv = at / size + 0.5;
	vec3 lines = texture(ink, uv).rgb;
	// Seen from close by the pen keeps its sharp edge.
	float close = clamp(1.0 / max(length(dFdx(uv) * vec2(textureSize(ink, 0))), 0.2), 1.0, 4.0);
	lines.rg = min(clamp((lines.rg - 0.60) * close + 0.60, 0.0, 1.0), 1.0 - (1.0 - lines.rg) * 0.6);
	float here = come(at, turns);
	float turned = smoothstep(-0.012, 0.018, here);
	vec3 wash = mix(texture(before, uv).rgb, texture(after, uv).rgb, turned);
	// Wet paint gathers at its edge.
	float edge = exp(-abs(here - 0.004) * 70.0) * step(0.001, abs(front + 1.0));
	wash *= 1.0 - edge * 0.22 * (1.0 - wash);
	// The paper has a grain, which the paint settles into.
	float grain = noise(at * 38.0) * 0.6 + noise(at * 83.0) * 0.4;
	vec3 color = paper * wash * (0.965 + 0.07 * grain);
	color = mix(black, color, smoothstep(0.0, 1.0, lines.r));
	color = mix(burgundy, color, lines.g);
	// Glints come and go on the water.
	vec2 cell = vec2(at.x * 5.0, at.y * 15.0);
	float glint = smoothstep(0.80, 0.98, noise(cell + vec2(TIME * 0.35, 0.0))) * smoothstep(0.35, 0.75, noise(at * 1.4 + TIME * 0.11));
	color += lines.b * glint * 0.30;
	ALBEDO = color * overcast(at);
	ROUGHNESS = 0.94;
	SPECULAR = 0.12;
}
