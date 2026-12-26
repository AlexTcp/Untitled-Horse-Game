shader_type spatial;
// All the ground there is, painted by where it lies: the courses, the infield, the paving before the stand and the
// country around. Close by the relief of the dirt and the turf comes from pictures made by tools/textures/ground.py.

#include "courses.gdshaderinc"

uniform sampler2D dirt_map : filter_linear_mipmap_anisotropic, repeat_enable;      // slopes, height, lightness
uniform sampler2D turf_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float wire = 0.0;                 // where along the home straight the finish is
uniform float wet = 0.0;                  // 0 dry to 1 soaking
uniform vec3 to_sun = vec3(0.6, 0.5, 0.6);

uniform vec3 dirt_light : source_color = vec3(0.710, 0.545, 0.385);
uniform vec3 dirt_dark : source_color = vec3(0.415, 0.290, 0.190);
uniform vec3 synthetic_light : source_color = vec3(0.565, 0.520, 0.475);
uniform vec3 synthetic_dark : source_color = vec3(0.330, 0.300, 0.275);
uniform vec3 stone : source_color = vec3(0.804, 0.749, 0.624);
uniform vec3 wild : source_color = vec3(0.39, 0.52, 0.27);       // the country outside, and the patches in it
uniform vec3 wild_other : source_color = vec3(0.72, 0.69, 0.42);
uniform vec3 bank : source_color = vec3(0.50, 0.43, 0.30);       // where the ground goes down to water
uniform float plots = 1.0;                                       // 1 in fields with straight sides, 0 in soft patches
uniform float sand = 0.0;                                        // bare slopes show sand

varying vec3 world;
varying vec3 lie;                         // the slope of the land

// A picture of the ground, `wide` metres across, laid along `t` and `o`. The gradients are given, because along() starts
// again from 0 once a lap.
vec4 laid(sampler2D map, vec2 at, float wide, vec2 t, vec2 o, vec2 dx, vec2 dy) {
	return textureGrad(map, at / wide, vec2(dot(dx, t), dot(dx, o)) / wide, vec2(dot(dy, t), dot(dy, o)) / wide);
}

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	lie = NORMAL;
}

