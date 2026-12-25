shader_type sky;
// A painted sky: warm at the horizon, clouds with flat bases lit from the sun's side. It stands still, so the light it
// gives is worked out once.

uniform vec3 top : source_color = vec3(0.42, 0.643, 0.776);
uniform vec3 middle : source_color = vec3(0.66, 0.80, 0.85);
uniform vec3 horizon : source_color = vec3(0.965, 0.851, 0.69);
uniform vec3 cloud_light : source_color = vec3(1.0, 0.97, 0.90);
uniform vec3 cloud_shade : source_color = vec3(0.72, 0.74, 0.80);
uniform vec3 sun_glow : source_color = vec3(1.0, 0.86, 0.62);
uniform vec3 to_sun = vec3(0.6, 0.5, 0.3);
uniform float cover = 0.45;                 // 0 clear to 1 overcast

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 345.45));
	p += dot(p, p + 34.345);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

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
	COLOR = c;
}
