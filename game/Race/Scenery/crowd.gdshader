shader_type spatial;
// The people who came to see it. Every one is the same small figure: its clothes, its hat and its temper come from the
// numbers it was put down with. COLOR.r says which part of the body a point belongs to, .g which arm.

uniform float clock;                // seconds of the race, so that a pause stops them too
uniform float mood;                 // 0 bored to 1 on their feet and shouting
uniform float evening;              // 1 for dark clothes with long sleeves

const float SHOULDER = 1.36;
const float NECK = 1.44;

const vec3 CLOTHES[14] = {
	vec3(0.86, 0.80, 0.68), vec3(0.80, 0.82, 0.82), vec3(0.45, 0.12, 0.13), vec3(0.10, 0.17, 0.32), vec3(0.16, 0.30, 0.20),
	vec3(0.72, 0.50, 0.16), vec3(0.42, 0.56, 0.68), vec3(0.66, 0.30, 0.24), vec3(0.36, 0.25, 0.17), vec3(0.78, 0.60, 0.58),
	vec3(0.24, 0.25, 0.28), vec3(0.58, 0.60, 0.42), vec3(0.88, 0.86, 0.78), vec3(0.30, 0.20, 0.34) };
const vec3 SKINS[5] = { vec3(0.76, 0.55, 0.43), vec3(0.64, 0.42, 0.30), vec3(0.45, 0.28, 0.19), vec3(0.28, 0.17, 0.11), vec3(0.80, 0.60, 0.50) };
const vec3 HATS[6] = { vec3(0.78, 0.68, 0.48), vec3(0.84, 0.80, 0.70), vec3(0.20, 0.15, 0.11), vec3(0.45, 0.12, 0.14), vec3(0.14, 0.18, 0.28), vec3(0.42, 0.38, 0.32) };
const vec3 HAIR[4] = { vec3(0.07, 0.05, 0.04), vec3(0.20, 0.12, 0.07), vec3(0.42, 0.30, 0.16), vec3(0.50, 0.48, 0.45) };

varying vec3 tint;
varying vec3 at;                    // where a point is on the figure standing still
varying flat int piece;
varying flat vec3 hair;

float pick(float seed, float k) {
	return fract(sin(seed * 91.7 + k * 37.3) * 4375.5);
}

