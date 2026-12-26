float line(float at, float where, float wide, float soft) {
	return 1.0 - smoothstep(wide, wide + soft, abs(at - where));
}

float spot(vec2 at, vec2 where, vec2 wide, float soft) {
	return 1.0 - smoothstep(1.0 - soft, 1.0 + soft, length((at - where) / wide));
}

// A face, the same for everybody who has one: `h` is a place on the head at rest, x to its left, y up and z out of the face,
// from the middle of the skull.

// How far a cheek is pushed out by a smile.
float cheeks(vec3 h) {
	return 0.0042 * spot(vec2(abs(h.x), h.y), vec2(0.040, -0.030), vec2(0.022, 0.018), 0.8) * smoothstep(0.030, 0.060, h.z);
}

// What is painted on it. `age` brings lines, `joy` goes from an ordinary face to one that beams. `near` is 1 close to it.
vec3 face(vec3 h, vec3 skin, vec3 hair, vec3 eyes, vec3 lips, float age, float joy, float near, inout float dark, out float mouth) {
	vec3 c = skin;
	float front = smoothstep(0.045, 0.070, h.z);
	vec2 f = vec2(abs(h.x), h.y);
	// Warm cheeks, nose and ears; the sockets and the underside of the jaw lie deeper.
	c = mix(c, c * vec3(1.06, 0.74, 0.66), front * (0.55 + 0.25 * joy) * spot(f, vec2(0.040, -0.026 + 0.004 * joy), vec2(0.026, 0.020), 0.7));
	c = mix(c, c * vec3(1.05, 0.72, 0.64), 0.50 * spot(f, vec2(0.0, -0.020), vec2(0.016, 0.016), 0.6) * smoothstep(0.095, 0.108, h.z));
	c = mix(c, c * vec3(1.02, 0.70, 0.62), 0.40 * smoothstep(0.076, 0.082, f.x));
	c *= 1.0 - 0.30 * front * spot(f, vec2(0.031, 0.006), vec2(0.024, 0.015), 0.6);
	dark *= mix(1.0, 0.62, smoothstep(-0.080, -0.125, h.y) * smoothstep(0.105, 0.030, h.z));
	// Eyes under a dark lid. A smile narrows them.
	vec2 e = f - vec2(0.0312, 0.0030 + 0.0008 * joy);
	float open = (0.0062 - 0.004 * age * 0.4) * (1.0 - 0.24 * joy);
	float ball = (1.0 - smoothstep(0.85, 1.10, length(e / vec2(0.0140, open)))) * front;
	c = mix(c, vec3(0.64, 0.61, 0.57), ball * 0.92);
	// Both look the same way.
	vec2 iris = vec2(h.x - sign(h.x) * 0.0312, h.y - 0.0034 - 0.0006 * joy);
	c = mix(c, eyes * 0.75, ball * (1.0 - smoothstep(0.0052, 0.0064, length(iris))));
	c = mix(c, vec3(0.015), ball * (1.0 - smoothstep(0.0024, 0.0034, length(iris))));
	c = mix(c, vec3(0.95), ball * (1.0 - smoothstep(0.0008, 0.0016, length(iris - vec2(0.0018, 0.0022)))) * near);
	float lid = line(e.y, open * (1.0 - 1.0 * (e.x / 0.0155) * (e.x / 0.0155)) + 0.0006, 0.0010, 0.0014) * step(abs(e.x), 0.0160);
	c = mix(c, hair * 0.25 + skin * 0.10, lid * front * 0.90);
	// Brows, and with the years lines and grey.
	float arch = 0.0215 + 0.0018 * joy - 9.0 * (f.x - 0.030) * (f.x - 0.030);
	float brow = line(f.y, arch, mix(0.0026, 0.0012, smoothstep(0.030, 0.050, f.x)), 0.0022) * smoothstep(0.010, 0.015, f.x) * smoothstep(0.052, 0.046, f.x);
	c = mix(c, hair * 0.62, brow * front * 0.85);
	float lines = line(f.y, 0.047 + 0.002 * cos(f.x * 90.0), 0.0004, 0.0016) + line(f.y, 0.058 + 0.002 * cos(f.x * 80.0), 0.0004, 0.0016);
	c *= 1.0 - 0.32 * age * near * front * clamp(lines, 0.0, 1.0);
	// From the nose round the corners of the mouth, and out from the eyes when they laugh.
	float fold = line(f.y, -0.030 - (f.x - 0.020 - 0.004 * joy) * 1.15, 0.0005, 0.0022) * step(0.018, f.x) * step(f.x, 0.034 + 0.004 * joy);
	float crow = (line(e.y, 0.0010 + (e.x - 0.017) * 0.45, 0.0003, 0.0011) + line(e.y, -0.0022 - (e.x - 0.017) * 0.15, 0.0003, 0.0011)) * smoothstep(0.0165, 0.0185, e.x) * smoothstep(0.0290, 0.0230, e.x);
	c *= 1.0 - near * front * clamp((0.32 * age + 0.20 * joy) * fold + (0.10 + 0.25 * age) * joy * crow, 0.0, 0.6);
	// The mouth: the parting darker than the lips. Laughing it opens, and there are teeth.
	float wide = 0.0245 + 0.0060 * joy;
	float smile = f.y + 0.0620 + 0.0022 * joy - (5.0 + 5.5 * joy) * f.x * f.x;
	mouth = (1.0 - smoothstep(0.80, 1.15, length(vec2(f.x / wide, smile / (0.0072 + 0.0022 * joy))))) * front;
	c = mix(c, lips, mouth * 0.85);
	float gap = 0.0040 * joy * max(0.0, 1.0 - pow(f.x / (wide * 0.92), 2.0));
	float parted = (1.0 - smoothstep(0.0005 + gap, 0.0016 + gap, abs(smile - 0.0004))) * step(f.x, wide * 0.96) * front;
	c = mix(c, lips * 0.32, parted * 0.9);
	c = mix(c, vec3(0.80, 0.76, 0.68), parted * smoothstep(0.0006, 0.0016, gap) * smoothstep(-0.55 * gap - 0.0006, -0.55 * gap + 0.0004, smile) * smoothstep(gap + 0.0006, gap - 0.0004, smile));
	return c;
}
