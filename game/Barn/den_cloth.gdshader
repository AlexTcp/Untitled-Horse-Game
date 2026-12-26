shader_type spatial;

// The cloth on the wall of the trophy room: laurel and horseshoes, woven so that they shine a little where the ground does not.

#include "res://game/Figures/noise.gdshaderinc"

uniform sampler2D woven : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 ground : source_color = vec3(0.105, 0.225, 0.155);
uniform vec3 raised : source_color = vec3(0.27, 0.40, 0.26);
uniform vec2 repeat = vec2(0.36, 0.48); // metres

varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xy;
}

void fragment() {
	float up = texture(woven, vec2(at.x, -at.y) / repeat).a;
	float threads = noise(at * vec2(900.0, 240.0));
	ALBEDO = mix(ground, raised, up * 0.62) * (0.93 + 0.14 * noise(at * 2.6 + 4.0)) * (0.94 + 0.12 * threads);
	ROUGHNESS = mix(0.95, 0.60, up);
	SPECULAR = mix(0.15, 0.45, up);
}
