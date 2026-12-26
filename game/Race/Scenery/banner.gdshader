shader_type spatial;
render_mode cull_disabled;
// A long banner in a stable's colours, hanging from a bar: the jacket's pattern above, the sleeves' below, a brass seam
// between them and a swallowtail at the end. It is 1 wide and 1 long before it is scaled.

#include "res://game/Figures/silks.gdshaderinc"

uniform int body_pattern = 0;
uniform int sleeve_pattern = 0;
uniform vec3 body_main : source_color = vec3(0.12, 0.24, 0.17);
uniform vec3 body_second : source_color = vec3(0.95, 0.91, 0.82);
uniform vec3 sleeve_main : source_color = vec3(0.12, 0.24, 0.17);
uniform vec3 sleeve_second : source_color = vec3(0.95, 0.91, 0.82);
uniform vec2 size = vec2(1.6, 4.8);

varying vec2 on_cloth;

void vertex() {
	on_cloth = vec2(UV.x, UV.y);
	float low = UV.y * UV.y;
	float beat = TIME * 2.6 - UV.y * 5.0 + dot(NODE_POSITION_WORLD, vec3(0.31, 0.0, 0.2));
	VERTEX.z += low * (0.34 * sin(beat) + 0.10 * sin(beat * 2.3 + UV.x * 3.0));
	VERTEX.x += low * 0.10 * sin(beat * 0.7 + 1.0);
	NORMAL = normalize(vec3(-0.12 * low * cos(beat * 2.3 + UV.x * 3.0), 0.55 * UV.y * cos(beat), 1.0));
}

void fragment() {
	float notch = 1.0 - 0.13 * (1.0 - abs(on_cloth.x * 2.0 - 1.0));
	if (on_cloth.y > notch)
		discard;
	float high = size.x * 1.25 / size.y;                                   // the part with the jacket on it
	vec3 c;
	if (on_cloth.y < high)
		c = silk_body(vec2(0.25 + 0.5 * on_cloth.x, 1.0 - on_cloth.y / high), body_pattern, body_main, body_second);
	else
		c = silk_sleeve(vec2(on_cloth.x, (on_cloth.y - high) / (1.0 - high)), sleeve_pattern, sleeve_main, sleeve_second);
	float seam = min(abs(on_cloth.y - high) * size.y, on_cloth.y * size.y);
	float edge = min(min(on_cloth.x, 1.0 - on_cloth.x) * size.x, (notch - on_cloth.y) * size.y * 0.8);
	c = mix(c, vec3(0.50, 0.26, 0.05), 1.0 - smoothstep(0.045, 0.055, min(seam, edge)));
	ALBEDO = c;
	NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
	BACKLIGHT = c * 0.40;
	ROUGHNESS = 0.8;
}
