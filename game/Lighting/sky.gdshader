shader_type sky;
// A painted sky: deep overhead and light at the horizon, heaped clouds with flat feet that stand over the hills, and a
// thin veil high up. It stands still, so the light it gives is worked out once.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 top : source_color = vec3(0.14, 0.42, 0.68);
uniform vec3 middle : source_color = vec3(0.44, 0.68, 0.85);
uniform vec3 horizon : source_color = vec3(0.86, 0.90, 0.88);
uniform vec3 cloud_light : source_color = vec3(1.0, 0.98, 0.94);
uniform vec3 cloud_shade : source_color = vec3(0.62, 0.70, 0.80);
uniform vec3 sun_glow : source_color = vec3(1.0, 0.86, 0.62);
uniform vec3 to_sun = vec3(0.6, 0.5, 0.3);
uniform float cover = 0.45;                 // 0 clear to 1 overcast
uniform vec3 air : source_color = vec3(0.62, 0.74, 0.82);       // what the land fades to
uniform vec3 ground : source_color = vec3(0.45, 0.42, 0.28);    // what the land throws back up
uniform int country = 3;                    // the number of its Setting: 0 shore, 1 town, 2 lake, 3 park
uniform float rain = 0.0;                   // 1 when it falls in the distance too
uniform float turned = 0.0;                 // the heaped clouds, taken round by this angle
uniform vec3 woods : source_color = vec3(0.220, 0.357, 0.294);             // on the hills
uniform vec3 woods_other : source_color = vec3(0.290, 0.416, 0.271);

float billow(vec2 p) {
	float sum = 0.0, size = 0.5;
	for (int i = 0; i < 5; i++) {
		sum += size * noise(p);
		p = mat2(vec2(1.62, 1.18), vec2(-1.18, 1.62)) * p + 11.7;
		size *= 0.5;
	}
	return sum;
}

// Noise that meets itself again after `lap` cells, for what runs all the way round.
float ringed(vec2 p, float lap) {
	vec2 i = floor(p), f = p - i;
	f = f * f * (3.0 - 2.0 * f);
	float a = mod(i.x, lap), b = mod(i.x + 1.0, lap);
	return mix(mix(hash(vec2(a, i.y)), hash(vec2(b, i.y)), f.x), mix(hash(vec2(a, i.y + 1.0)), hash(vec2(b, i.y + 1.0)), f.x), f.y);
}

// One ring of heaped clouds, `count` places for one all the way round. Each is a pile of balls with a flat foot, lit as
// balls are. rgb: its colour, a: how solid it is here. `sun` is seen from the cloud: right, up and toward us.
vec4 heaps(float around, float rise, float ring, float count, float foot, float many, vec3 sun) {
	vec2 at = vec2(around / TAU + 0.5, rise / TAU) * count;
	// Their outline is frayed, coarse and fine.
	vec2 loose = at;
	float wide = 5.0, far = 0.15;
	for (int i = 0; i < 3; i++) {
		loose += far * (vec2(ringed(at * wide + vec2(0.0, ring * 31.0), wide * count), ringed(at * wide + vec2(0.0, ring * 31.0 + 57.0), wide * count)) - 0.5);
		wide *= 3.0;
		far *= 0.42;
	}
	float solid = 0.0, nearest = -1.0, height = 0.0;
	vec2 lean = vec2(0.0);
	foot = foot / TAU * count;
	for (int c = -1; c <= 1; c++) {
		float own = mod(floor(at.x) + float(c), count);
		if (hash(vec2(own, ring * 9.0 + 1.0)) > many)
			continue;
		float half_ = 0.30 + 0.32 * hash(vec2(own, ring * 9.0 + 2.0));
		float mid = floor(at.x) + float(c) + 0.5 + 0.4 * (hash(vec2(own, ring * 9.0 + 3.0)) - 0.5);
		float base = foot * (0.80 + 0.5 * hash(vec2(own, ring * 9.0 + 4.0)));
		// Flat underneath, each by its own foot.
		float above = smoothstep(base - 0.012, base + 0.03, mix(at.y, loose.y, 0.25));
		if (above <= 0.0)
			continue;
		float crown = (hash(vec2(own, ring * 9.0 + 5.0)) - 0.5) * 0.9;            // where it is highest
		for (int k = 0; k < 9; k++) {
			float n = float(k);
			float s = hash(vec2(own * 11.0 + n, ring * 9.0 + 6.0));
			float t = k < 5 ? (n - 2.0) / 2.0 : crown + (n - 6.5) * 0.28;
			float slim = max(0.12, 1.0 - 0.75 * t * t);
			float r = half_ * (k < 5 ? 0.24 + 0.20 * s : 0.20 + 0.18 * s) * (0.35 + 0.65 * slim);
			vec2 ball = vec2(mid + t * half_, base + (k < 5 ? r * 0.55 : half_ * (0.30 + 0.38 * s) * slim));
			vec2 d = (loose - ball) / r;
			float in_ = 1.0 - dot(d, d);
			if (in_ > 0.0) {
				solid = max(solid, above * smoothstep(0.0, 0.16, in_));
				float front = sqrt(in_) * r + 0.05 * s * half_;
				if (front > nearest) {
					nearest = front;
					lean = d;
					height = (loose.y - base) / half_;
				}
			}
		}
	}
	vec3 out_ = vec3(lean, sqrt(max(0.0, 1.0 - dot(lean, lean))));
	float thick = clamp(nearest / 0.17, 0.0, 1.0);
	float curl = ringed(at * 27.0 + vec2(0.0, 90.0 + ring), 27.0 * count) - 0.5;
	float lit = smoothstep(-0.30, 0.75, dot(out_, sun) + 0.35 * (height - 0.35) + 0.34 * curl);
	// With the sun behind it the light comes through where it is thin, and its heart is dark.
	float behind = smoothstep(0.1, 0.8, -sun.z);
	lit = mix(lit, 1.0 - 0.85 * smoothstep(0.10, 0.95, thick + 0.35 * curl), behind);
	return vec4(mix(cloud_shade, cloud_light * (1.0 + 0.10 * behind), clamp(lit, 0.0, 1.0)), solid);
}

