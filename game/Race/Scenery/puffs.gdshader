shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
// The dust, or the mist of a wet track, that hangs behind a step for a moment. Soft discs that face the camera.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 colour : source_color = vec3(0.78, 0.64, 0.48);
uniform float thickness = 0.30;
uniform float life = 1.0;                 // seconds
uniform float spread = 1.0;

varying float shown;
varying float over_ground;
varying vec2 patch_;

void vertex() {
	float age = INSTANCE_CUSTOM.x, force = INSTANCE_CUSTOM.y;
	float t = clamp(age / life, 0.0, 1.0);
	vec3 r = fract(COLOR.rgb * 5.17 + INSTANCE_CUSTOM.z * vec3(7.3, 2.9, 4.7));
	vec3 at = vec3((r.x - 0.5) * 0.7, 0.10 + 0.55 * r.y * sqrt(t), -0.2 - 1.1 * r.z * sqrt(t)) * force;
	vec3 world = (MODEL_MATRIX * vec4(at, 1.0)).xyz;
	float wide = spread * (0.16 + 0.62 * sqrt(t)) * (0.7 + 0.6 * r.z);
	vec2 corner = (UV - 0.5) * 2.0;
	vec3 right = INV_VIEW_MATRIX[0].xyz, up = INV_VIEW_MATRIX[1].xyz;
	vec3 point = world + (right * corner.x + up * corner.y * 0.8) * wide;
	over_ground = point.y;
	shown = age < 0.0 ? 0.0 : force * smoothstep(0.0, 0.10, t) * (1.0 - t) * (1.0 - t);
	patch_ = UV * 2.2 + r.xy * 40.0;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(point, 1.0);
}

void fragment() {
	float disc = 1.0 - smoothstep(0.25, 1.0, length(UV - 0.5) * 2.0);
	ALBEDO = colour * (0.94 + 0.12 * noise(patch_ * 1.7));
	ALPHA = disc * shown * thickness * smoothstep(0.30, 0.75, noise(patch_) + 0.35 * disc) * smoothstep(0.0, 0.18, over_ground);
}
