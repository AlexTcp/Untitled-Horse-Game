shader_type spatial;
render_mode cull_disabled;
// A flag on its pole, which stands at x = 0. Every one flies in its own time, but they share the wind.

uniform vec3 cloth : source_color = vec3(0.43, 0.12, 0.17);
uniform vec3 second : source_color = vec3(0.95, 0.91, 0.82);
uniform int pattern = 0;                 // 0 plain, 1 halved, 2 a band across
uniform float reach = 2.0;               // metres from the pole to the end

varying vec2 on_cloth;

void vertex() {
	float far = clamp(VERTEX.x / reach, 0.0, 1.0);
	float beat = TIME * 6.0 - VERTEX.x * 3.4 + dot(NODE_POSITION_WORLD, vec3(0.7, 0.0, 0.4));
	on_cloth = vec2(far, UV.y);
	VERTEX.z += far * 0.20 * sin(beat);
	VERTEX.y += far * 0.05 * sin(beat * 0.6) - far * far * 0.16;
	NORMAL = normalize(vec3(-far * 0.68 * cos(beat), 0.0, 1.0));
}

void fragment() {
	bool other = pattern == 1 && on_cloth.y > 0.5 || pattern == 2 && abs(on_cloth.y - 0.5) < 0.17;
	ALBEDO = other ? second : cloth;
	NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
	BACKLIGHT = ALBEDO * 0.45;
	ROUGHNESS = 0.9;
}
