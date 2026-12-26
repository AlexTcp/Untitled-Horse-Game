shader_type canvas_item;
// A bound booklet lying open: its cover, the edges of the leaves underneath, and two pages that bend down into the fold
// where two staples hold them. With the fold at 0 only the right page is there. An album has a thicker cover with brass on
// its corners, and its leaves are laced with a cord.

uniform vec2 size = vec2(1600.0, 800.0);
uniform float fold = 800.0;
uniform vec4 cover : source_color = vec4(0.43, 0.12, 0.17, 1.0);
uniform vec4 paper : source_color = vec4(0.953, 0.914, 0.824, 1.0);
uniform vec4 shade : source_color = vec4(0.788, 0.714, 0.549, 1.0);
uniform sampler2D grain : repeat_enable, filter_linear;

uniform float board = 7.0;  // of the cover to be seen round the leaves
uniform bool album = false;

const float LEAVES = 6.0;   // of the leaves under the open ones

float box(vec2 p, vec2 a, vec2 b, float r) {
	vec2 d = abs(p - (a + b) * 0.5) - (b - a) * 0.5 + r;
	return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - r;
}

void fragment() {
	vec2 p = UV * size;
	bool single = fold <= 0.0;
	// The cover, in cloth, with light on its upper edge.
	float cloth = box(p, vec2(single ? -20.0 : 0.0, 0.0), size, 6.0);
	float weave = sin(p.x * 2.3) * sin(p.y * 2.3) * 0.035;
	vec3 color = cover.rgb * (0.92 + weave + 0.45 * smoothstep(3.0, 0.0, p.y) - 0.35 * smoothstep(size.y - 4.0, size.y, p.y));
	float alpha = clamp(0.5 - cloth, 0.0, 1.0);
	if (album) {
		// Brass over the corners, held by a pin, with a rim toward the cloth.
		vec2 c = min(p, size - p);
		float over = 58.0 - c.x - c.y;
		float lit = p.y < size.y * 0.5 ? 1.0 : 0.0;
		vec3 brass = mix(vec3(0.52, 0.36, 0.14), vec3(0.93, 0.78, 0.46), 0.35 + 0.40 * lit + 0.22 * sin((p.x - p.y) * 0.09 + 1.0));
		brass *= 1.0 - 0.45 * smoothstep(5.0, 1.0, over) + 0.35 * exp(-pow((over - 7.0) / 1.6, 2.0));
		brass *= 1.0 - 0.35 * smoothstep(3.0, 0.0, min(c.x, c.y));
		brass = mix(brass, vec3(0.30, 0.20, 0.09), 0.7 * smoothstep(3.6, 2.4, abs(length(c - vec2(8.0)) - 0.4)) * step(length(c - vec2(8.0)), 4.0));
		color *= 1.0 - 0.45 * clamp(1.0 + over / 5.0, 0.0, 1.0) * step(over, 0.0);
		color = mix(color, brass, clamp(over + 0.5, 0.0, 1.0));
	}

	// The leaves below, each a little further out than the one over it.
	vec2 low = vec2(single ? -20.0 : board, board - 2.0), high = size - vec2(board, board - 1.0);
	float stack = box(p, low, high, 2.5);
	vec2 top_low = low + vec2(single ? 0.0 : LEAVES, 0.0), top_high = high - vec2(LEAVES, 3.0);
	vec2 beyond = max(top_low - p, p - top_high);
	float out_ = max(beyond.x, beyond.y * 2.0);
	vec3 leaves = mix(shade.rgb * 0.62, paper.rgb * 0.93, smoothstep(0.15, 0.75, fract(out_ / 2.0)));
	color = mix(color, color * 0.55, clamp(1.0 - stack / 5.0, 0.0, 1.0) * step(0.0, stack));
	color = mix(color, leaves, clamp(0.5 - stack, 0.0, 1.0));

	// The page that lies open.
	float page = box(p, top_low, top_high, 3.0);
	vec4 fibre = texture(grain, p / 256.0);
	vec3 sheet = mix(paper.rgb, fibre.rgb, fibre.a * 0.34);
	float rim = min(min(p.x - top_low.x, top_high.x - p.x), min(p.y - top_low.y, top_high.y - p.y));
	sheet = mix(sheet, shade.rgb, 0.16 * exp(-max(rim, 0.0) / 22.0));
	float x = p.x - max(fold, 0.0);
	if (x < 0.0) {
		sheet *= 1.0 - 0.42 * exp(x / 5.0) - 0.20 * exp(x / 30.0) - 0.05 * exp(x / 110.0);
	} else {
		sheet *= 1.0 - 0.40 * exp(-x / 4.0) - 0.13 * exp(-x / 20.0) + 0.045 * exp(-pow((x - 62.0) / 34.0, 2.0));
	}
	color = mix(color, sheet, clamp(0.5 - page, 0.0, 1.0));
	// Staples.
	if (album && !single) {
		// Two strands of silk twisted into a cord.
		float reach = page + 1.0;
		float q = p.x - fold;
		color *= 1.0 - 0.40 * exp(-pow((q - 1.5) / 3.0, 2.0)) * clamp(-reach, 0.0, 1.0);
		float twist = sin((p.y + q * 1.3) * 0.75);
		vec3 cord = mix(vec3(0.34, 0.09, 0.12), vec3(0.72, 0.55, 0.27), smoothstep(-0.2, 0.3, twist)) * (1.05 - 0.10 * q - 0.05 * q * q);
		color = mix(color, cord, clamp(2.9 - abs(q), 0.0, 1.0) * clamp(-reach, 0.0, 1.0));
	}
	if (!single && !album) {
		for (int i = 0; i < 2; i++) {
			vec2 q = p - vec2(fold, size.y * (i == 0 ? 0.24 : 0.76));
			float wire = box(q, vec2(-1.3, -15.0), vec2(1.3, 15.0), 1.2);
			color *= 1.0 - 0.45 * clamp(0.5 - box(q - vec2(1.6, 1.2), vec2(-1.6, -15.0), vec2(1.6, 15.0), 1.4), 0.0, 1.0);
			color = mix(color, vec3(0.80, 0.79, 0.76) * (1.0 - 0.30 * smoothstep(-1.0, 1.3, q.x)), clamp(0.5 - wire, 0.0, 1.0));
		}
	}
	COLOR = vec4(color, alpha);
}
