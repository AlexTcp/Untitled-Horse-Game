shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
// What a hoof beats out of soaked ground: a crown of water and mud that jumps up, leans back and falls. One instance is
// one step. The picture comes from tools/textures/ground.py.

uniform sampler2D splash : filter_linear_mipmap, repeat_disable;
uniform float now = 0.0;
uniform vec3 water : source_color;          // lit by the sky of the day
uniform vec3 earth : source_color;
uniform float size = 1.0;

varying float shown;
varying float muddy;

void vertex() {
	float age = now - INSTANCE_CUSTOM.x, force = INSTANCE_CUSTOM.y;
	vec3 r = fract(COLOR.rgb * 7.31 + INSTANCE_CUSTOM.z * vec3(3.7, 5.9, 9.1));
	float life = 0.34 + 0.16 * r.x, t = clamp(age / life, 0.0, 1.0);
	muddy = 0.10 + 0.35 * r.y;
	vec3 foot = (MODEL_MATRIX * vec4((r.z - 0.5) * 0.16, 0.0, 0.05 - 0.55 * t, 1.0)).xyz;
	vec3 side = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z)) * (r.x < 0.5 ? -1.0 : 1.0);
	vec3 back = normalize(MODEL_MATRIX[2].xyz) * -1.0;
	float wide = (0.50 + 1.15 * sqrt(t)) * size * force, high = (0.25 + 2.3 * t * (1.25 - t)) * 0.80 * size * force;
	shown = step(0.0, age) * step(age, life) * smoothstep(0.0, 0.10, t) * (1.0 - t * t);
	vec3 point = foot + (side * (UV.x - 0.5) * wide + vec3(0.0, UV.y * high, 0.0) + back * UV.y * high * 0.55) * step(0.001, shown);
	UV = vec2((UV.x * 0.98 + 0.01 + floor(r.z * 1.999)) * 0.5, 1.0 - UV.y);
	VERTEX = (inverse(MODEL_MATRIX) * vec4(point, 1.0)).xyz;
}

void fragment() {
	vec4 seen = texture(splash, UV);
	ALBEDO = mix(earth, water, clamp(seen.r * 1.25 - muddy, 0.0, 1.0)) * (0.75 + 0.5 * seen.r);
	ALPHA = seen.a * shown * 0.80;
}
