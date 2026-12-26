shader_type spatial;
// The ground round the barn: raked dirt with the marks of the rake along the shedrow, or grass. The relief comes from
// the same pictures as that of the race courses, made by tools/textures/ground.py.

#include "res://game/Figures/noise.gdshaderinc"

uniform sampler2D dirt_map : filter_linear_mipmap_anisotropic, repeat_enable;      // slopes, height, lightness
uniform sampler2D turf_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 light : source_color;
uniform vec3 dark : source_color;
uniform bool raked = false;
uniform vec3 to_sun = vec3(-0.5, 0.2, 0.8);

varying vec3 world;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = world.xz;
	float broad = 0.6 * noise(p * 0.21) + 0.4 * noise(p * 0.9 + 7.0);
	vec2 lean;
	if (raked) {
		vec4 near = texture(dirt_map, p / 2.4), far = texture(dirt_map, p / 7.9 + 0.31);
		vec2 reach = normalize(to_sun.xz) * 0.03;
		float shaded = clamp((texture(dirt_map, (p + reach) / 2.4).b - near.b) * 4.0 - 0.25, 0.0, 1.0);
		float tone = 0.50 + 0.50 * (near.a - 0.5) + 0.45 * (far.a - 0.5) + 0.40 * (broad - 0.5);
		ALBEDO = mix(dark, light, clamp(tone, 0.0, 1.0)) * (1.0 - 0.40 * shaded);
		lean = (near.rg - 0.5) * 1.1 + (far.rg - 0.5) * 0.6;
	} else {
		vec4 near = texture(turf_map, p / 1.6), far = texture(turf_map, p.yx / 6.7);
		ALBEDO = mix(dark, light, clamp(0.35 + 0.6 * (broad - 0.5) + 0.7 * (near.a - 0.43) + 0.4 * (far.a - 0.43), 0.0, 1.0));
		lean = (near.rg - 0.5) * 0.5 + (far.gr - 0.5) * 0.3;
	}
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(-lean.x, 1.0, -lean.y)), 0.0)).xyz);
	ROUGHNESS = 1.0;
	SPECULAR = 0.1;
}
