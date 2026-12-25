shader_type spatial;
// All the ground there is, painted by where it lies: the courses, the infield, the paving before the stand and the
// country around. Distances are the ones of Oval.cs: metres out from the inside rail of the course being raced on.

#include "res://game/Figures/noise.gdshaderinc"

uniform float half_straight = 200.0;
uniform float radius = 110.0;
uniform vec4 bands[3];                    // from, to, kind: 1 dirt, 2 turf, 3 synthetic, 0 none. The first is raced on.
uniform float chute = 0.0;                // length
uniform float chute_side = 1.0;           // 1 on the backstretch, -1 on the home side
uniform vec2 outside = vec2(20.0, 34.0);  // outer edge of the last course, and the front of the stand
uniform vec2 paved = vec2(-60.0, 60.0);   // the paving in front of the stand runs from here to there
uniform float wire = 0.0;                 // where along the home straight the finish is
uniform float wet = 0.0;                  // 0 dry to 1 soaking

uniform vec3 dirt_light : source_color = vec3(0.643, 0.486, 0.337);
uniform vec3 dirt_dark : source_color = vec3(0.576, 0.427, 0.286);
uniform vec3 turf_light : source_color = vec3(0.498, 0.639, 0.353);
uniform vec3 turf_dark : source_color = vec3(0.424, 0.569, 0.286);
uniform vec3 synthetic_light : source_color = vec3(0.549, 0.506, 0.459);
uniform vec3 synthetic_dark : source_color = vec3(0.482, 0.439, 0.396);
uniform vec3 stone : source_color = vec3(0.804, 0.749, 0.624);
uniform vec3 wild : source_color = vec3(0.39, 0.52, 0.27);       // the country outside, and the patches in it
uniform vec3 wild_other : source_color = vec3(0.72, 0.69, 0.42);
uniform vec3 bank : source_color = vec3(0.50, 0.43, 0.30);       // where the ground goes down to water
uniform float plots = 1.0;                                       // 1 in fields with straight sides, 0 in soft patches
uniform float sand = 0.0;                                        // bare slopes show sand

varying vec3 world;
varying vec3 lie;                         // the slope of the land

// Metres on from the top of the home straight, along the line through this place.
float along(vec2 p, float middle) {
	float turn = PI * middle;
	if (abs(p.x) <= half_straight)
		return p.y > 0.0 ? p.x + half_straight : 2.0 * half_straight + turn + half_straight - p.x;
	float a = atan(abs(p.x) - half_straight, p.y * sign(p.x));      // 0 where the turn begins to PI where it ends
	return p.x > 0.0 ? 2.0 * half_straight + a * middle : 4.0 * half_straight + turn + a * middle;
}

// Two tones of mown grass, each strip `wide` metres.
float mown(float x, float wide, float foot) {
	float s = sin(x * PI / wide) * wide / PI;
	float soft = max(0.25, foot);
	return mix(0.5, smoothstep(-soft, soft, s), clamp(1.6 - foot / wide * 2.0, 0.0, 1.0));
}

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	lie = NORMAL;
}

