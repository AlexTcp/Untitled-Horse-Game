shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// Sparks that rise from the logs and go out. INSTANCE_CUSTOM: four numbers of its own for each.

uniform float time = 0.0;

varying float left;

void vertex() {
	vec4 own = INSTANCE_CUSTOM;
	float age = fract(time * (0.16 + 0.20 * own.y) + own.x);
	float turn = floor(time * (0.16 + 0.20 * own.y) + own.x);
	float aside = fract(own.z * 17.0 + turn * 0.618);
	vec3 at = vec3(0.40 * (aside - 0.5) + 0.035 * sin(age * 9.0 + own.w * 6.0), 0.10 + 0.62 * age * (0.6 + 0.4 * own.w), 0.05 * sin(age * 6.0 + own.z * 6.0));
	left = (1.0 - age) * smoothstep(0.0, 0.08, age) * step(0.45, fract(own.w * 9.0 + turn * 0.37));
	VERTEX = VERTEX * (0.6 + 0.8 * own.z) + at;
}

void fragment() {
	float d = length(UV * 2.0 - 1.0);
	ALBEDO = vec3(1.0, 0.33, 0.04) * 5.0;
	ALPHA = smoothstep(1.0, 0.3, d) * left;
}
