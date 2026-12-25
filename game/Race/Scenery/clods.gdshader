shader_type spatial;
render_mode specular_disabled, shadows_disabled;
// What a hoof throws up as it leaves the ground: a handful of clods, or drops when it is wet. One instance is one step.
// Its numbers say how long ago that was, and the flight follows from it, so a pause holds every clod in the air.
// COLOR has three random numbers for each piece.

uniform vec3 light_bit : source_color = vec3(0.50, 0.37, 0.25);
uniform vec3 dark_bit : source_color = vec3(0.33, 0.23, 0.15);
uniform float size = 1.0;

varying float tone;

void vertex() {
	float age = INSTANCE_CUSTOM.x, force = INSTANCE_CUSTOM.y;
	vec3 r = fract(COLOR.rgb * 7.31 + INSTANCE_CUSTOM.z * vec3(3.7, 5.9, 9.1));
	vec3 speed = vec3((r.x - 0.5) * 2.0, 0.7 + 2.3 * r.y, -0.4 - 2.6 * r.z) * force;
	vec3 at = speed * age + vec3(0.0, 0.05 - 4.9 * age * age, 0.0);
	float spin = age * (9.0 + 14.0 * r.x);
	vec3 v = VERTEX * (0.35 + 0.95 * r.y * r.y) * size;
	v.yz = mat2(vec2(cos(spin), sin(spin)), vec2(-sin(spin), cos(spin))) * v.yz;
	VERTEX = at + v * step(0.0, at.y) * step(0.0, age);
	tone = r.z;
}

void fragment() {
	ALBEDO = mix(dark_bit, light_bit, tone);
	ROUGHNESS = 0.95;
}
