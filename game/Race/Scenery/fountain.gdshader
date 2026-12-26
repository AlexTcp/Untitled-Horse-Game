// Water of the fountain in the paddock: single drops on their way up and down again. INSTANCE_CUSTOM: when it starts,
// where round the bowl, how far off the usual way, and which fall it belongs to (0 the jet on top, 1 over the edge of the
// large bowl, 2 over the edge of the small one).
shader_type spatial;
render_mode blend_mix, cull_disabled, shadows_disabled, specular_schlick_ggx;

uniform float clock;
uniform vec4 water : source_color = vec4(0.90, 0.95, 0.97, 0.62);

void vertex() {
	float turn = INSTANCE_CUSTOM.y * TAU;
	float off = INSTANCE_CUSTOM.z;
	float fall = INSTANCE_CUSTOM.w;
	// Where it starts, how fast it leaves, up and out, and how long it flies until it is back in the water.
	float high = fall < 0.5 ? 2.55 : fall < 1.5 ? 1.53 : 2.12;
	float reach = fall < 0.5 ? 0.02 : fall < 1.5 ? 0.88 : 0.46;
	float up = fall < 0.5 ? mix(1.9, 2.5, off) : 0.15;
	float out_ = fall < 0.5 ? mix(0.10, 0.34, off) : mix(0.22, 0.34, off);
	float low = fall < 0.5 ? 1.53 : fall < 1.5 ? 0.47 : 1.53;
	float flies = (up + sqrt(up * up + 2.0 * 9.81 * (high - low))) / 9.81;
	float t = fract(clock / flies + INSTANCE_CUSTOM.x) * flies;
	if (fall > 0.5) {
		// Water leaves a bowl in strings, not everywhere.
		turn = (floor(INSTANCE_CUSTOM.y * 16.0) + 0.5 + (off - 0.5) * 0.35) / 16.0 * TAU;
	}
	vec3 at = vec3(cos(turn) * (reach + out_ * t), high + up * t - 4.905 * t * t, sin(turn) * (reach + out_ * t));
	float speed = abs(up - 9.81 * t);
	// A drop is drawn out along its way.
	vec3 side = normalize(INV_VIEW_MATRIX[0].xyz);
	VERTEX = at + side * VERTEX.x * 0.022 + vec3(0.0, 1.0, 0.0) * VERTEX.y * (0.035 + speed * 0.022);
	NORMAL = normalize(INV_VIEW_MATRIX[2].xyz + vec3(0.0, 0.6, 0.0));
}

void fragment() {
	vec2 q = UV * 2.0 - 1.0;
	ALBEDO = water.rgb;
	ROUGHNESS = 0.25;
	ALPHA = water.a * smoothstep(1.0, 0.35, length(q));
}