void fragment() {
	vec2 p = world.xz;
	vec2 dx = dFdx(p), dy = dFdy(p);
	float foot = max(length(dx), length(dy));                      // metres under one pixel
	Place place = place_at(p);
	float d = place.d;
	vec2 o = place.outward, t = vec2(o.y, -o.x);                   // outward, and the way the horses run
	vec2 sun = normalize(to_sun.xz);
	float steep = to_sun.y / max(length(to_sun.xz), 0.01);         // how far the sun climbs on one metre

	float broad = 0.6 * noise(p * 0.045) + 0.4 * noise(p * 0.21 + 7.0);
	float fine = mix(0.5, noise(p * 3.7), clamp(1.2 - foot * 4.0, 0.0, 1.0));
	float close_by = clamp(1.25 - foot * 22.0, 0.0, 1.0);          // where single clods and blades can be seen

	// Grass: the infield and the strips near the rails are mown, farther out the open country begins.
	vec4 blades = textureGrad(turf_map, p / 1.6, dx / 1.6, dy / 1.6);
	vec4 tufts = textureGrad(turf_map, p.yx / 6.7, dx.yx / 6.7, dy.yx / 6.7);
	float lawn_tone = 0.80 + 0.34 * mix(0.45, blades.a, 0.4 + 0.6 * close_by) + 0.20 * (tufts.a - 0.43) + 0.55 * (tufts.b - 0.5);
	vec3 lawn = grass_colour(p, mown_at(p, place, foot), wet) * lawn_tone;
	vec2 plot = p * 0.0075 + 0.35 * vec2(noise(p * 0.006), noise(p * 0.006 + 40.0));
	float crop = hash(floor(plot * vec2(1.0, 1.7)));
	float patches = smoothstep(0.42, 0.66, 0.6 * noise(p * 0.021 + 3.0) + 0.4 * noise(p * 0.083 + 11.0));
	vec3 country = mix(wild, wild_other, mix(patches * 0.85, step(0.62, crop) * 0.75 + 0.25 * crop, plots));
	float slope = 1.0 - normalize(lie).y;
	country = mix(country, stone * vec3(1.02, 0.97, 0.84), sand * smoothstep(0.012, 0.06, slope + 0.05 * (broad - 0.5)));
	country *= 0.84 + 0.12 * fine + 0.30 * tufts.a;
	vec3 colour = mix(lawn, country, smoothstep(26.0, 62.0, d - outside.x + 16.0 * (broad - 0.5)));
	colour = mix(colour, bank * (0.85 + 0.3 * fine), smoothstep(-0.10, -0.34, world.y + 0.12 * (fine - 0.5)));
	float rough = mix(0.92, 0.66, wet);
	vec3 bump = normalize(lie);
	bump.xz -= ((blades.rg - 0.5) * 0.55 * close_by + (tufts.gr - 0.5) * 0.35) * 0.9;
	float shine = mix(0.18, 0.40, wet);

	// Paving in front of the stand, in slabs.
	float pave = on_paving(p, place);
	if (pave > 0.0) {
		vec2 slab = p / vec2(1.6, 1.1);
		slab.x += 0.5 * mod(floor(slab.y), 2.0);
		vec2 joint = abs(fract(slab) - 0.5);
		float lines = smoothstep(0.5, 0.47 - foot * 0.4, max(joint.x, joint.y));
		vec3 slabs = stone * (0.90 + 0.13 * hash(floor(slab)) + 0.05 * fine) * mix(1.0, mix(0.80, 1.0, lines), clamp(1.3 - foot * 5.0, 0.0, 1.0));
		float laid_ = smoothstep(0.0, 0.3 + foot, pave);
		colour = mix(colour, slabs * mix(1.0, 0.62, wet), laid_);
		bump = mix(bump, vec3(0.0, 1.0, 0.0), laid_);
		rough = mix(0.85, 0.25, wet);
		shine = 0.4;
	}

	// The course itself, its edge a little ragged.
	float on_course = place.kind == 2 ? 0.0 : smoothstep(-0.10 - foot * 0.5, 0.10 + foot * 0.5, place.within + 0.22 * (noise(p * 2.3) - 0.5) + 0.10 * (blades.b - 0.5));
	if (on_course > 0.0) {
		vec3 light = place.kind == 1 ? dirt_light : synthetic_light;
		vec3 dark = place.kind == 1 ? dirt_dark : synthetic_dark;
		vec2 at = vec2(along(p, place), place.line);
		// The same ground at two sizes: single clods close by, and heaps that still show from the stand.
		vec4 near = laid(dirt_map, at, 2.4, t, o, dx, dy);
		vec4 far = laid(dirt_map, at + vec2(1.3, 0.4), 8.3, t, o, dx, dy);
		// A clod stands between the sun and what lies behind it.
		vec2 reach = vec2(dot(sun, t), dot(sun, o)) * 0.035;
		float beyond = laid(dirt_map, at + reach, 2.4, t, o, dx, dy).b, beyond_far = laid(dirt_map, at + vec2(1.3, 0.4) + reach * 3.4, 8.3, t, o, dx, dy).b;
		float shaded = clamp((beyond - near.b) * 4.6 - 0.5 * steep, 0.0, 1.0) * close_by + 0.8 * clamp((beyond_far - far.b) * 4.6 - 0.5 * steep, 0.0, 1.0);
		// The harrow leaves passes a few metres wide, some a little drier than others.
		float passes = noise(vec2(place.line * 0.42, 1.5)) * 0.6 + noise(vec2(place.line * 1.15, 9.0)) * 0.4;
		float soaked = smoothstep(0.25, 0.7, wet), dry = 1.0 - 0.7 * soaked;
		float tone = 0.50 + 0.42 * (passes - 0.5) + 0.34 * (broad - 0.5) + (0.55 * (near.a - 0.5) * (0.35 + 0.65 * close_by) + 0.55 * (far.a - 0.5) + 0.50 * (far.b - 0.5)) * dry;
		vec3 c = mix(dark, light, clamp(tone, 0.0, 1.0)) * (1.0 - 0.34 * min(shaded, 1.0) * dry);
		vec2 lean = ((near.rg - 0.5) * 1.5 * close_by + (far.rg - 0.5) * 0.9) * dry;
		bump = vec3(0.0, 1.0, 0.0);
		bump.xz -= t * lean.x + o * lean.y;
		// Wet: the tines are washed out, it goes dark and shines, and water stands in the low places.
		c *= mix(1.0, 0.46, soaked);
		float r = mix(0.95, 0.46, soaked);
		float pool = smoothstep(0.60, 0.70, 0.55 * noise(p * vec2(0.16, 0.34)) + 0.45 * noise(p * vec2(0.6, 1.1) + 5.0) + 0.10 * (1.0 - smoothstep(0.0, 3.0, place.line)));
		pool *= smoothstep(0.7, 1.0, wet);
		c = mix(c, c * 0.72, pool);
		bump = normalize(mix(bump, vec3(0.0, 1.0, 0.0), pool));
		colour = mix(colour, c, on_course);
		rough = mix(rough, mix(r, 0.06, pool), on_course);
		shine = mix(shine, mix(0.15, 0.5, soaked), on_course);
	}

	// The finish line, whitewashed across the course and a little trodden.
	if (p.y > 0.0 && d > bands[0].x && d < bands[0].y) {
		float chalk = 1.0 - smoothstep(0.12, 0.16 + foot, abs(p.x - wire + 0.05 * (noise(p * 4.0) - 0.5)));
		colour = mix(colour, vec3(0.90, 0.88, 0.82), chalk * (0.80 + 0.20 * smoothstep(0.35, 0.65, noise(p * vec2(12.0, 3.0)))));
	}

	ALBEDO = colour;
	ROUGHNESS = rough;
	SPECULAR = shine;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(bump), 0.0)).xyz);
}
