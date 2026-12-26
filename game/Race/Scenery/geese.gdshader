shader_type spatial;
render_mode cull_disabled;
// One goose. INSTANCE_CUSTOM: how far the wings are open, the beat from 0 to 1, and a number of its own.

varying vec3 tint;

void vertex() {
	float open = INSTANCE_CUSTOM.x;
	float out_ = abs(VERTEX.x);
	if (COLOR.g > 0.5) {
		// The wing turns about its root, and its outer half lags a little behind.
		float turn = INSTANCE_CUSTOM.y * TAU;
		float inner = 0.62 * sin(turn) + 0.10;
		float outer = 0.62 * sin(turn - 0.9) + 0.10;
		float side = sign(VERTEX.x);
		float a = min(out_, 0.42) - 0.06, b = max(0.0, out_ - 0.42);
		vec3 spread = vec3(side * (0.06 + a * cos(inner) + b * cos(outer)), VERTEX.y + a * sin(inner) + b * sin(outer), VERTEX.z);
		// Folded: laid back along the flank.
		vec3 folded = vec3(side * (0.105 + 0.02 * out_), 0.155 - 0.05 * abs(VERTEX.z), 0.10 - out_ * 0.42 + VERTEX.z * 0.35);
		VERTEX = mix(folded, spread, open);
		NORMAL = normalize(vec3(-side * sin(inner) * open, 1.0, 0.0) + vec3(side * (1.0 - open), 0.0, 0.0));
	} else if (VERTEX.z > 0.18) {
		// In the air the neck goes out straight.
		float along = clamp((VERTEX.y - 0.13) / 0.32, 0.0, 1.0);
		VERTEX = mix(VERTEX, vec3(VERTEX.x, 0.14 + 0.05 * along + (VERTEX.y - 0.13 - 0.32 * along) * 0.6, VERTEX.z + 0.30 * along), open);
	}
	float grey = step(0.70, fract(INSTANCE_CUSTOM.z * 7.3));
	tint = COLOR.r > 0.75 ? vec3(0.75, 0.30, 0.08) : COLOR.r > 0.25 ? vec3(0.05, 0.05, 0.06) : mix(vec3(0.82, 0.82, 0.79), vec3(0.42, 0.38, 0.33), grey);
}

void fragment() {
	ALBEDO = tint;
	ROUGHNESS = 0.85;
	SPECULAR = 0.2;
}
