shader_type spatial;
render_mode cull_disabled, shadows_disabled;
// Paper shot out of cannons beside the wire when the winner gets there. Every piece flies by a formula of the time since
// the shot: thrown up, soon slowed by the air, then sinking and tumbling until it lies on the ground.

uniform float after;                 // seconds since the shot, below 0 before it
uniform vec3 colours[5] : source_color;

varying flat vec3 tint;

float pick(float seed, float k) {
	return fract(sin(seed * 91.7 + k * 37.3) * 4375.5);
}

void vertex() {
	float seed = INSTANCE_CUSTOM.x, side = INSTANCE_CUSTOM.y;
	float t = after - INSTANCE_CUSTOM.z - 0.10 * pick(seed, 1.0);
	tint = colours[int(pick(seed, 2.0) * 4.999)];
	if (t <= 0.0) {
		VERTEX = vec3(0.0, -50.0, 0.0);
	} else {
		float speed = mix(11.0, 23.0, pick(seed, 3.0));
		vec3 way = normalize(vec3((pick(seed, 4.0) - 0.5) * 0.75, 1.0, side * mix(0.05, 0.62, pick(seed, 5.0))));
		const float DRAG = 1.15;
		float slowed = (1.0 - exp(-DRAG * t)) / DRAG;
		float sink = mix(0.9, 1.7, pick(seed, 6.0));
		vec3 p = way * speed * slowed;
		p.y += 0.9 - sink * (t - slowed);
		float free = smoothstep(0.5, 2.0, t);
		p.xz += free * vec2(0.55 * t + 0.35 * sin(t * mix(1.4, 3.0, pick(seed, 7.0)) + seed * 40.0), 0.30 * sin(t * mix(1.2, 2.6, pick(seed, 8.0)) + seed * 70.0));
		float down = step(p.y, 0.03);
		p.y = max(p.y, 0.03);
		// It tumbles about an axis of its own while it falls, and lies flat in the end.
		vec3 axis = normalize(vec3(pick(seed, 9.0) - 0.5, 0.4 * (pick(seed, 10.0) - 0.5), pick(seed, 11.0) - 0.5));
		float a = (1.0 - down) * (t * mix(4.0, 11.0, pick(seed, 12.0)) + seed * 20.0);
		vec3 v = VERTEX, n = vec3(0.0, 1.0, 0.0);
		VERTEX = v * cos(a) + cross(axis, v) * sin(a) + axis * dot(axis, v) * (1.0 - cos(a)) + p;
		NORMAL = n * cos(a) + cross(axis, n) * sin(a) + axis * dot(axis, n) * (1.0 - cos(a));
	}
}

void fragment() {
	ALBEDO = tint;
	NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
	BACKLIGHT = tint * 0.6;
	ROUGHNESS = 0.55;
}
