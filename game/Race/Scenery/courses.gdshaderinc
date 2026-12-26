// The ground plan for shaders: which course, lawn or paving lies under a place. The ground is painted by it, and grass
// grows by it. Distances are the ones of Oval.cs: metres out from the inside rail of the course being raced on.

#include "res://game/Figures/noise.gdshaderinc"

uniform float half_straight = 200.0;
uniform float radius = 110.0;
uniform vec4 bands[3];                    // from, to, kind: 1 dirt, 2 turf, 3 synthetic, 0 none. The first is raced on.
uniform float chute = 0.0;                // length
uniform float chute_side = 1.0;           // 1 on the backstretch, -1 on the home side
uniform vec2 outside = vec2(20.0, 34.0);  // outer edge of the last course, and the front of the stand
uniform vec2 paved = vec2(-60.0, 60.0);   // the paving in front of the stand runs from here to there
uniform vec4 yard = vec4(1.0, 1.0, -1.0, -1.0);   // one more paved place, from a corner (x, z) to the other
uniform vec3 circle = vec3(0.0);          // the floor of the winner's circle, which lies on the lawn: its middle (x, z) and radius
uniform float strip = 7.0;                // how wide the strips are that the mower leaves on the lawns

uniform vec3 turf_light : source_color = vec3(0.455, 0.620, 0.290);
uniform vec3 turf_dark : source_color = vec3(0.330, 0.500, 0.200);

// What lies on the grass at this time of year: petals, daisies or leaves of two colours, and how thick (0 to 1).
uniform vec3 litter_one : source_color = vec3(1.0);
uniform vec3 litter_other : source_color = vec3(1.0);
uniform float littered = 0.0;

struct Place {
	float d;              // metres out from the inside rail
	float within;         // how far inside the edges of the nearest course, below 0 outside of all
	int kind;             // which kind of course that is
	float line;           // the coordinate the harrow keeps to
	float middle;         // radius of the line down the middle of the course
	vec2 outward;
	bool in_chute;
};

Place place_at(vec2 p) {
	vec2 from_centre = vec2(max(abs(p.x) - half_straight, 0.0) * sign(p.x), p.y);
	Place place;
	place.d = length(from_centre) - radius;
	place.outward = normalize(from_centre);
	place.within = -1000.0;
	place.kind = 0;
	place.line = place.d;
	place.middle = radius;
	place.in_chute = false;
	for (int i = 0; i < 3; i++) {
		if (bands[i].z < 0.5)
			continue;
		float w = min(place.d - bands[i].x, bands[i].y - place.d);
		if (w > place.within) {
			place.within = w;
			place.kind = int(bands[i].z + 0.5);
			place.middle = radius + 0.5 * (bands[i].x + bands[i].y);
		}
	}
	if (chute > 0.0) {
		vec2 c = vec2(p.x * chute_side - half_straight, -p.y * chute_side - radius);
		float w = min(min(c.x + 2.0, chute - c.x), min(c.y, bands[0].y - c.y));
		if (w > 0.0 && w > place.within || w > 0.0 && place.d > bands[0].y) {
			place.within = w;
			place.kind = int(bands[0].z + 0.5);
			place.line = c.y;
			place.outward = vec2(0.0, -chute_side);
			place.in_chute = true;
		}
	}
	return place;
}

// Metres on from the top of the home straight, along the line through this place.
float along(vec2 p, Place place) {
	if (place.in_chute)
		return p.x;
	float turn = PI * place.middle;
	if (abs(p.x) <= half_straight)
		return p.y > 0.0 ? p.x + half_straight : 2.0 * half_straight + turn + half_straight - p.x;
	float a = atan(abs(p.x) - half_straight, p.y * sign(p.x));      // 0 where the turn begins to PI where it ends
	return p.x > 0.0 ? 2.0 * half_straight + a * place.middle : 4.0 * half_straight + turn + a * place.middle;
}

// Two tones of mown grass, each strip `wide` metres. `foot` is how many metres one pixel covers.
float mown(float x, float wide, float foot) {
	float s = sin(x * PI / wide) * wide / PI;
	float soft = max(0.25, foot);
	return mix(0.5, smoothstep(-soft, soft, s), clamp(1.6 - foot / wide * 2.0, 0.0, 1.0));
}

// How light the mower left the grass here, 0 to 1: across a turf course in strips of about eight metres, over the lawns
// in slanting ones.
float mown_at(vec2 p, Place place, float foot) {
	if (place.kind == 2 && place.within > 0.0) {
		float lap = 4.0 * half_straight + TAU * place.middle;
		return mown(along(p, place), lap / (2.0 * round(lap / 16.0)), foot);
	}
	return mix(0.5, mown(p.x * 0.8 + p.y * 0.6, strip, foot), 0.7 * smoothstep(60.0, 20.0, place.d - outside.x));
}

// Metres inside the paving, below 0 on the grass.
float on_paving(vec2 p, Place place) {
	vec2 inside = min(p - yard.xy, yard.zw - p);
	return max(min(inside.x, inside.y), p.y > 0.0 ? min(min(place.d - outside.x - 5.0, 60.0), min(p.x - paved.x, paved.y - p.x)) : -1.0);
}

// How thick it lies here, 0 to 1, in drifts. Courses and paving are kept clear of it.
float litter_at(vec2 p, Place place) {
	float drifts = smoothstep(0.30, 0.72, 0.65 * noise(p * 0.09 + 31.0) + 0.35 * noise(p * 0.47 + 13.0));
	return littered * drifts * (place.within > 0.0 ? 0.05 : 1.0) * step(on_paving(p, place), 0.0);
}

// Water that stands on soaked ground, 0 none to 1 a puddle: much of it on bare dirt, some in the hollows of the grass.
float puddle(vec2 p, Place place, float wet) {
	bool bare = place.within > 0.0 && place.kind != 2;
	// Along a course it lies in long shallow sheets, the way the harrow went, and most of it by the rail.
	vec2 at = bare ? vec2(along(p, place), place.line) * vec2(0.085, 0.36) : p * vec2(0.16, 0.34);
	float hollow = 0.50 * noise(at) + 0.33 * noise(at * 3.3 + 5.0) + 0.17 * noise(at * 9.7 + 21.0);
	hollow += bare ? 0.10 * (1.0 - smoothstep(0.0, 3.0, place.line)) : 0.0;
	float from = bare ? 0.46 : 0.66;
	return smoothstep(from, from + (bare ? 0.17 : 0.10), hollow) * smoothstep(0.75, 1.0, wet);
}

// The colour of grass that is `light` from the mower, before the small things on it.
vec3 grass_colour(vec2 p, float light, float wet) {
	float broad = 0.6 * noise(p * 0.045) + 0.4 * noise(p * 0.21 + 7.0);
	vec3 c = mix(turf_dark, turf_light, clamp(0.12 + 0.76 * light + 0.45 * (broad - 0.5), 0.0, 1.0));
	// Here and there it is drier.
	c = mix(c, c * vec3(1.22, 1.02, 0.78), 0.55 * smoothstep(0.45, 0.85, noise(p * 0.12 + 3.0)));
	return c * mix(1.0, 0.78, wet);
}
