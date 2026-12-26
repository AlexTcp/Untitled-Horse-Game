shader_type spatial;
// A balloon on a string, tugging in the breeze. COLOR.r is 1 on the balloon, 0 on the string.

uniform float clock;

const vec3 COLOURS[6] = { vec3(0.62, 0.04, 0.05), vec3(0.85, 0.52, 0.06), vec3(0.06, 0.22, 0.46), vec3(0.88, 0.84, 0.74), vec3(0.10, 0.34, 0.16), vec3(0.72, 0.22, 0.34) };

varying vec3 tint;

void vertex() {
	float seed = INSTANCE_CUSTOM.x * 40.0;
	float up = VERTEX.y;
	VERTEX.x += up * up * (0.10 + 0.07 * sin(clock * 1.1 + seed)) ;
	VERTEX.z += up * up * 0.06 * sin(clock * 0.83 + seed * 1.7);
	tint = COLOR.r > 0.5 ? COLOURS[int(INSTANCE_CUSTOM.y * 5.99)] : vec3(0.5);
}

void fragment() {
	ALBEDO = tint;
	ROUGHNESS = 0.18;
	SPECULAR = 0.6;
	BACKLIGHT = tint * 0.35;
}
