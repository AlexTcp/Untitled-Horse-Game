shader_type sky;
// A painted sky: warm at the horizon, clouds with flat bases lit from the sun's side. It stands still, so the light it
// gives is worked out once.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 top : source_color = vec3(0.42, 0.643, 0.776);
uniform vec3 middle : source_color = vec3(0.66, 0.80, 0.85);
uniform vec3 horizon : source_color = vec3(0.965, 0.851, 0.69);
uniform vec3 cloud_light : source_color = vec3(1.0, 0.97, 0.90);
uniform vec3 cloud_shade : source_color = vec3(0.72, 0.74, 0.80);
uniform vec3 sun_glow : source_color = vec3(1.0, 0.86, 0.62);
uniform vec3 to_sun = vec3(0.6, 0.5, 0.3);
uniform float cover = 0.45;                 // 0 clear to 1 overcast
uniform vec3 haze : source_color = vec3(0.92, 0.86, 0.75);
uniform int country = 3;                    // the number of its Setting: 0 shore, 1 town, 2 lake, 3 park

float billow(vec2 p) {
	float sum = 0.0, size = 0.5;
	for (int i = 0; i < 5; i++) {
		sum += size * noise(p);
		p = mat2(vec2(1.62, 1.18), vec2(-1.18, 1.62)) * p + 11.7;
		size *= 0.5;
	}
	return sum;
}

void sky() {
	vec3 dir = EYEDIR;
	float up = clamp(dir.y, 0.0, 1.0);
	vec3 c = mix(horizon, middle, smoothstep(0.0, 0.16, up));
	c = mix(c, top, smoothstep(0.10, 0.75, up));
	vec3 sun = normalize(to_sun);
	float near_sun = max(dot(dir, sun), 0.0);
	c += sun_glow * (0.10 * pow(near_sun, 5.0) + 0.22 * pow(near_sun, 40.0)) * (1.0 - 0.8 * cover * cover);
	if (dir.y > 0.005) {
		// Clouds lie on a shell overhead, so they crowd together toward the horizon.
		vec2 at = dir.xz / (dir.y + 0.16) * 1.15 + 3.0;
		float thick = billow(at);
		float edge = mix(0.66, 0.22, cover);
		float body = smoothstep(edge, edge + 0.10, thick);
		// Thinner toward the sun means lit.
		float lit = clamp(0.55 + 3.2 * (thick - billow(at + normalize(sun.xz) * 0.16)) - 0.9 * smoothstep(edge + 0.08, edge + 0.42, thick), 0.0, 1.0);
		vec3 cloud = mix(cloud_shade, cloud_light, lit);
		float low = smoothstep(0.01, 0.10, dir.y);
		c = mix(c, mix(horizon, cloud, 0.35 + 0.65 * low), body * mix(0.35, 0.95, low));
	}
	// The land beyond the end of the world: ridges one behind the other, each paler than the one before it.
	// Taken round a circle, so that they meet where they began.
	float around = atan(dir.x, -dir.z);                       // 0 behind the backstretch
	vec2 circle = normalize(dir.xz + vec2(0.0, 1e-6));
	float rise = dir.y / max(length(dir.xz), 0.01);
	float land = country == 0 ? smoothstep(0.5, -0.1, cos(around)) : 1.0;       // out to sea there is none
	vec3 wood = country == 1 ? vec3(0.23, 0.26, 0.26) : vec3(0.20, 0.31, 0.25);
	float high = country == 2 ? 1.7 : country == 0 ? 0.55 : 1.0;
	for (int i = 0; i < 3; i++) {
		float n = float(i);
		vec2 at = circle * (4.0 + 3.0 * n), other = vec2(60.0 + 20.0 * n, 90.0 + 31.0 * n);
		float ridge = (0.040 - 0.012 * n) * high * (0.45 + 1.1 * noise(at + other) + 0.25 * noise(at * 3.7 + other));
		ridge += (0.0015 + 0.0016 * n) * noise(circle * (170.0 + 90.0 * n) + other + 700.0);                // crowns of trees
		if (country == 1 && i == 2) {
			// Roofs of the town, a steeple here and there.
			float block = (around / TAU + 1.0) * 289.0, chimney = (around / TAU + 1.0) * 491.0;
			float roof = 0.010 + 0.017 * hash(vec2(floor(block), 3.0));
			float stack = step(0.80, hash(vec2(floor(chimney), 5.0))) * step(abs(fract(chimney) - 0.5), 0.07) * (0.03 + 0.028 * hash(vec2(floor(chimney), 8.0)));
			ridge = max(roof, stack);
		}
		float cover_ = 1.0 - smoothstep(-0.0006, 0.0006, rise - ridge * land);
		c = mix(c, mix(wood, mix(haze, horizon, 0.4), 0.80 - 0.15 * n), cover_ * step(0.001, land));
	}
	COLOR = c;
}
