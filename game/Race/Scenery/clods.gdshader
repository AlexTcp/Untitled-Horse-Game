shader_type spatial;
render_mode shadows_disabled;
// What a hoof throws up as it leaves the ground: a handful of clods, or sods on turf. One instance is one step. Its
// numbers say when that was, and the flight follows from it: up, back, down, a short roll, and there it lies.
// COLOR has three random numbers for each piece.

uniform float now = 0.0;
uniform vec3 light : source_color;          // the earth, sunlit and in its shade
uniform vec3 dark : source_color;
uniform float sods = 0.0;                   // share of the pieces with grass on one side
uniform float size = 1.0;
uniform float wet = 0.0;

varying vec3 colour;

void vertex() {
	float age = now - INSTANCE_CUSTOM.x, force = INSTANCE_CUSTOM.y;
	vec3 r = fract(COLOR.rgb * 7.31 + INSTANCE_CUSTOM.z * vec3(3.7, 5.9, 9.1));
	vec3 speed = vec3((r.x - 0.5) * 2.4, 0.7 + 1.6 * r.y + 2.4 * r.y * r.y * r.x, -0.6 - 3.4 * r.z) * force;
	float own = (0.34 + 1.25 * r.x * r.x * r.z) * size * (0.6 + 0.4 * force);
	float lands = (speed.y + sqrt(speed.y * speed.y + 0.6)) / 9.81;
	float flying = min(age, lands), after = max(age - lands, 0.0);
	vec3 at = vec3(0.0, 0.03, 0.0) + speed * flying - vec3(0.0, 4.905 * flying * flying, 0.0);
	at.xz += speed.xz * 0.10 * (1.0 - exp(-after * 8.0));
	at.y = max(at.y, 0.008 * own);
	float turned = flying * (9.0 + 14.0 * r.y) + 1.4 * (1.0 - exp(-after * 8.0));
	mat2 spin = mat2(vec2(cos(turned), sin(turned)), vec2(-sin(turned), cos(turned)));
	vec3 n = NORMAL;
	bool sod = r.y < sods;
	vec3 v = VERTEX * own * (sod ? vec3(1.7, 0.9, 1.7) : vec3(1.0));
	float grown = step(0.15, n.y);
	v.yz = spin * v.yz;
	n.yz = spin * n.yz;
	VERTEX = at + v * step(0.0, age) * step(0.02, force);
	NORMAL = n;
	colour = mix(dark, light, clamp(0.15 + 0.75 * r.z + 0.25 * n.y, 0.0, 1.0));
	if (sod)
		colour = mix(colour * 0.8, vec3(0.14, 0.25, 0.055) * (0.7 + 0.6 * r.x), grown);
	colour *= mix(1.0, 0.48, smoothstep(0.25, 0.7, wet)) * (0.72 + 0.28 * n.y);
}

void fragment() {
	ALBEDO = colour;
	ROUGHNESS = mix(0.95, 0.35, wet);
	SPECULAR = mix(0.15, 0.5, wet);
}
