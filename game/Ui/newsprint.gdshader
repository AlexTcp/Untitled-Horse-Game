shader_type canvas_item;
// The front page of a newspaper as it lies on a desk: grey stock full of fibres, saw-toothed where the press has cut it,
// creased where it was folded, with the other side of the leaf showing through and the ring of a cup on it. It is drawn a
// little larger than the page, for its shadow.

uniform vec2 size = vec2(1000.0, 1200.0);
uniform float margin = 18.0;
uniform vec4 paper : source_color = vec4(0.902, 0.874, 0.800, 1.0);
uniform vec4 aged : source_color = vec4(0.690, 0.600, 0.440, 1.0);
uniform sampler2D grain : repeat_enable, filter_linear;
uniform float crease = 430.0;
uniform vec3 cup = vec3(0.0);

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5453);
}

void fragment() {
	vec2 p = UV * (size + 2.0 * margin) - margin;
	// Its shadow, to the lower right: the lamp stands on the left.
	vec2 away = max(max(-(p - vec2(3.0, 7.0)), p - vec2(3.0, 7.0) - size), 0.0);
	float shadow = 0.46 * exp(-dot(away, away) / 70.0);

	float tooth = abs(fract(p.x / 7.0) - 0.5) * 4.6;
	float side = min(p.x, size.x - p.x);
	float inside = clamp(min(side, min(p.y, size.y - p.y) - tooth) + 0.5, 0.0, 1.0);

	vec4 fine = texture(grain, p / 256.0), broad = texture(grain, p.yx / 610.0 + 0.37);
	vec3 sheet = mix(paper.rgb, fine.rgb, fine.a * 0.42);
	sheet = mix(sheet, broad.rgb, broad.a * 0.30);
	// Columns of type on the back of it, seen the wrong way round.
	vec2 word = vec2(p.x / 9.0, floor(p.y / 11.0));
	float column = fract((size.x - p.x) / 171.0);
	float type = step(0.05, column) * step(column, 0.93) * step(0.30, hash(vec2(floor(word.x), word.y))) * smoothstep(0.62, 0.40, abs(fract(p.y / 11.0) - 0.5) + 0.12);
	sheet *= 1.0 - 0.016 * type;
	// Folded once across and once down the middle.
	float y = p.y - crease, x = p.x - size.x * 0.5;
	sheet *= 1.0 - 0.13 * exp(-abs(y) / 0.9) + 0.030 * exp(-abs(y - 9.0) / 11.0) - 0.045 * exp(-abs(y + 13.0) / 16.0);
	sheet *= 1.0 - 0.07 * exp(-abs(x) / 0.9) + 0.022 * exp(-abs(x + 9.0) / 12.0) - 0.030 * exp(-abs(x - 12.0) / 15.0);
	float rim = min(side, min(p.y, size.y - p.y));
	sheet = mix(sheet, aged.rgb, 0.30 * exp(-max(rim, 0.0) / 13.0));
	if (cup.z > 0.0) {
		vec2 q = p - cup.xy;
		float round_ = atan(q.y, q.x), far = length(q) - cup.z;
		float wet = texture(grain, vec2(round_ * 0.31, 0.2)).a * 2.2 + 0.45 * sin(round_ * 1.0 + 0.8);
		float ring = exp(-pow(far / 2.1, 2.0)) * clamp(0.62 + wet, 0.10, 1.0) + 0.30 * exp(-pow((far + 5.0) / 5.0, 2.0)) * clamp(wet, 0.0, 1.0);
		sheet *= mix(vec3(1.0), vec3(0.74, 0.60, 0.42), 0.55 * clamp(ring, 0.0, 1.0));
	}
	COLOR = vec4(mix(vec3(0.05, 0.03, 0.02), sheet, inside), max(inside, shadow));
}
