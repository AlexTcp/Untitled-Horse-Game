shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
// Rain in a box that goes with the camera. Each streak keeps its place in the world while the box moves over it.

const vec3 BOX = vec3(34.0, 15.0, 34.0);
const vec3 FALL = vec3(-1.6, -11.5, 1.1);

varying float faint;

void vertex() {
	vec3 seed = CUSTOM0.xyz;
	vec3 at = mod(seed * BOX + FALL * TIME - CAMERA_POSITION_WORLD, BOX) - BOX * 0.5;
	vec3 along = normalize(FALL);
	vec3 side = normalize(cross(along, at + vec3(0.001)));
	float far = length(at);
	at += along * (UV.y - 0.5) * 0.75 + side * (UV.x - 0.5) * (0.006 + 0.0011 * far);
	faint = smoothstep(17.0, 9.0, far) * smoothstep(1.0, 3.0, far);
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(CAMERA_POSITION_WORLD + at, 1.0);
}

void fragment() {
	ALBEDO = vec3(0.80, 0.84, 0.86);
	ALPHA = 0.30 * faint * (1.0 - abs(UV.y - 0.5) * 2.0);
}
