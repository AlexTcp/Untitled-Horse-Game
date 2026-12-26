shader_type spatial;
render_mode cull_disabled;
// The umbrellas of those who stand in the rain. Each sways with the one who holds it: see crowd.gdshader.

uniform float clock;

const vec3 CLOTHS[9] = {
	vec3(0.045, 0.045, 0.050), vec3(0.055, 0.075, 0.140), vec3(0.330, 0.055, 0.075), vec3(0.060, 0.180, 0.100), vec3(0.740, 0.690, 0.560),
	vec3(0.045, 0.045, 0.050), vec3(0.620, 0.390, 0.080), vec3(0.160, 0.300, 0.420), vec3(0.420, 0.110, 0.060) };

varying vec3 tint;

float pick(float seed, float k) {
	return fract(sin(seed * 91.7 + k * 37.3) * 4375.5);
}

void vertex() {
	float seed = INSTANCE_CUSTOM.x;
	VERTEX.x += 0.035 * VERTEX.y * sin(clock * 0.9 + seed * 60.0);
	int panel = int(COLOR.r * 8.0 + 0.5);
	int cloth = int(pick(seed, 21.0) * 9.0);
	tint = CLOTHS[cloth];
	// Some have two colours, panel by panel.
	if (pick(seed, 22.0) < 0.35 && panel % 2 == 1)
		tint = cloth == 4 ? vec3(0.060, 0.180, 0.100) : vec3(0.740, 0.690, 0.560);
	if (COLOR.g < 0.5)
		tint = vec3(0.03);
}

void fragment() {
	if (!FRONT_FACING)
		NORMAL = -NORMAL;
	ALBEDO = tint * (FRONT_FACING ? 1.0 : 0.55);
	ROUGHNESS = 0.32;
	SPECULAR = 0.5;
	BACKLIGHT = tint * 0.5;
}
