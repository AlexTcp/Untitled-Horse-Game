shader_type spatial;
// The ground round the barn: raked dirt with fine lines along the shedrow, or grass.

uniform vec3 light : source_color;
uniform vec3 dark : source_color;
uniform bool raked = false;
varying vec3 world;

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = world.xz;
	float mixed;
	if (raked) {
		float s = p.y + 0.06 * noise(vec2(p.x * 0.35, p.y * 0.8));
		float fine = 1.0 - smoothstep(0.25, 0.9, fwidth(s) / 0.13);
		float tines = 0.5 + 0.5 * sin(s * TAU / 0.13);
		mixed = 0.32 + 0.30 * tines * fine + 0.15 * (1.0 - fine) + 0.42 * (noise(vec2(p.x * 0.05, p.y * 0.45)) - 0.5) + 0.20 * noise(p * vec2(5.0, 11.0)) * fine;
	} else {
		mixed = 0.35 + 0.35 * noise(p * 0.21) + 0.3 * noise(p * 1.9);
	}
	ALBEDO = mix(dark, light, mixed) * (0.93 + 0.14 * noise(p * 0.35));
	ROUGHNESS = 1.0;
	SPECULAR = 0.1;
}
