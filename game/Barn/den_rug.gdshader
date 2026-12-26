shader_type spatial;

// The rug before the hearth: a border of rosettes round a field of small leaves, and a shield in its middle.

#include "res://game/Figures/noise.gdshaderinc"

uniform sampler2D woven : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec2 size = vec2(2.3, 1.4); // metres
uniform vec3 red : source_color = vec3(0.50, 0.12, 0.14);
uniform vec3 blue : source_color = vec3(0.115, 0.165, 0.27);
uniform vec3 cream : source_color = vec3(0.86, 0.76, 0.56);
uniform vec3 gold : source_color = vec3(0.72, 0.50, 0.23);

varying vec2 at;

void vertex() {
	at = (UV - 0.5) * size;
}

float line(float d, float half_wide, float soft) {
	return smoothstep(half_wide + soft, half_wide, abs(d));
}

void fragment() {
	// Knots: colours change from one to the next, never within one.
	vec2 p = at;
	float soft = max(fwidth(at.x), fwidth(at.y)) * 0.7;
	vec2 away = size * 0.5 - abs(p);
	float rim = min(away.x, away.y);
	vec3 color = red;
	// The field.
	float leaf = texture(woven, vec2(p.x, abs(p.y)) / vec2(0.17, 0.225)).a;
	color = mix(color, gold * 0.92, leaf * 0.60);
	// The shield in the middle: steps of a diamond.
	vec2 m = abs(p) / vec2(0.62, 0.40);
	float shield = m.x + m.y + 0.06 * abs(sin(atan(m.y, m.x + 1e-4) * 8.0));
	color = mix(color, cream, smoothstep(1.0 + soft * 3.0, 1.0, shield));
	color = mix(color, blue, smoothstep(0.94 + soft * 3.0, 0.94, shield));
	color = mix(color, gold, line(shield - 0.70, 0.022, soft * 3.0));
	vec2 r = p / 0.17;
	float turn = atan(r.y, r.x);
	color = mix(color, cream, smoothstep(0.05, 0.0, length(r) - 0.78 - 0.20 * cos(turn * 8.0)));
	color = mix(color, red, smoothstep(0.05, 0.0, length(r) - 0.48 - 0.12 * cos(turn * 8.0)));
	color = mix(color, gold, smoothstep(0.05, 0.0, length(r) - 0.18));
	// The border runs round it, a rosette every hand's breadth.
	float side = step(away.y, away.x); // 1 on the long sides
	float along = mix(p.y, p.x, side);
	float into = rim - 0.115;
	vec2 b = vec2((fract(along / 0.146 + 0.5) - 0.5) * 0.146, into) / 0.046;
	float round_ = length(b), way = atan(b.y, b.x);
	vec3 band = blue;
	band = mix(band, gold, line(into - 0.030 * sin(along / 0.146 * TAU + 1.57), 0.006, soft));
	band = mix(band, cream, smoothstep(0.08, 0.0, round_ - 0.80 - 0.16 * cos(way * 6.0)));
	band = mix(band, mod(floor(along / 0.146 + 0.5), 2.0) < 0.5 ? red : gold, smoothstep(0.08, 0.0, round_ - 0.48));
	color = mix(color, band, smoothstep(0.182 + soft, 0.182, rim));
	color = mix(color, cream, line(rim - 0.186, 0.006, soft));
	color = mix(color, gold, line(rim - 0.200, 0.005, soft));
	color = mix(color, cream, line(rim - 0.046, 0.006, soft));
	color = mix(color, red * 0.7, smoothstep(0.030 + soft, 0.030, rim));
	// Wool, a little worn along the middle where people walk.
	float knots = hash(floor(at * vec2(420.0, 330.0)));
	color *= 0.86 + 0.20 * knots;
	color = mix(color, color * 1.12 + 0.012, noise(at * 3.0 + 2.0));
	// The fringe at both ends.
	float end = size.x * 0.5 - abs(p.x);
	if (end < 0.055) {
		float strand = fract(p.y * 95.0 + 0.6 * noise(vec2(p.y * 40.0, end * 50.0)));
		if (strand > 0.62 || end < 0.012 * hash(vec2(floor(p.y * 95.0), 3.0)))
			discard;
		color = cream * (0.75 + 0.3 * strand);
	}
	ALBEDO = color;
	ROUGHNESS = 0.96;
	SPECULAR = 0.15;
}
