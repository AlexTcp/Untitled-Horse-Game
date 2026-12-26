shader_type spatial;
// The crown of a tree. Its light and shade were worked out when it was built (COLOR). What colour it has is a matter of
// the time of year and of the tree.

#include "res://game/Figures/noise.gdshaderinc"
#include "foliage.gdshaderinc"

varying vec3 one;
varying vec3 other;
varying vec3 place;

void vertex() {
	vec3 a, b;
	worn(INSTANCE_CUSTOM, a, b);
	one = a;
	other = b;
	place = VERTEX + INSTANCE_CUSTOM.x * 40.0;
	// The top moves in the wind, the lower branches hardly.
	float loose = max(VERTEX.y - 2.5, 0.0) * 0.006;
	VERTEX.x += loose * (sin(TIME * 1.1 + INSTANCE_CUSTOM.x * 40.0 + VERTEX.y * 0.35) + 0.4 * sin(TIME * 2.7 + VERTEX.x * 1.3));
}

void fragment() {
	// A tree does not turn all at once: some branches go ahead of the rest.
	float turned = smoothstep(0.36, 0.64, 0.65 * noise(place.xy * 0.55 + place.z * 0.31) + 0.35 * noise(place.zy * 1.7 + 9.0));
	vec3 leaf = mix(one, other, turned);
	// Down in the folds a green crown goes blue, a red one to wine, a pink one to mauve.
	float warm = clamp(0.25 + 3.0 * (leaf.r - leaf.g), 0.0, 1.0);
	float bright = clamp((COLOR.g - 0.36) / 0.62, 0.0, 1.2);
	ALBEDO = mix(leaf * mix(vec3(0.22, 0.36, 0.44), vec3(0.42, 0.26, 0.36), warm), leaf * mix(vec3(1.02, 1.0, 0.84), vec3(1.04, 1.0, 0.96), warm), bright);
	ROUGHNESS = 0.85;
	SPECULAR = 0.2;
	BACKLIGHT = leaf * 0.30 * bright;
}
