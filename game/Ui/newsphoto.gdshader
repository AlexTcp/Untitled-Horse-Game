shader_type canvas_item;
// A photograph as a newspaper prints it: black ink in dots of different size, and the grey of the paper between them.

uniform vec2 size = vec2(600.0, 380.0);
uniform vec3 ink : source_color = vec3(0.115, 0.100, 0.090);
uniform float pitch = 2.7;
uniform float shown = 1.0;
uniform vec2 levels = vec2(0.07, 0.91);    // what of the picture becomes black, and what white
uniform bool coloured = false;

varying vec2 at;

void vertex() {
	at = VERTEX;
}

void fragment() {
	vec3 plate = texture(TEXTURE, UV).rgb;
	float light = dot(plate, vec3(0.30, 0.59, 0.11));
	// Printed hard: little is quite black or quite white, and the greys between are far apart.
	light = clamp((light - levels.x) / (levels.y - levels.x), 0.0, 1.0);
	light = mix(light, light * light * (3.0 - 2.0 * light), 0.75);
	float dark = 1.0 - mix(0.74, light, shown);
	vec2 q = mat2(vec2(0.7071, 0.7071), vec2(-0.7071, 0.7071)) * at * 6.28318 / pitch;
	float screen = 0.5 + 0.25 * (cos(q.x) + cos(q.y));
	float soft = clamp(0.20 * length(fwidth(q)), 0.10, 0.60);
	float dots = smoothstep(-soft, soft, dark - 1.0 + screen);
	float cover = mix(dark, dots, 0.42);
	// A hair line round it.
	vec2 rim = min(at, size - at);
	cover = max(cover, step(min(rim.x, rim.y), 1.0) * 0.8);
	COLOR = vec4(ink, cover * 0.95);
	if (coloured) {
		// Inks on a white ground let the paper through where they are thin.
		vec3 inks = clamp((plate - 0.03) / 0.91, 0.0, 1.0);
		inks = mix(vec3(0.74), clamp(mix(vec3(dot(inks, vec3(0.30, 0.59, 0.11))), inks, 1.12), 0.0, 1.0), shown);
		inks *= 1.0 - 0.13 * (dots - 0.5);
		float full = clamp(1.0 - min(inks.r, min(inks.g, inks.b)), 0.02, 1.0);
		float line = step(min(rim.x, rim.y), 1.0) * 0.8;
		COLOR = vec4(mix(clamp((inks - (1.0 - full)) / full, 0.0, 1.0), ink, line), max(full * 0.97, line));
	}
}
