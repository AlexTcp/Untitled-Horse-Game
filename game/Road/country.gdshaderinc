// What the map and everything that stands on it have in common: how far the next season has come, and the shadows of the clouds.

uniform float front = -1.0; // where the season turns: 0 as the vans leave, 1 as they arrive, more for the far corners
uniform float clouds = 1.0;

// In whole numbers: with fractions two neighbours can round the same corner differently, and a seam runs through the country.
float hash(vec2 p) {
	uvec2 q = uvec2(ivec2(p) + 32768);
	uint n = q.x * 374761393u + q.y * 668265263u;
	n = (n ^ (n >> 13u)) * 1274126177u;
	return float((n ^ (n >> 16u)) & 65535u) / 65535.0;
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

// Above 0 where the next season has come: the paint runs into the old one with a ragged edge.
float come(vec2 at, float turns) {
	return front - turns + (noise(at * 1.7) - 0.5) * 0.10 + (noise(at * 7.0) - 0.5) * 0.035;
}

// Soft shadows that drift over the country.
float overcast(vec2 at) {
	vec2 p = at * 0.17 - vec2(TIME * 0.045, TIME * 0.012);
	float thick = noise(p) * 0.62 + noise(p * 2.3 + 7.0) * 0.28 + noise(p * 5.1 + 3.0) * 0.10;
	return 1.0 - clouds * 0.34 * smoothstep(0.52, 0.72, thick);
}
