shader_type spatial;
render_mode unshaded;
// A race on a small old television. The film lies in one picture, eight frames to a row.

uniform sampler2D film : source_color, filter_linear;
uniform float clock = 0.0;
uniform float light = 2.6;

const vec2 SHEET = vec2(8.0, 6.0);

void fragment() {
	float frame = mod(floor(clock * 12.0), SHEET.x * SHEET.y);
	vec2 at = clamp(UV, 0.004, 0.996);
	vec3 c = texture(film, (vec2(mod(frame, SHEET.x), floor(frame / SHEET.x)) + at) / SHEET).rgb;
	// Lines, a little flicker, and a bar that wanders up.
	c *= 0.86 + 0.14 * sin(UV.y * 150.0 * PI);
	c *= 0.95 + 0.05 * sin(clock * 50.0);
	c += 0.05 * smoothstep(0.10, 0.0, abs(fract(UV.y + clock * 0.21) - 0.5));
	vec2 edge = smoothstep(vec2(0.0), vec2(0.06), UV) * smoothstep(vec2(1.0), vec2(0.94), UV);
	ALBEDO = mix(vec3(dot(c, vec3(0.3, 0.6, 0.1))), c, 0.75) * vec3(0.92, 1.0, 1.10) * light * edge.x * edge.y;
}
