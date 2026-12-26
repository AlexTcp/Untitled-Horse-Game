shader_type spatial;

// A carved frame under gold leaf: beads along its outer edge, a row of laurel in the hollow, and the red clay that shows where it is worn.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 gold : source_color = vec3(0.88, 0.66, 0.31);
uniform vec3 clay : source_color = vec3(0.36, 0.13, 0.06);
instance uniform vec2 half_size = vec2(0.5, 0.6); // metres
instance uniform float deep = 0.07;               // from the outer edge to the picture

varying vec3 at;

void vertex() {
	at = VERTEX;
}

// How high the carving stands. along: on the side it belongs to; into: 0 at the outer edge, 1 at the picture.
float carved(vec2 p) {
	float beads = smoothstep(0.34, 0.12, abs(p.y - 0.235) / 0.30) * (0.30 + 0.70 * smoothstep(0.50, 0.16, abs(fract(p.x / (deep * 0.44)) - 0.5)));
	vec2 leaf = vec2(fract(p.x / (deep * 0.72)) - 0.5, (p.y - 0.60) / 0.20);
	float blade = smoothstep(1.0, 0.55, abs(leaf.y) + 1.35 * abs(leaf.x + 0.10 - 0.20 * abs(leaf.y)));
	float vein = smoothstep(0.02, 0.10, abs(leaf.y));
	return max(beads, blade * (0.45 + 0.55 * vein)) + 0.7 * smoothstep(0.86, 0.95, p.y);
}

void fragment() {
	vec2 away = half_size - abs(at.xy);
	bool upright = away.x < away.y;
	vec2 p = vec2(upright ? at.y : at.x, min(away.x, away.y) / deep);
	float h = carved(p);
	vec2 e = vec2(deep * 0.05, 0.05);
	vec2 slope = vec2(carved(p + vec2(e.x, 0.0)) - carved(p - vec2(e.x, 0.0)), carved(p + vec2(0.0, e.y)) - carved(p - vec2(0.0, e.y))) * 0.42;
	// Into the frame is toward its middle.
	vec2 inward = upright ? vec2(-sign(at.x), 0.0) : vec2(0.0, -sign(at.y));
	vec2 onward = upright ? vec2(0.0, 1.0) : vec2(1.0, 0.0);
	NORMAL = normalize(NORMAL - (VIEW_MATRIX * MODEL_MATRIX * vec4(onward * slope.x + inward * slope.y, 0.0, 0.0)).xyz);
	float worn = noise(at.xy * 90.0) * 0.6 + noise(at.xy * 310.0) * 0.4;
	float leafed = smoothstep(0.02, 0.45, h + 0.45 * worn);
	ALBEDO = mix(clay, gold * (0.90 + 0.16 * worn), leafed);
	METALLIC = 0.35 + 0.60 * leafed;
	ROUGHNESS = 0.52 - 0.22 * leafed + 0.10 * worn;
	SPECULAR = 0.6;
	AO = 0.45 + 0.55 * smoothstep(0.0, 0.6, h + 0.15);
	AO_LIGHT_AFFECT = 0.6;
}
