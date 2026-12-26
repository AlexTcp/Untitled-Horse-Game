shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
// Where the rain lands: a small crown of water jumps up from the ground, near the camera only.

#include "res://game/Figures/noise.gdshaderinc"

const float WIDE = 36.0;

varying float shown;

void vertex() {
	vec3 seed = CUSTOM0.xyz;
	float clock = TIME * (1.1 + 0.9 * seed.y) + seed.z * 11.0;
	float t = fract(clock) * 5.0;                       // a fifth of the time there is something to see
	// Every time in another place.
	vec2 lands = fract(seed.xz + vec2(hash(vec2(floor(clock), seed.x * 97.0)), hash(vec2(floor(clock), seed.z * 89.0 + 7.0)))) * WIDE;
	vec2 at = mod(lands - CAMERA_POSITION_WORLD.xz, WIDE) - 0.5 * WIDE + CAMERA_POSITION_WORLD.xz;
	float far = distance(vec3(at.x, 0.0, at.y), CAMERA_POSITION_WORLD);
	float size = (0.030 + 0.0017 * far) * (0.7 + 0.6 * seed.x);
	vec3 side = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z));
	vec3 foot = vec3(at.x, 0.015, at.y);
	shown = step(t, 1.0) * (1.0 - t) * smoothstep(0.5 * WIDE, 0.3 * WIDE, far);
	VERTEX = foot + (side * (UV.x - 0.5) * (0.7 + 1.5 * t) + vec3(0.0, UV.y * (0.6 + 1.0 * t * (1.6 - t)), 0.0)) * size * step(0.001, shown);
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(VERTEX, 1.0);
}

void fragment() {
	// Two horns and a bright foot.
	float x = abs(UV.x - 0.5) * 2.0;
	float horn = smoothstep(0.34, 0.05, abs(x - (0.35 + 0.5 * UV.y))) * (1.0 - UV.y);
	ALBEDO = vec3(0.80, 0.85, 0.87);
	ALPHA = clamp(horn + 0.6 * smoothstep(0.25, 0.0, UV.y) * (1.0 - x), 0.0, 1.0) * shown * 0.55;
}
