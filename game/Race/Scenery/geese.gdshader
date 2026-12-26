shader_type spatial;
render_mode cull_disabled;
// One goose. INSTANCE_CUSTOM: how far the wings are open, the beat from 0 to 1, and a number of its own.

#include "res://game/Race/Scenery/geese.gdshaderinc"

varying vec3 tint;

void vertex() {
	vec3 at = VERTEX, normal = NORMAL;
	fly(at, normal, COLOR.g, INSTANCE_CUSTOM.xy);
	VERTEX = at;
	NORMAL = normal;
	float grey = step(0.70, fract(INSTANCE_CUSTOM.z * 7.3));
	tint = COLOR.r > 0.75 ? vec3(0.75, 0.30, 0.08) : COLOR.r > 0.25 ? vec3(0.05, 0.05, 0.06) : mix(vec3(0.82, 0.82, 0.79), vec3(0.42, 0.38, 0.33), grey);
}

void fragment() {
	ALBEDO = tint;
	ROUGHNESS = 0.85;
	SPECULAR = 0.2;
}
