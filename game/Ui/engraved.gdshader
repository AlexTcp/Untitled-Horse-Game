shader_type canvas_item;
// Letters as an engraver cuts them: solid at the foot, opened toward the top by fine lines, with a shadow of thin strokes.
// The control draws the word three times and says in the colour what each is: red the shadow, green the paper between it and
// the letters, blue the letters themselves.

uniform vec4 ink : source_color = vec4(0.12, 0.24, 0.17, 1.0);
uniform vec4 paper : source_color = vec4(0.953, 0.914, 0.824, 1.0);
uniform vec2 rows = vec2(8.0, 30.0);   // where the letters begin and end, from top to bottom
uniform float pitch = 2.5;             // from one fine line to the next

varying vec2 at;

void vertex() {
	at = VERTEX;
}

// 1 on a line, 0 between two.
float line(float phase, float share) {
	float soft = max(fwidth(phase), 1e-4);
	return clamp((share * 0.5 - abs(fract(phase) - 0.5)) / soft + 0.5, 0.0, 1.0);
}

void fragment() {
	vec3 what = COLOR.rgb;
	float cover = COLOR.a;
	if (what.r > 0.5) {
		// Strokes at a slant.
		COLOR = vec4(ink.rgb, cover * ink.a * mix(0.30, 0.95, line((at.x + at.y) / pitch, 0.50)));
	} else if (what.g > 0.5) {
		COLOR = vec4(paper.rgb, cover);
	} else {
		float down = clamp((at.y - rows.x) / (rows.y - rows.x), 0.0, 1.0);
		float open = line(at.y / pitch, mix(0.52, 0.0, smoothstep(0.02, 0.86, down)));
		COLOR = vec4(mix(ink.rgb, paper.rgb, open * 0.78), cover * ink.a);
	}
}
