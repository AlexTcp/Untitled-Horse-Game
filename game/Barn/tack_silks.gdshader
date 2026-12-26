shader_type spatial;

// Racing silks on a hanger, seen from behind: the jacket, its sleeves and the cap.

#include "res://game/Figures/silks.gdshaderinc"
#include "res://game/Figures/noise.gdshaderinc"

// 0 the back of the jacket, 1 a sleeve, 2 the cap.
uniform int part = 0;
uniform int pattern = 0;
uniform vec3 main : source_color = vec3(0.12, 0.24, 0.17);
uniform vec3 second : source_color = vec3(0.95, 0.91, 0.82);

void fragment() {
	vec3 cloth;
	if (part == 0)
		cloth = silk_body(vec2(0.25 + 0.5 * UV.x, 1.0 - UV.y), pattern, main, second);
	else if (part == 1)
		cloth = silk_sleeve(UV, pattern, main, second);
	else
		cloth = silk_cap(vec2(UV.x, 1.0 - UV.y), pattern, main, second);
	ALBEDO = cloth * COLOR.rgb;
	ROUGHNESS = 0.36;
	SPECULAR = 0.6;
	RIM = 0.30;
	RIM_TINT = 0.7;
	if (!FRONT_FACING)
		NORMAL = -NORMAL;
}