void vertex() {
	int part = int(COLOR.r * 7.0 + 0.5);                 // 0 legs, 1 body, 2 head, 3 hair or crown of the hat, 4 brim, 5 arm, 6 skirt, 7 hand
	float seed = INSTANCE_CUSTOM.x;
	at = VERTEX;
	piece = part;
	hair = pow(HAIR[int(pick(seed, 6.0) * 4.0)], vec3(2.2));
	float stands = min(INSTANCE_CUSTOM.y, 1.0);           // 1 for those along the rail
	bool small = INSTANCE_CUSTOM.y > 1.5;                 // a child: the head large against the body
	float patience = INSTANCE_CUSTOM.z;
	float up = max(stands, smoothstep(patience, patience + 0.10, mood));
	float wild = smoothstep(patience + 0.06, patience + 0.40, mood);
	bool hat = pick(seed, 1.0) < (small ? 0.3 : 0.5);
	bool dress = pick(seed, 10.0) < 0.36;
	bool bare = pick(seed, 11.0) < 0.45 && evening < 0.5; // short sleeves

	vec3 skin = SKINS[int(pick(seed, 4.0) * 5.0)];
	tint = CLOTHES[int(pick(seed, 2.0) * 14.0)];
	if (part == 0)
		tint = dress ? skin : mix(vec3(0.20, 0.21, 0.26), CLOTHES[int(pick(seed, 3.0) * 14.0)] * 0.7, 0.45);
	else if (part == 2 || part == 7 || part == 5 && bare && VERTEX.y < 1.16)
		tint = skin;
	else if (part == 3 || part == 4)
		tint = hat ? HATS[int(pick(seed, 5.0) * 6.0)] : HAIR[int(pick(seed, 6.0) * 4.0)];
	if (part == 4 && !hat || part == 6 && !dress)
		VERTEX = vec3(0.0, 1.2, 0.0);
	if (part == 0 || part == 1 || part == 6 || part == 5 && !bare)
		tint = mix(tint, mix(vec3(dot(tint, vec3(0.33))), tint, 0.6) * vec3(0.50, 0.47, 0.47), evening);
	tint = pow(tint, vec3(2.2));                          // the palettes are written as they look

	float beat = clock * (6.5 + 2.5 * pick(seed, 7.0)) + seed * 40.0;
	if (part == 5 || part == 7) {
		// Arms: some clap, some wave a programme overhead, some only look on.
		float side = COLOR.g * 2.0 - 1.0;
		float kind = pick(seed, 8.0);
		float lift = kind < 0.45 ? 2.75 + 0.22 * sin(beat + side) : kind < 0.8 ? 1.35 + 0.25 * sin(beat * 1.6) : 0.5;
		float a = 0.18 + wild * lift + (1.0 - up) * 0.75;
		if (INSTANCE_CUSTOM.w > 0.5 && side > 0.0)
			a = 0.98;                                      // this hand holds the umbrella
		vec3 v = VERTEX - vec3(side * 0.2, SHOULDER, 0.0);
		v.yz = vec2(v.y * cos(a) - v.z * sin(a) * -1.0, v.z * cos(a) - v.y * sin(a));
		VERTEX = v + vec3(side * 0.2, SHOULDER, 0.0);
		NORMAL.yz = vec2(NORMAL.y * cos(a) + NORMAL.z * sin(a), NORMAL.z * cos(a) - NORMAL.y * sin(a));
	}
	if (small && part >= 2 && part <= 4)
		VERTEX = vec3(VERTEX.x * 1.42, NECK + (VERTEX.y - NECK) * 1.36, VERTEX.z * 1.42);
	// Sitting takes the length out of the legs. The rest comes down with them.
	float tall = mix(0.70, 1.0, up);
	VERTEX.y = part < 2 || part == 6 ? VERTEX.y * tall : VERTEX.y - NECK * (1.0 - tall);
	VERTEX.y += wild * step(pick(seed, 9.0), small ? 0.9 : 0.6) * (small ? 0.20 : 0.09) * abs(sin(beat * 0.5));
	VERTEX.x += 0.035 * VERTEX.y * sin(clock * 0.9 + seed * 60.0);
}

void fragment() {
	vec3 c = tint;
	if (piece == 2 && at.z > 0.03 && at.y > 1.50) {
		// A face, as far as one can see it.
		float near = 1.0 - smoothstep(0.006, 0.016, fwidth(at.y));
		vec2 f = vec2(abs(at.x), at.y);
		float eye = 1.0 - smoothstep(0.8, 1.3, length((f - vec2(0.030, 1.618)) / vec2(0.0095, 0.0062)));
		float brow = (1.0 - smoothstep(0.0022, 0.0045, abs(f.y - 1.638 + 5.0 * (f.x - 0.030) * (f.x - 0.030)))) * step(0.012, f.x) * step(f.x, 0.049);
		float mouth = (1.0 - smoothstep(0.0025, 0.0055, abs(f.y - 1.553 - 5.0 * f.x * f.x))) * step(f.x, 0.022);
		c = mix(c, c * vec3(1.05, 0.72, 0.64), 0.4 * (1.0 - smoothstep(0.5, 1.3, length((f - vec2(0.040, 1.580)) / vec2(0.024, 0.020)))));
		c = mix(c, vec3(0.018, 0.014, 0.012), eye * near * 0.9);
		c = mix(c, hair, brow * near * 0.75);
		c = mix(c, c * vec3(0.55, 0.28, 0.26), mouth * near);
		c *= 1.0 - 0.18 * (1.0 - smoothstep(0.4, 1.4, length((f - vec2(0.0, 1.578)) / vec2(0.011, 0.012)))) * near;
	}
	ALBEDO = c;
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
}
