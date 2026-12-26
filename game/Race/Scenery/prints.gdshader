shader_type spatial;
render_mode depth_draw_never;
// The mark a hoof leaves, laid on the ground as a sheet of its own. INSTANCE_CUSTOM.x says from when on it is there.
// The pictures come from tools/textures/ground.py: four steps in dirt above, four divots in turf below.

uniform sampler2D prints : filter_linear_mipmap_anisotropic, repeat_disable;
uniform float now = 0.0;
uniform bool on_turf = false;
uniform vec3 light : source_color;          // the earth, sunlit and in its shade
uniform vec3 dark : source_color;
uniform float wet = 0.0;

varying float shown;
varying vec3 side;
varying vec3 ahead;

void vertex() {
	float age = now - INSTANCE_CUSTOM.x;
	// On a soaked dirt track they fill with water at once.
	shown = step(0.0, age) * clamp(INSTANCE_CUSTOM.y * 2.0 + 0.45, 0.0, 1.0) * (on_turf ? 1.0 : 1.0 - 0.75 * smoothstep(0.75, 1.0, wet));
	VERTEX *= step(0.001, shown) * (0.88 + 0.24 * INSTANCE_CUSTOM.z);
	VERTEX.y = 0.010 + 0.006 * INSTANCE_CUSTOM.z;
	// The horse goes up the picture.
	vec2 uv = vec2(UV.x, 1.0 - UV.y);
	UV = (uv * 0.98 + 0.01 + vec2(floor(INSTANCE_CUSTOM.z * 3.999), on_turf ? 1.0 : 0.0)) * vec2(0.25, 0.5);
	side = normalize(MODEL_MATRIX[0].xyz);
	ahead = normalize(MODEL_MATRIX[2].xyz);
}

void fragment() {
	vec4 mark = texture(prints, UV);
	vec2 slope = (mark.rg - 0.5) * 2.5;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(0.0, 1.0, 0.0) - side * slope.x + ahead * slope.y), 0.0)).xyz);
	vec3 earth = mix(dark * 0.62, light * 1.06, clamp((mark.b - 0.15) * 1.25, 0.0, 1.0));
	if (on_turf)
		earth = mix(dark * (0.9 + 0.5 * mark.b), vec3(0.115, 0.215, 0.045), smoothstep(0.45, 0.60, mark.b));
	float soaked = smoothstep(0.25, 0.7, wet);
	ALBEDO = earth * mix(1.0, 0.50, soaked);
	ALPHA = mark.a * shown * 0.94;
	ROUGHNESS = mix(0.95, 0.30, soaked);
	SPECULAR = mix(0.15, 0.5, soaked);
}
