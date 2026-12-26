shader_type spatial;

// The wall of the tack room: upright boards, painted long ago, rubbed bare at their edges, with the pin holes of old lists.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 paint : source_color = vec3(0.50, 0.55, 0.47);
uniform vec3 pale : source_color = vec3(0.55, 0.40, 0.27);
uniform vec3 dark : source_color = vec3(0.27, 0.17, 0.11);

const float WIDE = 0.147;

varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xy;
}

void fragment() {
	float across = at.x / WIDE + 0.5;
	float board = floor(across);
	float own = hash(vec2(board, 7.0)), other = hash(vec2(board, 19.0));
	float edge = (0.5 - abs(fract(across) - 0.5)) * WIDE;
	float wide = fwidth(at.x);

	// Growth rings run along the board and bend round its knots.
	vec2 p = vec2(at.x - (board - 0.5) * WIDE, at.y + own * 40.0);
	float cell = floor(p.y / 1.15);
	vec2 knot = vec2(WIDE * (0.25 + 0.5 * hash(vec2(board, cell))), (cell + 0.2 + 0.6 * hash(vec2(cell, board + 3.0))) * 1.15);
	float has = step(0.62, hash(vec2(board + 11.0, cell)));
	vec2 off = (p - knot) * vec2(1.0, 0.33);
	float near = has * exp(-dot(off, off) / 0.00055);
	float rings = p.x * (46.0 + 30.0 * other) + 0.9 * noise(vec2(p.x * 9.0 + own * 9.0, p.y * 0.9)) * 2.6 + near * 5.0;
	float ring = smoothstep(0.15, 0.95, 0.5 + 0.5 * sin(rings * 2.4)) * 0.55 + 0.45 * noise(vec2(p.x * 260.0, p.y * 3.1 + own * 7.0));
	float fine = noise(vec2(p.x * 720.0, p.y * 9.0));
	float shade = clamp(0.20 + 0.52 * own + 0.34 * ring + 0.10 * fine - 0.75 * near, 0.0, 1.0);
	vec3 color = mix(dark, pale, shade);

	// The paint was brushed on along the boards. It has come off in long flakes, most of all at the edges and over the knots.
	float strokes = noise(vec2(p.x * 330.0, p.y * 2.3 + own * 11.0));
	vec3 coat = paint * (0.84 + 0.26 * other) * (0.93 + 0.13 * strokes) * mix(vec3(1.0), vec3(1.05, 1.0, 0.93), own);
	float wear = 0.62 * noise(vec2(p.x * 42.0 + own * 50.0, p.y * 4.6)) + 0.38 * noise(vec2(p.x * 150.0, p.y * 19.0));
	float bare = smoothstep(0.80, 0.84, wear + 0.17 * smoothstep(0.013, 0.001, edge) + 0.12 * near);
	color = mix(coat, color * 1.1, bare);
	// Nobody has wiped it for a while.
	color *= 0.86 + 0.22 * noise(at * vec2(1.3, 0.8) + 5.0);

	// Pin holes of all the lists that hung here before.
	vec2 spot = at * 13.0;
	vec2 hole = (fract(spot) - 0.5 - 0.35 * (vec2(hash(floor(spot)), hash(floor(spot) + 31.0)) - 0.5)) / 13.0;
	float pinned = step(0.83, hash(floor(spot) + 57.0)) * smoothstep(0.0022 + wide, 0.0008, length(hole));
	color *= 1.0 - 0.55 * pinned;

	float groove = 1.0 - smoothstep(0.0012, 0.0050 + wide, edge);
	color *= 1.0 - 0.80 * groove;
	ALBEDO = color;
	ROUGHNESS = mix(0.56 + 0.10 * strokes, 0.80, bare);
	SPECULAR = 0.35;
	// The boards are a little round at their edges.
	float round_off = smoothstep(0.011, 0.002, edge) * sign(fract(across) - 0.5);
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(round_off * 0.55 + (strokes - 0.5) * 0.07, 0.0, 0.0, 0.0)).xyz);
	AO = 1.0 - 0.7 * groove;
	AO_LIGHT_AFFECT = 0.4;
}
