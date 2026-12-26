shader_type canvas_item;
// Goes over a photograph with a brush. Every point takes the calmest of eight sectors around it (a Kuwahara filter), in an
// ellipse that lies along the form: strokes follow neck, jaw and mane, and edges stay sharp. Around the eye the brush is fine.
// Then the relief of the paint and the weave of the canvas catch a little light, and the corners sink into the dark.

uniform float brush = 8.5;                 // half a stroke, in points of the picture
uniform vec2 focus = vec2(0.6, 0.3);       // the eye
uniform float corners = 0.55;
uniform float dusk = 0.55;                 // how far everything away from the head sinks into the dark

// Its own input: the built-in TEXTURE may not be read from a function.
uniform sampler2D plate : filter_linear, repeat_disable;

vec3 photo(vec2 uv) {
	return textureLod(plate, clamp(uv, vec2(0.001), vec2(0.999)), 0.0).rgb;
}

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float soft(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	vec2 px = 1.0 / vec2(textureSize(plate, 0));
	// The way the form runs here.
	vec3 lean = vec3(0.0);
	for (int j = -3; j <= 3; j++)
		for (int i = -3; i <= 3; i++) {
			vec2 at = UV + vec2(float(i), float(j)) * 1.6 * px;
			vec3 gx = photo(at + vec2(1.5 * px.x, 0.0)) - photo(at - vec2(1.5 * px.x, 0.0));
			vec3 gy = photo(at + vec2(0.0, 1.5 * px.y)) - photo(at - vec2(0.0, 1.5 * px.y));
			lean += exp(-float(i * i + j * j) / 9.0) * vec3(dot(gx, gx), dot(gy, gy), dot(gx, gy));
		}
	float root = sqrt((lean.x - lean.y) * (lean.x - lean.y) + 4.0 * lean.z * lean.z);
	float most = 0.5 * (lean.x + lean.y + root), least = 0.5 * (lean.x + lean.y - root);
	vec2 way = vec2(most - lean.x, -lean.z);
	way = length(way) > 1e-6 ? normalize(way) : vec2(0.87, -0.5);
	float drawn = most + least > 1e-5 ? (most - least) / (most + least) : 0.0;

	float fine = smoothstep(0.045, 0.24, length((UV - focus) * vec2(1.0, px.x / px.y)));
	float wide = mix(1.6, brush, fine);
	float a = wide * (1.0 + drawn), b = wide / (1.0 + drawn);
	vec2 other = vec2(-way.y, way.x);
	vec3 mean[8];
	vec3 square[8];
	float weight[8];
	for (int k = 0; k < 8; k++) {
		mean[k] = vec3(0.0);
		square[k] = vec3(0.0);
		weight[k] = 0.0;
	}
	int reach = int(ceil(a));
	for (int j = -reach; j <= reach; j++)
		for (int i = -reach; i <= reach; i++) {
			vec2 o = vec2(float(i), float(j));
			vec2 v = vec2(dot(o, way) / a, dot(o, other) / b);
			float d = dot(v, v);
			if (d > 1.0)
				continue;
			vec3 c = photo(UV + o * px);
			float turn = atan(v.y, v.x) / TAU * 8.0;
			float fall = exp(-2.2 * d);
			for (int k = 0; k < 8; k++) {
				float off = abs(mod(turn - float(k) + 12.0, 8.0) - 4.0);
				float share = d < 0.02 ? 0.125 : max(0.0, 1.0 - off * 0.9);
				float s = share * fall;
				mean[k] += c * s;
				square[k] += c * c * s;
				weight[k] += s;
			}
		}
	vec3 sum = vec3(0.0);
	float all = 0.0;
	for (int k = 0; k < 8; k++) {
		vec3 m = mean[k] / max(weight[k], 1e-4);
		vec3 spread = abs(square[k] / max(weight[k], 1e-4) - m * m);
		float s = 1.0 / (1.0 + pow(255.0 * sqrt(spread.r + spread.g + spread.b) * 0.5, 6.0));
		sum += m * s;
		all += s;
	}
	vec3 c = all > 1e-9 ? sum / all : photo(UV);

	// The ridges of the paint, along the stroke, and the canvas under it.
	vec2 p = UV / px;
	float ridge = soft(vec2(dot(p, way) * 0.055, dot(p, other) * 0.38)) - 0.5;
	float weave = 0.5 * sin(p.x * 2.1) * sin(p.y * 0.35 + 1.0) + 0.5 * sin(p.y * 2.1) * sin(p.x * 0.35);
	float tone = dot(c, vec3(0.30, 0.59, 0.11));
	c *= 1.0 + fine * (0.22 * ridge + 0.02 * weave) * smoothstep(0.02, 0.25, tone);
	vec2 from = (UV - focus - vec2(0.02, 0.06)) * vec2(1.0, 1.15);
	c *= 1.0 - dusk * smoothstep(0.26, 0.78, length(from) + 0.10 * clamp(from.y, 0.0, 1.0));
	c *= 1.0 - 0.66 * smoothstep(0.27, 0.64, UV.y - focus.y);
	vec2 q = UV * 2.0 - 1.0;
	c *= 1.0 - corners * smoothstep(0.55, 1.55, length(q * vec2(0.95, 1.05)));
	COLOR = vec4(c, 1.0);
}
