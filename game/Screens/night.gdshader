shader_type canvas_item;
render_mode blend_mul;
// What is left of the night at the side where the words are. It takes light away and no colour: a pink sky becomes a deep
// violet one there, not a grey one.

#include "res://game/Figures/noise.gdshaderinc"

uniform float risen = 1.0;              // 0 before the sun, 1 when it stands free

void fragment() {
	float left = 1.0 - smoothstep(0.0, 1.0, UV.x);
	left *= left * (1.6 - 0.6 * left);
	vec3 night = mix(vec3(0.24, 0.24, 0.40), vec3(0.23, 0.30, 0.48), risen);
	// A grain of less than one step of brightness: without it the even sky falls into upright bands.
	vec3 grain = vec3(hash(FRAGCOORD.xy), hash(FRAGCOORD.xy + 311.0), hash(FRAGCOORD.xy + 727.0)) - 0.5;
	COLOR = vec4(mix(vec3(1.0), night, left) + grain * (2.0 / 255.0), 1.0);
}
