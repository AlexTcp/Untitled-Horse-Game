shader_type spatial;

// The face of the names board, or the slate under it: painted boards with lettering, and chalk over that. What is written
// comes as flat pictures. New chalk comes from the top down.

#include "res://game/Figures/noise.gdshaderinc"

uniform sampler2D paint : source_color, filter_linear, repeat_disable;
uniform sampler2D chalk : source_color, filter_linear, repeat_disable;
uniform sampler2D chalk_before : source_color, filter_linear, repeat_disable;

// What the pictures show, in metres: left edge, foot, width and height.
uniform vec4 shows = vec4(-1.17, 0.24, 2.34, 2.63);
// Height down to which the new chalk has been written.
uniform float written = 0.0;
uniform float is_slate = 0.0;

varying vec2 at;

void vertex() {
	at = VERTEX.xy;
}

// The pictures are finer than the screen: four looks around the middle of the pixel.
vec3 seen(sampler2D sheet, vec2 uv) {
	vec2 a = dFdx(uv) * 0.25, b = dFdy(uv) * 0.25;
	return 0.25 * (texture(sheet, uv + a + b * 0.5).rgb + texture(sheet, uv - a - b * 0.5).rgb + texture(sheet, uv + b - a * 0.5).rgb + texture(sheet, uv - b + a * 0.5).rgb);
}

void fragment() {
	vec2 uv = vec2((at.x - shows.x) / shows.z, 1.0 - (at.y - shows.y) / shows.w);
	float wide = fwidth(at.x);
	vec3 color;
	float rough, tilt = 0.0;
	if (is_slate > 0.5) {
		color = vec3(0.031, 0.036, 0.039) * (0.85 + 0.35 * noise(at * vec2(9.0, 21.0)));
		// What was wiped off stays as a veil.
		color += vec3(0.055) * smoothstep(0.35, 0.9, noise(at * vec2(3.1, 9.0) + 4.0)) * (0.6 + 0.4 * noise(at * vec2(14.0, 60.0)));
		rough = 0.72;
	} else {
		// Upright boards, each a little different, with a groove between them.
		float across = at.x / 0.146 + 0.5;
		float board = floor(across), edge = (abs(fract(across) - 0.5) - 0.5) * 0.146;
		float groove = 1.0 - smoothstep(0.0, 0.0035 + wide, -edge);
		color = seen(paint, uv) * (0.93 + 0.14 * hash(vec2(board, 3.0)));
		// Brush strokes run along the boards.
		float strokes = noise(vec2(at.x * 420.0, at.y * 9.0 + board * 7.0));
		color *= 0.95 + 0.10 * strokes;
		color *= mix(1.0, 0.42, groove);
		// Sun and rain have been at it: a little bare wood along the grooves, more of it near the ground.
		float worn = smoothstep(0.88, 0.96, noise(vec2(at.x * 120.0, at.y * 30.0) + 11.0) + (0.20 + 0.12 * smoothstep(1.2, 0.3, at.y)) * groove);
		color = mix(color, vec3(0.19, 0.115, 0.066), worn * 0.45);
		tilt = (strokes - 0.5) * 0.10 + (fract(across) < 0.5 ? 1.0 : -1.0) * groove * 0.35;
		rough = mix(0.50, 0.85, worn);
	}
	vec3 fresh = seen(chalk, uv), old = seen(chalk_before, uv);
	vec3 marks = mix(old, fresh, smoothstep(written - 0.03, written + 0.03, at.y));
	float amount = max(marks.r, max(marks.g, marks.b));
	// Chalk does not reach into the grain.
	float grain = 0.55 * noise(at * vec2(700.0, 620.0)) + 0.45 * noise(at * vec2(260.0, 330.0));
	amount *= smoothstep(0.06, 0.52, grain + 0.10);
	color = mix(color, marks / max(max(marks.r, max(marks.g, marks.b)), 0.001) * 0.86, clamp(amount, 0.0, 1.0));
	ALBEDO = color;
	ROUGHNESS = mix(rough, 0.95, amount);
	SPECULAR = 0.35;
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * MODEL_MATRIX * vec4(tilt, 0.0, 0.0, 0.0)).xyz);
}
