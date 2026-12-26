shader_type spatial;
render_mode cull_disabled;
// Washing on a line: pegged at its upper edge, and the wind gets under it. Every piece has its colour in INSTANCE_CUSTOM.

varying vec3 cloth;

void vertex() {
	float hang = UV.y * UV.y;
	float beat = TIME * 2.1 + dot(MODEL_MATRIX[3].xz, vec2(1.3, 0.9));
	VERTEX.z += hang * (0.14 + 0.13 * sin(beat) + 0.06 * sin(beat * 2.3 + VERTEX.x * 3.0));
	cloth = INSTANCE_CUSTOM.rgb;
}

void fragment() {
	ALBEDO = cloth;
	NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
	BACKLIGHT = cloth * 0.45;
	ROUGHNESS = 0.9;
}
