// Random values for the cells of a grid, and smooth noise made of them. Whole-number arithmetic: with products of
// fractions the compiler may round one corner two ways in two cells, and the picture tears along the line between them.

float hash(vec2 cell) {
	uvec2 q = uvec2(ivec2(floor(cell))) * uvec2(1597334673u, 3812015801u);
	return float((q.x ^ q.y) * 1597334673u) * 2.3283064e-10;
}

float noise(vec2 p) {
	vec2 i = floor(p), f = p - i;
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

// How much of a place thrown mud covers: splashes, drops and fine spray over a thin film, more of each as `amount` goes
// from 0 to 1. `at` is in metres.
float spattered(vec2 at, float amount) {
	if (amount <= 0.0)
		return 0.0;
	float splashes = smoothstep(0.10, -0.06, 0.65 * noise(at * 15.0 + 3.0) + 0.35 * noise(at * 63.0) - amount * 0.50);
	float drops = smoothstep(0.05, -0.05, noise(at * 71.0 + 21.0) - amount * 0.40);
	float spray = smoothstep(0.08, -0.08, noise(at * 150.0 + 40.0) - amount * 0.50);
	return clamp(0.60 * smoothstep(0.05, 1.0, amount) + 0.60 * splashes + 0.55 * drops + 0.45 * spray, 0.0, 0.95);
}
