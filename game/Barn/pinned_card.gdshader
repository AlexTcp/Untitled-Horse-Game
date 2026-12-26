shader_type spatial;

// A training card on the wall. It hangs by one pin, so its lower edge stands a little off the boards. Its face comes from one
// large flat picture of all cards.

uniform sampler2D cards : source_color, filter_linear, repeat_disable;

// Its part of the picture: left, top, width and height, in shares.
instance uniform vec4 region = vec4(0.0, 0.0, 1.0, 1.0);
// How far the lower corners come forward, left and right, in metres.
instance uniform vec2 curl = vec2(0.02, 0.02);
// Less light for one that is out of the question at the moment.
instance uniform float dim = 1.0;

vec3 seen(vec2 uv) {
	vec2 a = dFdx(uv) * 0.25, b = dFdy(uv) * 0.25;
	return 0.25 * (texture(cards, uv + a + b * 0.5).rgb + texture(cards, uv - a - b * 0.5).rgb + texture(cards, uv + b - a * 0.5).rgb + texture(cards, uv - b + a * 0.5).rgb);
}

float off(vec2 uv) {
	float down = max(uv.y - 0.04, 0.0);
	return mix(curl.x, curl.y, uv.x) * down * down + 0.010 * sin(uv.x * PI) * down * (1.0 - 0.6 * down);
}

void vertex() {
	const float e = 0.02;
	float here = off(UV);
	// The mesh is one metre high and 0.66 wide.
	vec2 slope = vec2(off(UV + vec2(e, 0.0)) - here, here - off(UV + vec2(0.0, e))) / e / vec2(0.659, 1.0);
	VERTEX.z += here;
	NORMAL = normalize(vec3(-slope, 1.0));
}

void fragment() {
	ALBEDO = seen(region.xy + UV * region.zw) * dim;
	ROUGHNESS = 0.58;
	SPECULAR = 0.35;
}
