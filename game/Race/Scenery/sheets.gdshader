shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_front, shadows_disabled, fog_disabled;
// Rain further off, as veils round the camera: fine threads that fall and drift, thicker where a gust goes through.

#include "res://game/Figures/noise.gdshaderinc"

varying vec3 place;

void vertex() {
	place = VERTEX;
	VERTEX = (inverse(MODEL_MATRIX) * vec4(VERTEX + CAMERA_POSITION_WORLD, 1.0)).xyz;
}

void fragment() {
	float far = length(place.xz);
	float around = atan(place.x, place.z) * far;                  // metres along the veil
	float down = place.y + CAMERA_POSITION_WORLD.y;
	vec2 at = vec2(around + down * 0.18, down);
	float speed = TIME * 10.5;
	float fine = far < 40.0 ? 17.0 : 9.0;
	float thread = noise(vec2(at.x * fine, (at.y + speed) * 0.55)) * noise(vec2(at.x * fine * 0.43 + 40.0, (at.y + speed * 1.15) * 0.9 + 9.0));
	float gust = 0.55 + 0.75 * noise(vec2(at.x * 0.07 + TIME * 0.35, at.y * 0.05));
	ALBEDO = vec3(0.70, 0.75, 0.78);
	ALPHA = smoothstep(0.26, 0.62, thread) * gust * (far < 40.0 ? 0.09 : 0.15);
}
