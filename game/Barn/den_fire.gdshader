shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// Flames on an upright sheet, and the flame of a candle. The picture is pulled upward by the heat and torn by it.

#include "res://game/Figures/noise.gdshaderinc"

uniform float time = 0.0;
uniform float candle = 0.0;
// A number of its own, how high it burns, how it leans.
instance uniform vec3 own = vec3(0.0, 1.0, 0.0);

vec3 burn(float heat) {
	// From the red of the tips to the pale heart, in steps with soft edges, as they would be painted.
	vec3 c = vec3(1.00, 0.11, 0.008) * 1.5;
	c = mix(c, vec3(1.00, 0.27, 0.020) * 2.3, smoothstep(0.20, 0.30, heat));
	c = mix(c, vec3(1.00, 0.45, 0.065) * 3.2, smoothstep(0.44, 0.56, heat));
	return mix(c, vec3(1.00, 0.63, 0.20) * 3.6, smoothstep(0.80, 0.98, heat));
}

void fragment() {
	vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y);
	if (candle > 0.5) {
		float sway = 0.18 * (noise(vec2(time * 1.7 + own.x * 9.0, 3.0)) - 0.5) * p.y;
		float high = 0.80 + 0.14 * noise(vec2(time * 3.1 + own.x * 5.0, 8.0));
		float y = p.y / high;
		float wide = 0.42 * sqrt(max(y, 0.0)) * pow(max(1.0 - y, 0.0), 0.75) * 1.9;
		float d = 1.0 - abs(p.x - sway) / max(wide, 0.001);
		ALBEDO = burn(0.35 + 0.75 * d * (1.0 - 0.4 * y));
		ALPHA = y < 1.0 ? smoothstep(0.0, 0.35, d) : 0.0;
	} else {
		float t = time * 0.95 + own.x * 31.0;
		vec2 q = vec2(p.x * 1.9 + own.x * 13.0 + own.z * p.y, p.y * 1.25);
		vec2 pull = vec2(noise(vec2(q.x * 1.3, q.y * 1.1 - t * 0.8)) - 0.5, noise(vec2(q.x * 1.7 + 5.0, q.y * 1.3 - t * 1.1)) - 0.5);
		q += pull * vec2(0.85, 0.5) * (0.25 + p.y);
		float tongues = 0.62 * noise(vec2(q.x * 2.3, q.y * 1.45 - t * 1.9)) + 0.27 * noise(vec2(q.x * 5.3 + 3.0, q.y * 2.9 - t * 3.0)) + 0.11 * noise(vec2(q.x * 11.0, q.y * 6.0 - t * 4.6));
		float x = p.x + 0.35 * pull.x * p.y;
		float high = own.y * (1.0 - 0.62 * x * x);
		float heat = tongues * 1.45 + 0.34 - 1.20 * p.y / max(high, 0.05) - 0.55 * pow(abs(x), 3.0);
		ALBEDO = burn(heat);
		ALPHA = smoothstep(0.10, 0.20, heat) * smoothstep(1.0, 0.86, abs(p.x)) * smoothstep(0.0, 0.05, p.y) * (0.72 + 0.28 * smoothstep(0.2, 0.6, heat));
	}
}
