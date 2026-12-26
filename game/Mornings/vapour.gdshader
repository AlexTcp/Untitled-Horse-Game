shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
// A puff of warm wet air in the cold of the morning: breath, steam off a bucket or a horse. It glows with the sun behind it.
// INSTANCE_CUSTOM: how old it is (0 to 1), a number of its own, how thick.

#include "res://game/Figures/noise.gdshaderinc"

uniform sampler2D depth : hint_depth_texture, filter_nearest;
uniform vec3 to_sun = vec3(0.6, 0.5, 0.6);
uniform vec3 shade : source_color = vec3(0.80, 0.83, 0.90);
uniform vec3 lit : source_color = vec3(1.0, 0.90, 0.78);
uniform float soft = 0.25; // metres before whatever it drifts against

varying vec4 own;

void vertex() {
	own = INSTANCE_CUSTOM;
	// Turned to the camera, each its own way round.
	float size = length(MODEL_MATRIX[0].xyz);
	float a = own.y * TAU + own.x * (own.y - 0.5) * 1.6;
	vec2 at = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * VERTEX.xy * size;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	VERTEX = vec3(at, 0.0);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float cloud = 0.6 * noise(UV * 3.2 + own.y * 40.0 + vec2(0.0, own.x * 1.2)) + 0.4 * noise(UV * 7.5 + own.y * 90.0 - vec2(own.x * 1.5, 0.0));
	float body = smoothstep(1.0, 0.15, length(p) + 0.75 * (cloud - 0.35));
	// It does not cut into what it drifts against.
	vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth, SCREEN_UV).r, 1.0);
	float room = clamp((VERTEX.z - behind.z / behind.w) / soft, 0.0, 1.0);
	float toward = max(dot(normalize(VERTEX), normalize((VIEW_MATRIX * vec4(to_sun, 0.0)).xyz)), 0.0);
	ALBEDO = mix(shade, lit, clamp(0.45 + 0.35 * p.y * 0.5 + 0.9 * toward, 0.0, 1.0)) * (1.25 + 0.9 * toward * toward);
	ALPHA = body * own.z * room;
}
