shader_type fog;
// Mist on low ground: banks of it over the grass, thin over the courses, less and less of it upward. The sun shines
// through it.

#include "res://game/Figures/noise.gdshaderinc"

uniform float thick = 0.05;
uniform float high = 1.7;                   // metres up to where a third of it is left
uniform float bare = 0.22;                  // how much of it lies over the courses
uniform vec3 colour : source_color = vec3(0.95, 0.96, 1.0);

// The course, as in courses.gdshaderinc. Without one it lies everywhere.
uniform float half_straight = 0.0;
uniform float radius = 0.0;
uniform vec2 outside = vec2(-1000.0);

void fog() {
	vec2 p = WORLD_POSITION.xz;
	vec2 at = p * 0.021 + vec2(0.012, 0.007) * TIME;
	float bank = 0.65 * noise(at) + 0.35 * noise(at * 3.1 + 9.0);
	float up = max(WORLD_POSITION.y, 0.0) / (high * (0.45 + 1.1 * bank));
	float d = length(vec2(max(abs(p.x) - half_straight, 0.0), p.y)) - radius;
	float over = mix(bare, 1.0, max(smoothstep(0.0, -9.0, d), smoothstep(outside.x, outside.x + 12.0, d)));
	DENSITY = thick * over * exp(-up) * smoothstep(0.16, 0.74, bank);
	ALBEDO = colour;
}
