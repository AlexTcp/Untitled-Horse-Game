shader_type spatial;
render_mode cull_disabled, world_vertex_coords;
// Blades of grass near the camera. Where and how tall they grow, and their colour, follow from the ground plan, so they
// grow out of the painted ground without a seam. COLOR.r is how far up its blade a point is, .g which side, .b a number.

#include "courses.gdshaderinc"

uniform float now = 0.0;
uniform float wet = 0.0;
uniform float reach = 40.0;

varying vec3 tint;
varying float up;

void vertex() {
	// The foot of the blade in the world. All instances are upright, so that is where its point at height 0 lies.
	vec3 foot = VERTEX - vec3(0.0, COLOR.r * 0.1, 0.0);
	vec3 r = fract(vec3(INSTANCE_CUSTOM.x, INSTANCE_CUSTOM.y, INSTANCE_CUSTOM.z) + COLOR.b * vec3(3.7, 5.3, 9.1));
	Place place = place_at(foot.xz);
	float far = distance(foot, CAMERA_POSITION_WORLD);
	bool course = place.kind == 2 && place.within > 0.0;
	bool lawn = place.within < 0.0;
	float tall = 0.0;
	if (course)
		tall = 0.095;
	else if (lawn)
		tall = 0.062 * step(on_paving(foot.xz, place), -0.05);
	// The mower does not get under the rails.
	float rail = abs(place.within + (course ? -0.02 : 0.10));
	if (course || lawn)
		tall += 0.11 * smoothstep(0.30, 0.05, rail) * step(0.25, r.x);
	tall *= step(circle.z, distance(foot.xz, circle.xy));
	tall *= (0.55 + 0.75 * r.y) * smoothstep(reach, reach * 0.72, far) * (1.0 - 0.75 * puddle(foot.xz, place, wet));

	float light = mown_at(foot.xz, place, 0.0);
	float turn = r.z * TAU;
	vec2 face = vec2(cos(turn), sin(turn));
	// The mower laid the strips one way and the other. The wind moves over all of them.
	vec2 way = course ? place.outward : vec2(0.78, 0.62);
	float gust = noise(foot.xz * 0.35 + now * vec2(0.9, 0.5)) - 0.5;
	vec2 lean = way * (light - 0.5) * 0.55 + vec2(r.x - 0.5, r.y - 0.5) * 0.9 + vec2(0.35, 0.18) * gust;
	float wide = (0.0042 + 0.0026 * r.x) * INSTANCE_CUSTOM.w * (1.0 + far * 0.035) * (1.0 - 0.45 * COLOR.r);
	up = COLOR.r;
	VERTEX = foot + vec3(face.x, 0.0, face.y) * (COLOR.g - 0.5) * 2.0 * wide * step(0.001, tall);
	VERTEX.y += tall * up * (1.0 - 0.25 * dot(lean, lean) * up);
	VERTEX.xz += lean * tall * up * up;
	// Lit much like the ground they stand on, a little more on the side they lean to.
	NORMAL = normalize(vec3(lean.x * 0.55 + face.y * 0.22, 1.0, lean.y * 0.55 - face.x * 0.22));
	tint = grass_colour(foot.xz, light, wet) * (0.86 + 0.34 * r.x) * mix(vec3(1.0), vec3(1.18, 1.05, 0.70), r.y * r.y * 0.5);
}

void fragment() {
	if (!FRONT_FACING)
		NORMAL = -NORMAL;
	ALBEDO = tint * mix(0.52, 1.30, up);
	ROUGHNESS = mix(0.70, 0.35, wet);
	SPECULAR = 0.22;
	BACKLIGHT = tint * 0.55 * up;
}
