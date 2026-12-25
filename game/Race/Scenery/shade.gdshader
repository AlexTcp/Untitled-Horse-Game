shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;
// The shadow of a tree too far away for the real ones. It takes over where they end.

uniform vec3 colour : source_color = vec3(0.12, 0.17, 0.13);
uniform float strength = 0.42;

varying float far;

void vertex() {
	far = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
}

void fragment() {
	vec2 at = UV * 2.0 - 1.0;
	float round_ = 1.0 - smoothstep(0.45, 1.0, length(at));
	ALBEDO = colour;
	ALPHA = round_ * strength * smoothstep(105.0, 135.0, far) * (1.0 - smoothstep(500.0, 900.0, far));
}
