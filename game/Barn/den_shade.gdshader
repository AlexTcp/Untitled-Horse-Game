shader_type spatial;

// The silk of a lampshade with its lamp on: brightest where the bulb is, darker to the edges and where the ribs run.

uniform vec3 silk : source_color = vec3(1.0, 0.74, 0.42);
uniform float energy = 1.0;
uniform float bulb = 1.43; // its height in the model, in metres

varying vec3 at;

void vertex() {
	at = VERTEX;
}

void fragment() {
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float near = exp(-pow((at.y - bulb) / 0.105, 2.0));
	float rib = smoothstep(0.030, 0.0, abs(fract(atan(at.z, at.x) / TAU * 10.0) - 0.5));
	ALBEDO = silk * 0.55;
	EMISSION = silk * silk * energy * (0.40 + 1.15 * near * facing * facing) * (1.0 - 0.28 * rib);
	ROUGHNESS = 0.9;
}
