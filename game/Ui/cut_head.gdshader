shader_type canvas_item;
// An engraved head in its oval frame. The picture says where there is ink: white is all of it.

uniform vec4 ink : source_color = vec4(0.165, 0.129, 0.102, 1.0);
uniform bool turned = false;    // looks to the left
uniform float shown = 1.0;

void fragment() {
	vec2 at = UV - 0.5;
	float oval = length(at) * 2.0;
	at = at * vec2(turned ? -0.90 : 0.90, 0.90) + vec2(turned ? -0.015 : 0.015, -0.02);
	COLOR = vec4(ink.rgb, texture(TEXTURE, at + 0.5).r * shown * (1.0 - smoothstep(1.0 - 1.5 * fwidth(oval), 1.0, oval)));
}
