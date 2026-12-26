shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
// The earth that bursts from under a hoof, and the dust that hangs behind it in the sun. Sheets that face the camera,
// each with a picture of a cloud and the way its surface faces, so that the sun lights one side of it and shines through.
// COLOR has three random numbers, and in alpha 0 for a burst and 1 for what hangs.

uniform sampler2D puffs : filter_linear_mipmap, repeat_disable;
uniform sampler2D depth : hint_depth_texture, filter_nearest, repeat_disable;
uniform float now = 0.0;
uniform vec3 earth : source_color;
uniform vec3 dust : source_color;
uniform float burst = 0.8;                  // how thick
uniform float hanging = 0.3;
uniform vec3 to_sun = vec3(0.6, 0.5, 0.6);
uniform vec3 sun : source_color;
uniform float strength = 1.4;
uniform vec3 shade : source_color;
uniform float shade_strength = 0.6;
uniform vec2 wind = vec2(0.55, -0.25);      // metres a second

varying float shown;
varying float quick;
varying vec2 turned;                        // how far the sheet is turned: cosine and sine

void vertex() {
	float age = now - INSTANCE_CUSTOM.x, force = INSTANCE_CUSTOM.y;
	vec3 r = fract(COLOR.rgb * 5.17 + INSTANCE_CUSTOM.z * vec3(7.3, 2.9, 4.7));
	quick = 1.0 - COLOR.a;
	float life = mix(2.2 + 2.4 * r.x, 0.34 + 0.18 * r.x, quick);
	float t = clamp(age / life, 0.0, 1.0), slow = sqrt(t);
	vec3 at = mix(vec3((r.x - 0.5) * 1.1, 0.10 + (0.25 + 0.85 * r.y) * slow, 0.4 - 2.6 * r.z * (0.35 + 0.65 * slow)), vec3((r.x - 0.5) * 0.25, 0.05 + 0.50 * slow - 0.25 * t, -0.10 - 0.95 * t), quick) * mix(0.35 + 0.65 * force, force, quick);
	vec3 world = (MODEL_MATRIX * vec4(at, 1.0)).xyz;
	world.xz += wind * age * (1.0 - quick);
	float wide = mix(0.42 + (1.05 + 0.75 * r.z) * slow, 0.12 + 0.42 * slow, quick);
	vec2 corner = (UV - 0.5) * 2.0;
	float turn = (r.y - 0.5) * 6.0 + (r.x - 0.5) * 0.6 * age;
	turned = vec2(cos(turn), sin(turn));
	corner = vec2(corner.x * turned.x - corner.y * turned.y, corner.x * turned.y + corner.y * turned.x);
	float there = step(0.0, age) * step(age, life) * step(0.02, force);
	vec3 point = world + (INV_VIEW_MATRIX[0].xyz * corner.x + INV_VIEW_MATRIX[1].xyz * corner.y * 0.85) * wide * there;
	shown = there * force * mix(hanging * smoothstep(0.0, 0.045, t) * pow(1.0 - t, 1.5), burst * smoothstep(0.0, 0.06, t) * (1.0 - t) * (1.0 - t), quick);
	UV = (vec2(UV.x, 1.0 - UV.y) + vec2(floor(r.z * 1.999), floor(r.x * 1.999))) * 0.5;
	VERTEX = (inverse(MODEL_MATRIX) * vec4(point, 1.0)).xyz;
}

void fragment() {
	vec4 puff = texture(puffs, UV);
	vec2 lean = (puff.rg - 0.5) * 2.0;
	lean = vec2(lean.x * turned.x - lean.y * turned.y, lean.x * turned.y + lean.y * turned.x);
	vec3 faces = vec3(lean, sqrt(max(0.0, 1.0 - dot(lean, lean))));
	vec3 s = normalize((VIEW_MATRIX * vec4(to_sun, 0.0)).xyz);
	float lit = 0.5 + 0.5 * dot(faces, s);
	// Looking toward the sun, thin dust glows.
	float through = pow(max(dot(normalize(VERTEX), s), 0.0), 3.0) * (1.0 - 0.6 * puff.a);
	vec3 colour = mix(dust, earth * (0.70 + 0.6 * puff.b), quick);
	ALBEDO = colour * (shade * shade_strength + sun * strength * (0.12 + 0.72 * lit * lit + 0.9 * through * (1.0 - quick)));
	// It melts into what it touches.
	float z = texture(depth, SCREEN_UV).r;
	vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
	float room = VERTEX.z - behind.z / behind.w;
	ALPHA = puff.a * shown * smoothstep(0.0, mix(0.45, 0.10, quick), room);
}
