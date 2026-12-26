shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;
// The cloth behind a portrait: dark, loosely painted, lighter behind the shaded side of the sitter.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 dark : source_color = vec3(0.10, 0.09, 0.06);
uniform vec3 light : source_color = vec3(0.35, 0.29, 0.18);
uniform vec2 glow = vec2(0.24, 0.34);          // where it is lightest, from the upper left corner
uniform float own = 0.0;                        // every sitter has another piece of it

void fragment() {
	vec2 p = UV * vec2(1.0, 1.25) + own * 13.7;
	float cloud = 0.55 * noise(p * 3.1) + 0.30 * noise(p * 7.3 + 5.0) + 0.15 * noise(p * 17.0 + 9.0);
	// Long strokes, the way an arm swings.
	vec2 q = vec2(p.x * 0.86 + p.y * 0.51, p.y * 0.86 - p.x * 0.51);
	float strokes = 0.6 * noise(q * vec2(5.0, 34.0)) + 0.4 * noise(q * vec2(9.0, 71.0) + 3.0);
	float near = 1.0 - smoothstep(0.02, 0.62, length((UV - glow) * vec2(1.0, 1.05)));
	float tone = clamp(near * (0.70 + 0.75 * (cloud - 0.5)) + 0.22 * (strokes - 0.5) + 0.12 * (cloud - 0.5), 0.0, 1.0);
	ALBEDO = mix(dark, light, tone);
}
