shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
// The way of the season in red pencil: a line as far as the vans have come, dots where they still have to go.
// UV.x: metres along the way. UV.y: from one edge of the line to the other.

uniform float done = 0.0;
uniform vec3 red : source_color = vec3(0.62, 0.10, 0.12);
uniform float light = 1.0;

float hash(vec2 p) {
	uvec2 q = uvec2(ivec2(p) + 32768);
	uint n = q.x * 374761393u + q.y * 668265263u;
	n = (n ^ (n >> 13u)) * 1274126177u;
	return float((n ^ (n >> 16u)) & 65535u) / 65535.0;
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	float across = abs(UV.y * 2.0 - 1.0);
	float worn = noise(vec2(UV.x * 60.0, UV.y * 5.0)) * 0.5 + noise(vec2(UV.x * 9.0, 3.0)) * 0.5;
	float line = smoothstep(0.78, 0.50, across + (worn - 0.5) * 0.5) * (0.72 + 0.35 * worn);
	// Round dots, a fifth of a metre apart. The line is a tenth as wide.
	vec2 dot_ = vec2((fract(UV.x / 0.20) - 0.5) * 0.20, (UV.y - 0.5) * 0.085);
	float dots = smoothstep(0.034, 0.026, length(dot_)) * 0.85;
	ALBEDO = red * light;
	ALPHA = clamp(mix(dots, line, step(UV.x, done)), 0.0, 1.0);
}
