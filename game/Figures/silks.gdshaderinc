// Racing colours. The pattern numbers follow SilksPattern, SleevePattern and CapPattern in core/Horses/Look.cs.
// Used by the rider's jacket in 3D and by flat drawings of the silks, so everything here takes plain coordinates:
//   body    x 0 to 1 round the jacket with 0.5 down the middle of the back, y 0 at the waist to 1 at the collar
//   sleeve  x 0 to 1 round the arm with 0.5 on the outside, y 0 at the shoulder to 1 at the cuff
//   cap     x 0 to 1 round the head with 0.5 at the back, y 0 at the rim to 1 on top

// 1 inside a shape, 0 outside, with a clean edge at any size. `d` is below 0 inside.
float silk_fill(float d) {
	return clamp(0.5 - d / max(fwidth(d), 1e-5), 0.0, 1.0);
}

// Distance to the nearest middle line of a band that comes back every 1.0, each half as wide as the gap between two.
float silk_bands(float x) {
	return abs(fract(x) - 0.5) - 0.25;
}

float silk_star(vec2 p, float r) {
	// Five points, the first one up: fold the plane into one tenth of it.
	float a = atan(p.x, p.y);
	float tenth = PI / 5.0;
	a = abs(mod(a + tenth, 2.0 * tenth) - tenth);
	vec2 q = length(p) * vec2(sin(a), cos(a));
	vec2 tip = vec2(0.0, r), notch = 0.42 * r * vec2(sin(tenth), cos(tenth));
	vec2 edge = notch - tip;
	return (edge.x * (q.y - tip.y) - edge.y * (q.x - tip.x)) / length(edge);
}

vec3 silk_body(vec2 uv, int pattern, vec3 main, vec3 second) {
	float x = uv.x * 2.0 - 1.0;                                     // 0 down the back, -1 and 1 down the front
	float y = uv.y;
	float side = abs(x) < 0.5 ? x : sign(x) - x;                    // across the back or the front, from -0.5 to 0.5
	float mid = abs(side);
	float d = 1.0;
	switch (pattern) {
		case 1: d = silk_bands(y * 3.0 + 0.25); break;                                            // hoops
		case 2: d = silk_bands(uv.x * 8.0); break;                                                // stripes
		case 3: d = abs(y - 0.5 - side * 1.15) - 0.17; break;                                     // sash
		case 4: d = abs(y - 0.70 + mid * 0.95) - 0.115; break;                                    // chevron
		case 5: d = abs(fract(uv.x * 8.0) - 0.5) + abs(fract(y * 3.0) - 0.5) - 0.40; break;       // diamonds
		case 6: d = (x > 0.0) == (y > 0.5) ? -min(min(abs(x), 1.0 - abs(x)), abs(y - 0.5)) : min(min(abs(x), 1.0 - abs(x)), abs(y - 0.5)); break;    // quarters
		case 7: d = -sign(x) * min(abs(x), 1.0 - abs(x)); break;                                  // halves
		case 8: d = silk_star(vec2(side, y - 0.56), 0.40); break;                                 // star
		case 9: d = min(abs(y - 0.5 - side * 1.15), abs(y - 0.5 + side * 1.15)) - 0.105; break;   // cross belts
		case 10: {                                                                                // spots
			vec2 g = vec2(uv.x * 10.0, y * 4.4);
			g.x += 0.5 * mod(floor(g.y), 2.0);
			d = length(fract(g) - 0.5) - 0.29;
			break;
		}
		case 11: d = 0.66 - y; break;                                                             // yoke
		case 12: d = abs(y - 0.47) - 0.135; break;                                                // band
		case 13: d = abs(mid - 0.20) - 0.055; break;                                              // braces
	}
	return mix(main, second, silk_fill(d));
}

vec3 silk_sleeve(vec2 uv, int pattern, vec3 main, vec3 second) {
	float out_side = abs(uv.x - 0.5);
	float d = 1.0;
	switch (pattern) {
		case 1: d = silk_bands(uv.y * 3.5 + 0.2); break;                      // hoops
		case 2: d = abs(uv.y - 0.36) - 0.085; break;                          // armband
		case 3: d = silk_bands(uv.y * 3.0 + out_side * 1.5); break;           // chevrons
		case 4: d = out_side - 0.085; break;                                  // seams
	}
	return mix(main, second, silk_fill(d));
}

vec3 silk_cap(vec2 uv, int pattern, vec3 main, vec3 second) {
	float d = 1.0;
	switch (pattern) {
		case 1: d = silk_bands(uv.x * 4.0 + 0.25) * max(1.0 - uv.y, 0.02); break;                 // quarters
		case 2: d = silk_bands(uv.y * 2.5 + 0.1); break;                                          // hoops
		case 3: d = silk_star(vec2((abs(uv.x - 0.5) - 0.25) * 2.6, uv.y - 0.42), 0.34); break;    // star, on both sides
	}
	return mix(main, second, silk_fill(d));
}
