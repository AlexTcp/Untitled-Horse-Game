shader_type spatial;
render_mode blend_mix, depth_draw_never, shadows_disabled;
// What a tree has let fall: a round of its own petals or leaves, thick at the trunk and thin at the edge.

#include "res://game/Figures/noise.gdshaderinc"
#include "foliage.gdshaderinc"

varying vec3 one;
varying vec3 other;
varying vec2 world;

void vertex() {
	vec3 a, b;
	worn(INSTANCE_CUSTOM, a, b);
	one = a;
	other = b;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	vec2 at = UV * 2.0 - 1.0;
	float foot = max(length(dFdx(world)), length(dFdy(world)));
	float specks = mix(0.5, noise(world * 9.0), clamp(1.4 - foot * 9.0, 0.0, 1.0));
	float heaps = 0.6 * noise(world * 0.8) + 0.4 * noise(world * 2.6 + 7.0);
	float thick = 1.0 - smoothstep(0.15, 1.0, length(at) + 0.30 * (heaps - 0.5));
	ALBEDO = mix(one, other, smoothstep(0.35, 0.65, specks)) * (0.62 + 0.45 * specks);
	ALPHA = 0.85 * smoothstep(0.62 - 0.55 * thick, 0.92 - 0.55 * thick, 0.5 * specks + 0.5 * heaps + 0.12) * smoothstep(0.0, 0.25, thick);
	ROUGHNESS = 0.95;
	SPECULAR = 0.1;
}
