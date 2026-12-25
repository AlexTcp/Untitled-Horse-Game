shader_type canvas_item;
// A print from the finish camera: silver on paper, with the line on the winner's nose.

uniform vec3 paper : source_color = vec3(0.93, 0.90, 0.82);
uniform vec3 ink : source_color = vec3(0.10, 0.085, 0.075);
uniform float line = 0.5;                 // where on the print the finish line is

void fragment() {
	float light = dot(texture(TEXTURE, UV).rgb, vec3(0.35, 0.50, 0.15));
	light = smoothstep(0.02, 0.92, light);
	light += 0.07 * (fract(sin(dot(floor(UV * 420.0), vec2(12.99, 78.23))) * 43758.5) - 0.5);
	light *= 1.0 - 0.45 * smoothstep(0.35, 0.80, length(UV - 0.5));
	vec3 c = mix(ink, paper, light);
	c = mix(c, vec3(0.97, 0.96, 0.92), 0.85 * step(abs(UV.x - line), 0.0016));
	COLOR = vec4(c, 1.0);
}
