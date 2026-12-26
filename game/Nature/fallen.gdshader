shader_type spatial;
render_mode cull_disabled, world_vertex_coords, shadows_disabled;
// Single petals, daisies or leaves on the grass near the camera. The ground plan says where they lie; further off the
// ground itself is painted with them.

#include "res://game/Race/Scenery/courses.gdshaderinc"

uniform float reach = 40.0;
uniform float size = 0.08;

varying vec3 tint;

void vertex() {
	vec3 foot = MODEL_MATRIX[3].xyz;
	float far = distance(foot, CAMERA_POSITION_WORLD);
	float grown = size * (0.7 + 0.6 * INSTANCE_CUSTOM.y) * (1.0 + 0.03 * far) * step(INSTANCE_CUSTOM.x, litter_at(foot.xz, place_at(foot.xz))) * smoothstep(reach, reach * 0.75, far);
	VERTEX = foot + (VERTEX - foot) * grown + vec3(0.0, 0.040 + 0.035 * INSTANCE_CUSTOM.z, 0.0);
	tint = mix(litter_one, litter_other, step(0.5, INSTANCE_CUSTOM.z)) * (0.82 + 0.36 * INSTANCE_CUSTOM.w);
}

void fragment() {
	vec2 at = UV * 2.0 - 1.0;
	if (abs(at.x) > 1.0 - at.y * at.y)
		discard;
	ALBEDO = tint * (1.0 - 0.25 * smoothstep(0.12, 0.0, abs(at.x)));
	ROUGHNESS = 0.8;
	SPECULAR = 0.2;
}
