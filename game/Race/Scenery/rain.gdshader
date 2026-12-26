shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
// Rain in a box that goes with the camera. Each streak keeps its place in the world while the box moves over it.

const vec3 BOX = vec3(46.0, 18.0, 46.0);
const vec3 FALL = vec3(-1.9, -10.5, 1.1);

varying float faint;

void vertex() {
	vec3 seed = CUSTOM0.xyz;
	vec3 at = mod(seed * BOX + FALL * (0.9 + 0.2 * seed.y) * TIME - CAMERA_POSITION_WORLD, BOX) - BOX * 0.5;
	vec3 along = normalize(FALL);
	vec3 side = normalize(cross(along, at + vec3(0.001)));
	float far = length(at);
	at += along * (UV.y - 0.5) * (0.42 + 0.30 * seed.x) + side * (UV.x - 0.5) * (0.0035 + 0.00085 * far);
	faint = smoothstep(23.0, 13.0, far) * smoothstep(1.2, 4.0, far) * (0.55 + 0.45 * seed.z);
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(CAMERA_POSITION_WORLD + at, 1.0);
}

void fragment() {
	ALBEDO = vec3(0.86, 0.90, 0.92);
	ALPHA = 0.25 * faint * (1.0 - abs(UV.y - 0.5) * 2.0);
}
