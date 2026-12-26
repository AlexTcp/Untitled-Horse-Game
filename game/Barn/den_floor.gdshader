shader_type spatial;

// Oak blocks laid in a herringbone, waxed every autumn.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 pale : source_color = vec3(0.60, 0.41, 0.25);
uniform vec3 dark : source_color = vec3(0.33, 0.195, 0.110);

const float WIDE = 0.105;  // of a block, in metres
const float LONG = 5.0;    // its length, in widths

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = mat2(vec2(0.7071, 0.7071), vec2(-0.7071, 0.7071)) * at.xz / WIDE + 400.0;
	vec2 cell = floor(p), inside = fract(p);
	float step_ = mod(cell.x - cell.y, 2.0 * LONG);
	vec2 block, on; // which block, and where on it: along (0 to LONG), across (0 to 1)
	if (step_ < LONG) {
		block = vec2(cell.x - step_, cell.y);
		on = vec2(step_ + inside.x, inside.y);
	} else {
		float up = 2.0 * LONG - 1.0 - step_;
		block = vec2(cell.x, cell.y - up) + 500.0;
		on = vec2(up + inside.y, inside.x);
	}
	float own = hash(block), other = hash(block + 77.0);
	float grain = noise(vec2(on.x * 0.8 + own * 50.0, on.y * 9.0 + other * 30.0)) * 0.6 + noise(vec2(on.x * 2.0, on.y * 38.0 + own * 90.0)) * 0.4;
	float edge = min(min(on.x, LONG - on.x), min(on.y, 1.0 - on.y));
	float wide = max(fwidth(p.x), fwidth(p.y));
	float gap = 1.0 - smoothstep(0.015, 0.05 + wide, edge);
	ALBEDO = mix(dark, pale, clamp(0.16 + 0.44 * own + 0.42 * grain, 0.0, 1.0)) * (1.0 - 0.55 * gap / (1.0 + 2.0 * wide));
	ROUGHNESS = 0.30 + 0.16 * grain + 0.20 * other * 0.5;
	SPECULAR = 0.5;
}
