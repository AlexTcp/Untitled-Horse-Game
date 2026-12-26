shader_type spatial;
render_mode unshaded, blend_mix, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
// Goes round everything that stands on the map with the pen, so that it is one drawing with the paper under it. A line is where
// something stands before something else (seen from the depth, which is even on every flat face) and, thinner, where two faces meet.

uniform sampler2D depths : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D faces : hint_normal_roughness_texture, filter_nearest, repeat_disable;
uniform vec3 black : source_color = vec3(0.12, 0.085, 0.06);
uniform float thick = 1.0;
uniform float strength = 0.92;
uniform float fine = 0.0045; // how far one thing has to stand before the other, as a part of the distance

void vertex() {
	POSITION = vec4(VERTEX.xy * 2.0, 1.0, 1.0);
}

vec3 face(vec2 uv) {
	return texture(faces, uv).xyz * 2.0 - 1.0;
}

void fragment() {
	vec2 point = thick * max(1.0, VIEWPORT_SIZE.y / 900.0) / VIEWPORT_SIZE;
	float here = texture(depths, SCREEN_UV).r;
	vec3 to = face(SCREEN_UV);
	float step_ = 0.0, bend = 0.0;
	vec2 ways[4] = { vec2(1.0, 0.0), vec2(0.0, 1.0), vec2(0.7, 0.7), vec2(0.7, -0.7) };
	for (int i = 0; i < 4; i++) {
		vec2 off = ways[i] * point;
		float a = texture(depths, SCREEN_UV + off).r, b = texture(depths, SCREEN_UV - off).r;
		// Nearer is larger. Only the nearer side of an edge gets the line.
		step_ = max(step_, (2.0 * here - a - b) / max(here, 1e-6));
		bend = max(bend, max(1.0 - dot(to, face(SCREEN_UV + off)), 1.0 - dot(to, face(SCREEN_UV - off))));
	}
	float line = smoothstep(fine, fine * 2.2, step_);
	line = max(line, 0.55 * smoothstep(0.30, 0.75, bend));
	// The nearer, the bolder.
	ALBEDO = black;
	ALPHA = line * strength;
}