void sky() {
	vec3 dir = EYEDIR;
	vec3 sun = normalize(to_sun);
	float up = clamp(dir.y, 0.0, 1.0);
	float around = atan(dir.x, -dir.z);                       // 0 behind the backstretch
	vec2 circle = normalize(dir.xz + vec2(0.0, 1e-6));
	float rise = dir.y / max(length(dir.xz), 0.01);
	float near_sun = max(dot(dir, sun), 0.0);
	// Warm low down under the sun, cooler on the other side.
	float facing = 0.5 + 0.5 * dot(circle, normalize(sun.xz));
	vec3 low = mix(mix(horizon, middle, 0.30), horizon, facing);
	vec3 c = mix(low, middle, smoothstep(0.0, 0.17, up));
	c = mix(c, top, smoothstep(0.07, 0.58, up));
	float open = 1.0 - 0.85 * cover * cover;
	c += sun_glow * (0.13 * pow(near_sun, 4.0) + 0.30 * pow(near_sun, 38.0)) * open;
	// While it is still so low one can look into it.
	if (!AT_CUBEMAP_PASS)
		c += sun_glow * smoothstep(0.205, 0.195, sun.y) * (0.35 * pow(near_sun, 260.0) + 0.9 * pow(near_sun, 2600.0) + 5.0 * smoothstep(0.99970, 0.99982, near_sun));
	float closed = smoothstep(0.75, 0.95, cover);
	if (dir.y > 0.004) {
		// The high clouds lie on a shell overhead, so they crowd together toward the horizon.
		vec2 at = dir.xz / (dir.y + 0.16) * 1.15 + 3.0;
		if (closed > 0.0) {
			float thick = billow(at);
			float lit = clamp(0.50 + 2.6 * (thick - billow(at + normalize(sun.xz) * 0.22)) - 0.9 * smoothstep(0.30, 0.72, thick), 0.0, 1.0);
			vec3 lid = mix(cloud_shade, cloud_light, lit);
			c = mix(c, mix(low, lid, 0.25 + 0.75 * smoothstep(0.01, 0.14, dir.y)), closed * (0.80 + 0.20 * smoothstep(0.25, 0.5, thick)));
		} else {
			float veil = smoothstep(0.42, 0.80, billow(at * vec2(0.5, 1.5) + 20.0)) * smoothstep(0.03, 0.20, dir.y);
			c = mix(c, mix(low, cloud_light, 0.7), 0.34 * veil);
			vec3 seen = vec3(dot(sun, vec3(circle.y * -1.0, 0.0, circle.x)), sun.y, -dot(sun.xz, circle));
			// (right as we look at the cloud, up, toward us)
			for (int ring = 0; ring < 3; ring++) {
				float n = float(ring);
				vec4 heap = heaps(around + turned, rise, n, 34.0 - 10.0 * n, 0.062 + 0.060 * n + 0.03 * n * n, cover * (1.25 - 0.12 * n), seen);
				float pale = 0.52 - 0.20 * n;
				c = mix(c, mix(heap.rgb, low, pale), heap.a * (1.0 - 0.5 * pale));
			}
		}
	}
	// The land beyond the end of the world: ridges one behind the other, each bluer than the one before it, with mist at
	// their feet. Taken round a circle, so that they meet where they began.
	float land = country == 0 ? smoothstep(0.5, -0.1, cos(around)) : 1.0;       // out to sea there is none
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
		vec3 wood = mix(woods, woods_other, smoothstep(0.35, 0.65, 0.6 * noise(circle * (15.0 + 8.0 * n) + rise * 60.0 + other + 300.0) + 0.4 * noise(circle * (150.0 + 60.0 * n) + rise * 300.0 + other)));
		if (country == 1 && i == 2)
			wood = vec3(0.055, 0.075, 0.085);
		// Slopes toward the sun are lighter.
		float slope = noise(circle * (23.0 + 9.0 * n) + rise * 40.0 + other);
		vec3 far = mix(wood * (0.8 + 0.7 * slope) * mix(vec3(1.0), sun_glow * 1.3, facing), air, 0.80 - 0.17 * n);
		far = mix(far, mix(air, low, 0.45), 0.42 * smoothstep(ridge * land, 0.0, rise));
		c = mix(c, far, cover_ * step(0.001, land));
	}
	if (rain > 0.0 && dir.y > -0.01) {
		// Curtains of rain under the clouds, slanting with the wind, thick here and thin there.
		float turn = around / TAU + 0.5 + rise * 0.045;
		float curtain = smoothstep(0.30, 0.78, ringed(vec2(turn * 26.0, 3.0), 26.0) * 0.65 + ringed(vec2(turn * 71.0, 8.0), 71.0) * 0.35);
		float thread = ringed(vec2(turn * 900.0, 15.0 + rise * 6.0), 900.0);
		c = mix(c, mix(air, cloud_shade, 0.35) * (0.86 + 0.28 * thread), rain * (0.10 + 0.62 * curtain) * smoothstep(0.42, 0.02, rise) * (0.55 + 0.45 * smoothstep(-0.01, 0.02, dir.y)));
	}
	if (AT_CUBEMAP_PASS && dir.y < 0.0)
		c = mix(low, ground, smoothstep(0.0, -0.20, dir.y));
	COLOR = c;
}
