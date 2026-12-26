shader_type spatial;
render_mode unshaded, fog_disabled, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled;
// Laid over a picture it cuts what stands there in lines, as portraits were engraved in copper: the lines run round the
// form, swell where it is dark and cross each other where it is darker still. White is ink and black is paper.

uniform sampler2D plate : hint_screen_texture, filter_linear, repeat_disable;
uniform sampler2D depths : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D faces : hint_normal_roughness_texture, filter_nearest, repeat_disable;

uniform float pitch = 0.0185;             // metres from one line to the next
uniform vec2 levels = vec2(0.10, 0.62);   // the light that is all ink, and the light that is paper

const float FAR = -900.0;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

// Where the surface is as the camera sees it, or far behind everything.
vec3 place(vec2 uv, mat4 back) {
	float d = textureLod(depths, uv, 0.0).r;
	vec4 at = back * vec4(uv * 2.0 - 1.0, max(d, 1e-6), 1.0);
	return d <= 0.0 ? vec3(uv * 2.0 - 1.0, FAR) : at.xyz / at.w;
}

float lit(vec2 uv) {
	vec3 c = textureLod(plate, uv, 0.0).rgb;
	return pow(max(dot(c, vec3(0.30, 0.55, 0.15)), 0.0), 1.0 / 2.2);
}

// One family of lines: how much ink there is where so much of the paper is to be covered.
float cut(float at, float dark) {
	float soft = min(fwidth(at), 0.3) * 0.75;
	float width = dark * 0.5;
	return smoothstep(width + soft, width - soft, abs(fract(at) - 0.5)) * smoothstep(0.03, 0.12, dark);
}

void fragment() {
	vec2 px = 1.0 / VIEWPORT_SIZE;
	vec3 at = place(SCREEN_UV, INV_PROJECTION_MATRIX);
	vec3 face = textureLod(faces, SCREEN_UV, 0.0).xyz * 2.0 - 1.0;
	bool here = at.z > FAR * 0.5;
	// What surrounds this point: edges get a line, and next to one the ground stays free.
	float edge = 0.0, crease = 0.0, near = 0.0;
	for (int k = 0; k < 8; k++) {
		vec2 way = vec2(cos(float(k) * 0.7854), sin(float(k) * 0.7854));
		vec3 other = place(SCREEN_UV + way * 1.6 * px, INV_PROJECTION_MATRIX);
		edge = max(edge, here ? smoothstep(0.02, 0.06, at.z - other.z) : 0.0);
		crease = max(crease, here && other.z > FAR * 0.5 ? 1.0 - dot(face, textureLod(faces, SCREEN_UV + way * 1.6 * px, 0.0).xyz * 2.0 - 1.0) : 0.0);
		for (int far = 1; far <= 3; far++)
			near = max(near, place(SCREEN_UV + way * float(far) * 4.0 * px, INV_PROJECTION_MATRIX).z > FAR * 0.5 ? 1.0 - 0.22 * float(far) : 0.0);
	}
	float ink;
	if (here) {
		// Lines cannot show what is finer than they are: the light is taken over some breadth, but the eye keeps its own.
		float mean = 0.0;
		for (int j = -1; j <= 1; j++)
			for (int i = -1; i <= 1; i++)
				mean += lit(SCREEN_UV + vec2(float(i), float(j)) * 2.6 * px) / 9.0;
		float own = lit(SCREEN_UV);
		float seen = mix(mean, own, 0.45);
		float dark = 1.0 - smoothstep(levels.x, levels.y, seen);
		ink = cut(dot(at, normalize(vec3(-0.20, 1.0, 0.85))) / pitch, 0.10 + 0.62 * smoothstep(0.10, 0.92, dark));
		ink = max(ink, cut(dot(at, normalize(vec3(0.95, 0.50, 0.55))) / pitch, 0.56 * smoothstep(0.50, 0.96, dark)));
		ink = max(ink, cut(dot(at, normalize(vec3(-0.90, 0.60, 0.15))) / pitch, 0.60 * smoothstep(0.80, 1.0, dark)));
		// Paper in the highest lights, and solid ink in the deepest shade.
		ink *= smoothstep(0.04, 0.16, dark);
		ink = max(ink, smoothstep(0.965, 0.995, dark));
		ink = max(ink, max(edge, smoothstep(0.35, 0.8, crease) * 0.8));
	} else {
		float shade = 0.12 + 0.36 * smoothstep(0.15, 1.0, SCREEN_UV.x) + 0.10 * smoothstep(0.3, 1.0, SCREEN_UV.y);
		ink = cut(SCREEN_UV.y * VIEWPORT_SIZE.y / 11.0 + 0.10 * sin(SCREEN_UV.x * 9.0), shade * (1.0 - near));
	}
	ALBEDO = vec3(ink);
}
