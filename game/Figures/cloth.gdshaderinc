// Folds in thin cloth. Needs noise.gdshaderinc before it.

// A surface turned as if it stood out by `height` metres: the light falls on the folds, the outline stays.
vec3 creased(vec3 normal, vec3 place, float height) {
	vec3 across = dFdx(place);
	vec3 down = dFdy(place);
	vec3 one = cross(down, normal);
	vec3 two = cross(normal, across);
	float size = dot(across, one);
	return normalize(abs(size) * normal - sign(size) * (dFdx(height) * one + dFdy(height) * two));
}

// How loose silk lies: in folds round the arms, and slanting down the body. `uv` as for silk_body and silk_sleeve.
float silk_folds(vec2 uv, bool sleeve) {
	vec2 at = sleeve ? vec2(uv.x * 4.0, uv.y * 13.0 + 0.8 * sin(uv.x * TAU)) : vec2(uv.x * 15.0 + uv.y * 4.0, uv.y * 5.0);
	return noise(at) + 0.45 * noise(at * 2.1 + 7.0);
}
