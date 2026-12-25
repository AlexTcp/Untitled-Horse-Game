shader_type canvas_item;
// A jockey's jacket and cap seen from behind, flat, with a dark outline and a little cloth shading.

#include "res://game/Figures/silks.gdshaderinc"

uniform int body_pattern = 0;
uniform int sleeve_pattern = 0;
uniform int cap_pattern = 0;
uniform vec3 body_main : source_color = vec3(0.12, 0.24, 0.17);
uniform vec3 body_second : source_color = vec3(0.95, 0.91, 0.82);
uniform vec3 sleeve_main : source_color = vec3(0.12, 0.24, 0.17);
uniform vec3 sleeve_second : source_color = vec3(0.95, 0.91, 0.82);
uniform vec3 cap_main : source_color = vec3(0.12, 0.24, 0.17);
uniform vec3 cap_second : source_color = vec3(0.95, 0.91, 0.82);

// Four corners, clockwise. Below 0 inside.
float quad(vec2 p, vec2 a, vec2 b, vec2 c, vec2 d) {
	vec2 pts[4] = { a, b, c, d };
	float most = -1e5;
	for (int i = 0; i < 4; i++) {
		vec2 e = pts[(i + 1) % 4] - pts[i];
		most = max(most, dot(p - pts[i], normalize(vec2(e.y, -e.x))));
	}
	return most;
}

vec4 over(vec4 under, vec3 color, float d, float px) {
	const vec3 line = vec3(0.10, 0.08, 0.07);
	vec4 result = under;
	float edge = clamp(0.5 - (d - px * 1.1) / px, 0.0, 1.0);
	result = mix(result, vec4(line, 1.0), edge);
	float fill = clamp(0.5 - d / px, 0.0, 1.0);
	return mix(result, vec4(color, 1.0), fill);
}

void fragment() {
	// x -0.46 to 0.46, y 0 at the top to 1 at the bottom.
	vec2 p = vec2((UV.x - 0.5) * 0.92, UV.y);
	float px = max(fwidth(p.y), 1e-4);
	vec4 color = vec4(0.0);
	float s = sign(p.x);
	vec2 m = vec2(abs(p.x), p.y);

	// Sleeves hang a little away from the body.
	vec2 shoulder = vec2(0.20, 0.36), cuff = vec2(0.385, 0.80);
	vec2 along = normalize(cuff - shoulder);
	vec2 across = vec2(along.y, -along.x);
	float down = dot(m - shoulder, along) / length(cuff - shoulder);
	float out_ = dot(m - shoulder, across);
	float width = mix(0.105, 0.070, clamp(down, 0.0, 1.0));
	float sleeve = max(abs(out_) - width, max(-down * 0.48 - 0.02, (down - 1.0) * 0.48));
	vec3 cloth = silk_sleeve(vec2(0.5 + out_ / width * 0.25, clamp(down, 0.0, 1.0)), sleeve_pattern, sleeve_main, sleeve_second);
	cloth *= 1.0 - 0.20 * smoothstep(-width, width, -out_);
	color = over(color, cloth, sleeve, px);

	// Body: broad at the shoulders, narrower at the waist.
	float body = quad(m, vec2(-0.5, 0.335), vec2(0.165, 0.335), vec2(0.255, 0.42), vec2(-0.5, 0.42));
	body = min(body, quad(m, vec2(-0.5, 0.42), vec2(0.255, 0.42), vec2(0.185, 0.93), vec2(-0.5, 0.93)));
	vec2 on = vec2(0.5 + p.x / 0.50 * 0.5, clamp((0.93 - p.y) / 0.595, 0.0, 1.0));
	vec3 jacket = silk_body(on, body_pattern, body_main, body_second);
	jacket *= 1.0 - 0.16 * smoothstep(0.10, 0.25, m.x) - 0.08 * smoothstep(0.75, 0.93, p.y);
	color = over(color, jacket, body, px);
	float collar = max(abs(p.x) - 0.085, abs(p.y - 0.325) - 0.026);
	color = over(color, body_second, collar, px);

	// Cap with its peak.
	vec2 q = p - vec2(0.0, 0.225);
	float cap = max(length(q * vec2(1.0, 1.08)) - 0.165, q.y - 0.035);
	vec3 capped = silk_cap(vec2(0.5 + q.x / 0.33 * 0.5, clamp((0.035 - q.y) / 0.19, 0.0, 1.0)), cap_pattern, cap_main, cap_second);
	capped *= 1.0 - 0.18 * smoothstep(0.02, 0.17, length(q - vec2(-0.04, -0.06)));
	float peak = max(length((q - vec2(0.0, 0.040)) * vec2(1.0, 4.2)) - 0.155, 0.018 - q.y);
	color = over(color, cap_main * 0.80, peak, px);
	color = over(color, capped, cap, px);
	color = over(color, cap_second, length(q - vec2(0.0, -0.158)) - 0.016, px);
	COLOR = color;
}
