shader_type canvas_item;
// The letters of the title stand in the same light as the track: cold before the sun is up, and then it catches them from
// the side it comes from.

uniform float risen = 1.0;              // 0 before the sun, 1 in full light
uniform float wide = 640.0;             // how far the letters reach

varying float toward;

void vertex() {
	toward = VERTEX.x / wide;
}

void fragment() {
	vec3 cold = vec3(0.80, 0.82, 0.92);
	vec3 warm = mix(vec3(1.0, 0.80, 0.56), vec3(0.98, 0.94, 0.85), smoothstep(0.35, 1.0, risen));
	float from = 1.0 - 1.7 * risen;
	// Their shadow stays dark.
	COLOR.rgb *= mix(cold, warm, smoothstep(from - 0.25, from + 0.35, toward));
}
