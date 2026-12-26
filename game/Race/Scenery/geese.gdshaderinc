// How a goose moves its wings and its neck.

// `wing`: 1 on a wing. `own`: how far the wings are open, and the beat from 0 to 1.
void fly(inout vec3 at, inout vec3 normal, float wing, vec2 own) {
	float open = own.x;
	float out_ = abs(at.x);
	if (wing > 0.5) {
		// The wing turns about its root, and its outer half lags a little behind.
		float turn = own.y * TAU;
		float inner = 0.62 * sin(turn) + 0.10;
		float outer = 0.62 * sin(turn - 0.9) + 0.10;
		float side = sign(at.x);
		float a = min(out_, 0.42) - 0.06, b = max(0.0, out_ - 0.42);
		vec3 spread = vec3(side * (0.06 + a * cos(inner) + b * cos(outer)), at.y + a * sin(inner) + b * sin(outer), at.z);
		// Folded: laid back along the flank.
		vec3 folded = vec3(side * (0.105 + 0.02 * out_), 0.155 - 0.05 * abs(at.z), 0.10 - out_ * 0.42 + at.z * 0.35);
		at = mix(folded, spread, open);
		normal = normalize(vec3(-side * sin(inner) * open, 1.0, 0.0) + vec3(side * (1.0 - open), 0.0, 0.0));
	} else if (at.z > 0.18) {
		// In the air the neck goes out straight.
		float along = clamp((at.y - 0.13) / 0.32, 0.0, 1.0);
		at = mix(at, vec3(at.x, 0.14 + 0.05 * along + (at.y - 0.13 - 0.32 * along) * 0.6, at.z + 0.30 * along), open);
	}
}
