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
