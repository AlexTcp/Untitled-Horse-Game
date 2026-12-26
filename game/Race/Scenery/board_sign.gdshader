shader_type spatial;

// A painted sign: the name of a stable or an enamel number. The lettering comes from one large flat picture.

#include "res://game/Figures/noise.gdshaderinc"

uniform sampler2D names : source_color, filter_linear, repeat_disable;

// Width and height of the sign in metres. It hangs from y = 0.
uniform vec2 size = vec2(1.1, 0.156);
// 1 for enamel on iron, 0 for paint on wood.
uniform float enamel = 0.0;
// Its part of the picture: left, top, width and height, in shares.
instance uniform vec4 region = vec4(0.0, 0.0, 1.0, 1.0);

varying vec2 at;
varying float flat_on;

void vertex() {
	at = VERTEX.xy;
	flat_on = NORMAL.z;
}

vec3 seen(vec2 uv) {
	vec2 a = dFdx(uv) * 0.25, b = dFdy(uv) * 0.25;
	return 0.25 * (texture(names, uv + a + b * 0.5).rgb + texture(names, uv - a - b * 0.5).rgb + texture(names, uv + b - a * 0.5).rgb + texture(names, uv - b + a * 0.5).rgb);
}

void fragment() {
	vec2 share = clamp(vec2(at.x / size.x + 0.5, -at.y / size.y), vec2(0.004, 0.02), vec2(0.996, 0.98));
	vec3 color = seen(region.xy + share * region.zw);
	vec2 own = at + region.yx * 31.0;
	vec2 inside = vec2(size.x * 0.5 - abs(at.x), min(-at.y, size.y + at.y));
	float rim = min(inside.x, inside.y);
	float tilt = 0.0, rough = 0.28;
	if (enamel < 0.5) {
		float strokes = noise(vec2(own.x * 11.0, own.y * 520.0));
		color *= 0.93 + 0.14 * strokes;
		tilt = (strokes - 0.5) * 0.16;
		rough = 0.40 + 0.12 * strokes;
		// Here and there the paint has come off an edge.
		float chipped = smoothstep(0.80, 0.90, noise(own * vec2(70.0, 150.0)) + 0.24 * smoothstep(0.006, 0.0, rim)) * smoothstep(0.009, 0.003, rim);
		color = mix(color, vec3(0.27, 0.165, 0.094) * (0.8 + 0.4 * strokes), chipped);
		rough = mix(rough, 0.85, chipped);
	} else {
		color *= 0.97 + 0.06 * noise(own * 90.0);
		// Rust begins at the rim, and at the hole by which it hangs.
		float close = max(smoothstep(0.004, 0.0, rim) * 0.7, smoothstep(0.014, 0.007, length(at + vec2(0.0, 0.004))));
		float rust = smoothstep(0.90, 1.0, noise(own * 150.0) * 0.8 + 0.55 * close) * step(0.01, close);
		color = mix(color, vec3(0.16, 0.07, 0.035), rust * 0.75);
	}
	if (!FRONT_FACING || flat_on < -0.5)
		color = vec3(0.10, 0.065, 0.04);
	ALBEDO = color;
	ROUGHNESS = rough;
	SPECULAR = 0.5;
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * MODEL_MATRIX * vec4(0.0, tilt, 0.0, 0.0)).xyz);
}
