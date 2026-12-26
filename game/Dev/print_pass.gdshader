shader_type spatial;
render_mode unshaded, fog_disabled, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled;
// Laid over the whole picture for the print room: which way each surface faces (0), how far away it is in two bytes (1), or
// black, for steam to be seen on (2).

uniform sampler2D depths : hint_depth_texture, filter_nearest;
uniform sampler2D faces : hint_normal_roughness_texture, filter_nearest;
uniform int told = 0;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

vec3 linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void fragment() {
	float d = textureLod(depths, SCREEN_UV, 0.0).r;
	vec4 at = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, d, 1.0);
	float away = d <= 0.0 ? 1.0 : clamp(log2(1.0 - at.z / at.w) / log2(1001.0), 0.0, 1.0);
	vec3 face = textureLod(faces, SCREEN_UV, 0.0).xyz;
	vec3 far = vec3(floor(away * 255.0) / 255.0, fract(away * 255.0), d <= 0.0 ? 0.0 : 1.0);
	ALBEDO = told == 2 ? vec3(0.0) : linear(told == 1 ? far : face);
}
