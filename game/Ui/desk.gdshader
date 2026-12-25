shader_type canvas_item;
// The walnut desk everything on paper lies on: long planks, fine grain, darker toward the edges of the screen.

uniform vec2 size = vec2(1600.0, 900.0);
uniform vec3 dark : source_color = vec3(0.150, 0.088, 0.055);
uniform vec3 light : source_color = vec3(0.330, 0.205, 0.130);

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	vec2 p = UV * size;
	float row = floor(p.y / 128.0);
	float shift = hash(vec2(row, 3.0)) * 900.0;
	float board = floor((p.x + shift) / 1150.0);
	float own = hash(vec2(row, board));
	float sway = noise(vec2(p.x / 260.0 + own * 40.0, p.y / 90.0)) * 26.0;
	float y = p.y + sway + own * 500.0;
	float grain = noise(vec2(p.x / 190.0, y / 5.0)) * 0.55 + noise(vec2(p.x / 60.0, y / 1.7)) * 0.30 + noise(vec2(p.x / 14.0, y / 0.9)) * 0.15;
	vec3 wood = mix(dark, light, clamp(grain * 0.75 + (own - 0.5) * 0.30 + 0.05, 0.0, 1.0));
	float seam = min(mod(p.y, 128.0), 128.0 - mod(p.y, 128.0));
	float joint = abs(mod(p.x + shift, 1150.0));
	wood *= mix(0.45, 1.0, smoothstep(0.0, 1.8, seam)) * mix(0.55, 1.0, smoothstep(0.0, 1.6, joint));
	vec2 c = UV - 0.5;
	wood *= 1.08 - dot(c, c) * 1.25;
	COLOR = vec4(wood, 1.0);
}
