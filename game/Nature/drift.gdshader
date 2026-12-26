shader_type spatial;
render_mode cull_disabled, shadows_disabled, depth_draw_opaque;
// Petals, seeds or leaves that the wind carries, in a box that goes with the camera. Each keeps its place in the world
// while the box moves over it.

uniform vec3 colours[4] : source_color;
uniform float size = 0.03;                  // half its length, in metres
uniform float fall = 0.7;                   // metres a second

const vec3 BOX = vec3(38.0, 11.0, 38.0);

varying vec3 tint;

void vertex() {
	vec3 seed = CUSTOM0.xyz;
	vec3 sway = vec3(sin(TIME * (0.9 + seed.x) + seed.z * 40.0), 0.25 * sin(TIME * (1.3 + seed.y) + seed.x * 30.0), cos(TIME * (0.7 + seed.z) + seed.x * 50.0)) * 0.45;
	vec3 at = mod(seed * BOX + vec3(-1.0, -fall * (0.7 + 0.6 * seed.y), 0.45) * TIME + sway - CAMERA_POSITION_WORLD, BOX) - BOX * 0.5;
	float far = length(at);
	float a = TIME * (1.4 + 2.6 * seed.x) + seed.y * 30.0, b = TIME * (1.0 + 2.0 * seed.z) + seed.x * 20.0;
	vec3 long_ = normalize(vec3(cos(a), 0.6 * sin(a), sin(b)));
	vec3 wide = normalize(cross(long_, vec3(sin(b), 0.3 + 0.8 * cos(b), 0.5 * cos(a))));
	float s = size * (0.7 + 0.6 * seed.z) * smoothstep(19.0, 14.0, far) * smoothstep(1.4, 3.0, far);
	VERTEX = CAMERA_POSITION_WORLD + at + (long_ * (UV.y - 0.5) * 2.0 + wide * (UV.x - 0.5) * 1.3) * s;
	NORMAL = normalize(cross(wide, long_));
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(VERTEX, 1.0);
	tint = colours[int(fract(seed.x * 13.7) * 3.999)];
	VERTEX = (VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	NORMAL = (VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
}

void fragment() {
	// Pointed at both ends.
	vec2 at = UV * 2.0 - 1.0;
	if (abs(at.x) > 1.0 - at.y * at.y)
		discard;
	ALBEDO = tint;
	ROUGHNESS = 0.8;
	BACKLIGHT = tint * 0.6;
}