void fragment() {
	vec2 p = world.xz;
	float foot = max(length(dFdx(p)), length(dFdy(p)));            // metres under one pixel
	vec2 from_centre = vec2(max(abs(p.x) - half_straight, 0.0) * sign(p.x), p.y);
	float d = length(from_centre) - radius;
	vec2 outward = normalize(from_centre);

	// The course under this place: how far inside its edges, and which kind.
	float within = -1000.0;
	int kind = 0;
	float line = d;                                                // the coordinate the harrow keeps to
	float middle = radius;
	for (int i = 0; i < 3; i++) {
		if (bands[i].z < 0.5)
			continue;
		float w = min(d - bands[i].x, bands[i].y - d);
		if (w > within) {
			within = w;
			kind = int(bands[i].z + 0.5);
			middle = radius + 0.5 * (bands[i].x + bands[i].y);
		}
	}
	bool in_chute = false;
	if (chute > 0.0) {
		vec2 c = vec2(p.x * chute_side - half_straight, -p.y * chute_side - radius);
		float w = min(min(c.x + 2.0, chute - c.x), min(c.y, bands[0].y - c.y));
		if (w > 0.0 && w > within || w > 0.0 && d > bands[0].y) {
			within = w;
			kind = int(bands[0].z + 0.5);
			line = c.y;
			outward = vec2(0.0, -chute_side);
			in_chute = true;
		}
	}

	float broad = 0.6 * noise(p * 0.045) + 0.4 * noise(p * 0.21 + 7.0);
	float fine = mix(0.5, noise(p * 3.7), clamp(1.2 - foot * 4.0, 0.0, 1.0));
	float grain = mix(0.5, noise(p * vec2(31.0, 29.0)), clamp(1.1 - foot * 26.0, 0.0, 1.0));

	// Lawns: the infield and the grass near the rails are mown, farther out the open country begins.
	float strips = mown(p.x * 0.8 + p.y * 0.6, 7.0, foot);
	vec3 lawn = mix(turf_dark, turf_light, 0.25 + 0.5 * strips * smoothstep(60.0, 20.0, d - outside.x) + 0.35 * (broad - 0.5));
	vec2 plot = p * 0.0075 + 0.35 * vec2(noise(p * 0.006), noise(p * 0.006 + 40.0));
	float crop = hash(floor(plot * vec2(1.0, 1.7)));
	float patches = smoothstep(0.42, 0.66, 0.6 * noise(p * 0.021 + 3.0) + 0.4 * noise(p * 0.083 + 11.0));
	vec3 country = mix(wild, wild_other, mix(patches * 0.85, step(0.62, crop) * 0.75 + 0.25 * crop, plots));
	float slope = 1.0 - normalize(lie).y;
	country = mix(country, stone * vec3(1.02, 0.97, 0.84), sand * smoothstep(0.012, 0.06, slope + 0.05 * (broad - 0.5)));
	vec3 colour = mix(lawn, country, smoothstep(26.0, 62.0, d - outside.x + 16.0 * (broad - 0.5))) * (0.90 + 0.12 * fine + 0.14 * grain);
	colour = mix(colour, bank * (0.85 + 0.3 * fine), smoothstep(-0.10, -0.34, world.y + 0.12 * (fine - 0.5)));
	float rough = 0.95;
	vec3 bump = normalize(lie);
	float shine = 0.15;

	// Paving in front of the stand, in slabs.
	float pave = min(min(d - outside.x - 5.0, 60.0), min(p.x - paved.x, paved.y - p.x));
	if (p.y > 0.0 && pave > 0.0) {
		vec2 slab = p / vec2(1.6, 1.1);
		slab.x += 0.5 * mod(floor(slab.y), 2.0);
		vec2 joint = abs(fract(slab) - 0.5);
		float lines = smoothstep(0.5, 0.47 - foot * 0.4, max(joint.x, joint.y));
		vec3 slabs = stone * (0.90 + 0.13 * hash(floor(slab)) + 0.05 * grain) * mix(1.0, mix(0.80, 1.0, lines), clamp(1.3 - foot * 5.0, 0.0, 1.0));
		colour = mix(colour, slabs * mix(1.0, 0.62, wet), smoothstep(0.0, 0.3 + foot, pave));
		rough = mix(0.85, 0.25, wet);
		shine = 0.4;
	}

	// The course itself, its edge a little ragged.
	float on_course = smoothstep(-0.10 - foot * 0.5, 0.10 + foot * 0.5, within + 0.16 * (noise(p * 2.3) - 0.5));
	if (on_course > 0.0) {
		vec3 c;
		if (kind == 2) {
			// Turf, mown across the course in strips of about eight metres.
			float lap = 4.0 * half_straight + TAU * middle;
			float wide = lap / (2.0 * round(lap / 16.0));
			float strip = mown(in_chute ? p.x : along(p, middle), wide, foot);
			c = mix(turf_dark, turf_light, strip) * (0.88 + 0.10 * broad + 0.10 * fine + 0.16 * grain);
			c = mix(c, c * vec3(1.06, 0.98, 0.86), 0.35 * noise(p * 0.12 + 3.0));
			c *= mix(1.0, 0.80, wet);
			rough = mix(0.95, 0.72, wet);
		} else {
			vec3 light = kind == 1 ? dirt_light : synthetic_light;
			vec3 dark = kind == 1 ? dirt_dark : synthetic_dark;
			// The harrow combs the course the long way: fine tines, and passes a few metres wide.
			float tine = 0.17;
			float s = line + 0.035 * noise(p * 0.7);
			float close_by = clamp(1.25 - foot / tine * 2.2, 0.0, 1.0) * (1.0 - 0.75 * wet);
			float ridge = 0.5 + 0.5 * cos(s * TAU / tine);
			float passes = noise(vec2(line * 0.42, 1.5)) * 0.6 + noise(vec2(line * 1.15, 9.0)) * 0.4;
			float clods = noise(p * vec2(6.0, 7.0)) * noise(p * vec2(13.0, 11.0));
			float tone = 0.44 + 0.55 * (passes - 0.5) + 0.26 * (ridge - 0.5) * close_by + 0.30 * (broad - 0.5) + 0.35 * (clods - 0.25) * clamp(1.3 - foot * 7.0, 0.0, 1.0);
			c = mix(dark, light, clamp(tone, 0.0, 1.0)) * (0.95 + 0.10 * grain);
			bump.xz -= outward * sin(s * TAU / tine) * -0.30 * close_by;
			// Wet: the tines are washed out, it goes dark and shines, and water stands in the low places.
			float soaked = smoothstep(0.25, 0.7, wet);
			c *= mix(1.0, 0.46, soaked);
			rough = mix(0.96, 0.46, soaked);
			float pool = smoothstep(0.60, 0.70, 0.55 * noise(p * vec2(0.16, 0.34)) + 0.45 * noise(p * vec2(0.6, 1.1) + 5.0) + 0.10 * (1.0 - smoothstep(0.0, 3.0, line)));
			pool *= smoothstep(0.7, 1.0, wet);
			c = mix(c, c * 0.72, pool);
			rough = mix(rough, 0.06, pool);
			bump = normalize(mix(bump, vec3(0.0, 1.0, 0.0), pool));
			shine = mix(0.15, 0.5, soaked);
		}
		// The finish line, whitewashed across the course and a little trodden.
		float chalk = 1.0 - smoothstep(0.12, 0.16 + foot, abs(p.x - wire + 0.05 * (noise(p * 4.0) - 0.5)));
		if (p.y > 0.0 && d > bands[0].x && d < bands[0].y)
			c = mix(c, vec3(0.90, 0.88, 0.82), chalk * (0.80 + 0.20 * smoothstep(0.35, 0.65, noise(p * vec2(12.0, 3.0)))));
		colour = mix(colour, c, on_course);
	}

	ALBEDO = colour;
	ROUGHNESS = rough;
	SPECULAR = shine;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(bump), 0.0)).xyz);
}
