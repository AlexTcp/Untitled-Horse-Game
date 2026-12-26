shader_type spatial;
// One person, clothes and all. CUSTOM0 is the place on them at rest (upright, looking along +Z, the arms held out), and in w
// the garment by its number in Person.Every: 0 skin, 1 short hair, 2 bob, 3 bun, 4 shirt, 5 trousers, 6 skirt, 7 calves, 8 shoes,
// 9 hands, 10 vest, 11 jacket, 12 tie, 13 flat cap, 14 cap, 15 felt hat, 16 sun hat, 17 helmet, 18 a jockey's cap,
// 19 its goggles and chin strap.
#include "noise.gdshaderinc"
#include "cloth.gdshaderinc"
#include "silks.gdshaderinc"
#include "face.gdshaderinc"

uniform float size = 1.0;                    // of the body, against the man of 1.77 m
uniform vec3 skin : source_color = vec3(0.80, 0.60, 0.48);
uniform vec3 hair : source_color = vec3(0.26, 0.17, 0.10);
uniform vec3 eyes : source_color = vec3(0.30, 0.22, 0.14);
uniform vec3 lips : source_color = vec3(0.70, 0.40, 0.34);
uniform vec3 shirt : source_color = vec3(0.88, 0.86, 0.80);
uniform vec3 thread : source_color = vec3(0.40, 0.20, 0.18);      // the second colour of a checked or striped shirt
uniform int weave = 0;                       // 0 plain, 1 checks, 2 stripes, 3 silks
uniform vec3 legs : source_color = vec3(0.24, 0.30, 0.42);
uniform vec3 shoes : source_color = vec3(0.20, 0.12, 0.08);
uniform vec3 coat : source_color = vec3(0.36, 0.30, 0.22);        // vest or jacket
uniform vec3 hat : source_color = vec3(0.40, 0.36, 0.30);
uniform vec3 band : source_color = vec3(0.35, 0.08, 0.11);        // hat band and tie
uniform float beard = 0.0;                   // 0 shaved, 0.4 stubble, 1 a full beard
uniform float moustache = 0.0;
uniform float age = 0.0;
uniform float joy = 0.0;                     // 1 beams
uniform float bald = 0.0;
uniform bool gloves = false;
uniform bool boots = false;                  // tall rubber or riding boots over the trousers
uniform bool tweed = false;
uniform bool covered = false;                // a jacket over the shirt
uniform float wet = 0.0;

// Racing silks, for a jockey on foot.
uniform int pattern = 0;
uniform vec3 main_colour : source_color;
uniform vec3 second_colour : source_color;
uniform int sleeves = 0;
uniform vec3 sleeve_main : source_color;
uniform vec3 sleeve_second : source_color;
uniform int cap = 0;
uniform vec3 cap_main : source_color;
uniform vec3 cap_second : source_color;

varying vec4 rest;

void vertex() {
	rest = CUSTOM0;
	rest.xyz /= size;
	// Under a jockey's cap the hair lies flat.
	if (weave == 3 && rest.w > 0.5 && rest.w < 3.5)
		VERTEX -= NORMAL * 0.013 * smoothstep(1.625, 1.665, rest.y);
	// Under a jacket the sleeves and shoulders of the shirt lie close, so that they do not come through when the arms go up.
	if (covered && rest.w > 3.5 && rest.w < 4.5) {
		float out_ = abs(rest.x);
		float cuff = dot(vec2(out_ - 0.176, rest.y - 1.414), vec2(0.6428, -0.7660));
		VERTEX -= NORMAL * 0.030 * max(smoothstep(0.085, 0.125, out_), smoothstep(0.03, -0.02, rest.z) * smoothstep(1.47, 1.42, rest.y)) * (1.0 - smoothstep(0.42, 0.47, cuff));
	}
	if (joy > 0.0 && rest.w < 0.5)
		VERTEX += NORMAL * joy * cheeks((rest.xyz - vec3(0.0, 1.654, 0.016)) / (size < 0.97 ? 1.01 : 1.0));
}

void fragment() {
	int piece = int(rest.w + 0.5);
	vec3 p = rest.xyz;
	float side = abs(p.x);
	float px = max(fwidth(p.y), 0.0004);                          // metres to a pixel: fine lines fade out with distance
	float near = 1.0 - smoothstep(0.004, 0.011, px);
	vec3 c = vec3(0.5);
	float rough = 0.85;
	float shine = 0.25;
	float dark = 1.0;                                             // the shade between things that touch
	// On the head: x to the left, y up and z out of the face from the middle of the skull.
	vec3 h = (p - vec3(0.0, 1.654, 0.016)) / (size < 0.97 ? 1.01 : 1.0);

	if (piece == 0 || piece == 9 || piece == 7) {
		c = skin;
		rough = 0.62;
		shine = 0.32;
		if (piece == 0) {
			float front = smoothstep(0.045, 0.070, h.z);
			vec2 f = vec2(abs(h.x), h.y);
			float mouth;
			c = face(h, skin, hair, eyes, lips, age, joy, near, dark, mouth);
			// What grows on it.
			float jaw = smoothstep(-0.026, -0.042, h.y + 0.30 * max(0.0, 0.050 - h.z)) * smoothstep(-0.128, -0.112, h.y) * smoothstep(-0.010, 0.010, h.z);
			jaw *= 1.0 - 0.85 * mouth;
			vec3 grown = mix(hair, vec3(0.62, 0.60, 0.57), age * 0.6);
			float bristle = 0.75 + 0.5 * noise(vec2(atan(h.x, h.z) * 60.0, h.y * 420.0));
			c = mix(c, grown * bristle, clamp(jaw * beard, 0.0, 0.94));
			float lip = spot(vec2(f.x, h.y + 0.0475 + 9.0 * f.x * f.x), vec2(0.0), vec2(0.034, 0.0085), 0.25) * smoothstep(0.070, 0.085, h.z);
			c = mix(c, grown * bristle, lip * moustache);
			// A bare crown with a rim of hair.
			float rim = smoothstep(0.052, 0.036, h.y) * smoothstep(-0.050, -0.030, h.y) * smoothstep(0.022, 0.002, h.z);
			c = mix(c, grown * bristle, bald * rim * 0.95);
			shine += 0.25 * bald * smoothstep(0.05, 0.09, h.y);
			if (weave == 3 && p.y < 1.531 - 0.10 * p.z) {
				// The white stock a jockey wears under the silks.
				c = vec3(0.84, 0.82, 0.78) * (1.0 - 0.16 * near * smoothstep(0.35, 0.10, abs(fract(p.y / 0.0125) - 0.5)));
				rough = 0.85;
				shine = 0.2;
			}
		} else if (piece == 9 && gloves)
			c = vec3(0.13, 0.085, 0.055);
		else if (piece == 9)
			c = mix(c, c * vec3(1.03, 0.76, 0.68), 0.45);
	} else if (piece <= 3) {
		vec3 grown = mix(hair, vec3(0.60, 0.58, 0.55), age * age * 0.9);
		float strand = noise(vec2(atan(h.x, h.z) * 26.0, h.y * 24.0)) * 0.55 + noise(vec2(atan(h.x, h.z) * 90.0, h.y * 30.0)) * 0.45;
		c = grown * mix(1.0, 0.70 + 0.62 * strand, 0.35 + 0.65 * near);
		rough = 0.50;
		shine = 0.42;
	} else if (piece == 4) {
		// Along an arm the cloth runs with the arm, which is held out by 40 degrees.
		vec2 d = vec2(0.6428, -0.7660);
		vec2 out_ = vec2(side - 0.176, p.y - 1.414);
		float down = dot(out_, d);
		// The sleeve is set in at the armhole, from the top of the shoulder to the armpit.
		float hole = side - mix(0.198, 0.156, smoothstep(1.275, 1.345, p.y));
		bool arm = hole > 0.0;
		vec2 at = arm ? vec2(down, atan(dot(out_, vec2(0.7660, 0.6428)), p.z + 0.02) * 0.055) : vec2(p.y, p.x);
		c = shirt;
		if (weave == 1) {
			// Two bands of thread over each other, darkest where they cross.
			vec2 band_ = smoothstep(vec2(0.18), vec2(0.30), abs(fract(at / 0.042) - 0.5));
			c = mix(shirt, thread, (1.0 - band_.x) * 0.5 + (1.0 - band_.y) * 0.5);
			c = mix(c, mix(shirt, thread, 0.5), smoothstep(0.012, 0.030, px));
		} else if (weave == 2)
			c = mix(shirt, thread, smoothstep(0.32, 0.38, abs(fract(at.y / 0.022) - 0.5)) * (1.0 - smoothstep(0.006, 0.016, px)) + 0.3 * smoothstep(0.006, 0.016, px));
		else if (weave == 3) {
			// Laid out as on the rider in the saddle: from the breast bone round by the left, and from the belt to the collar.
			vec2 body = vec2(fract(atan(p.x, p.z) / TAU + 1.0), (p.y - 1.0) / 0.47);
			vec2 sleeve = vec2(0.5 + atan(p.z, dot(out_, vec2(0.7660, 0.6428))) / TAU, down / 0.52);
			c = arm ? silk_sleeve(sleeve, sleeves, sleeve_main, sleeve_second) : silk_body(body, pattern, main_colour, second_colour);
			NORMAL = creased(NORMAL, VERTEX, 0.0095 * silk_folds(arm ? sleeve : body, arm) * (1.0 - smoothstep(0.005, 0.014, px)));
			c *= 1.0 - 0.30 * near * smoothstep(0.0016, 0.0006, abs(hole)) * step(1.28, p.y);
			rough = 0.42;
			shine = 0.45;
		}
		if (weave != 3) {
			// The front edge with its buttons.
			float edge = line(p.x, -0.014, 0.0006, 0.0012) * step(0.0, p.z);
			float button = 1.0 - smoothstep(0.0042, 0.0056, length(vec2(p.x, mod(p.y + 0.01, 0.085) - 0.042)));
			c *= 1.0 - 0.35 * edge * near;
			c = mix(c, vec3(0.82, 0.80, 0.74), button * near * step(0.0, p.z));
		}
		dark *= mix(0.72, 1.0, smoothstep(0.0, 0.10, length(vec2(side - 0.135, (p.y - 1.30) * 0.6))));       // the armpit
	} else if (piece == 5) {
		c = legs;
		float grain = noise(vec2(p.x + p.z, p.y) * vec2(900.0, 160.0));
		c *= 0.94 + 0.12 * grain * near;
		c *= 1.0 + 0.16 * smoothstep(0.10, 0.0, length(vec2(side - 0.096, (p.y - 0.62) * 0.35))) * step(0.0, p.z);     // worn at the thigh
		// Seams down the outside, the fly and the pockets.
		float seam = line(p.z, -0.004, 0.0008, 0.0014) * step(0.13, side) + line(p.x, 0.0, 0.0008, 0.0014) * step(0.90, p.y) * step(0.0, p.z);
		seam += line(p.y, 0.985 - (side - 0.07) * 0.75, 0.0008, 0.0014) * step(0.07, side) * step(side, 0.15) * step(0.02, p.z);
		c *= 1.0 - 0.32 * clamp(seam, 0.0, 1.0) * near;
		if (p.y > 0.998) {
			bool buckle = side < 0.022 && p.z > 0.0;
			c = buckle ? vec3(0.62, 0.50, 0.28) : shoes * 0.8;
			rough = buckle ? 0.3 : 0.5;
			shine = buckle ? 0.7 : 0.4;
		}
		if (boots && p.y < 0.43 + 0.02 * p.z) {
			c = shoes * (0.9 + 0.2 * smoothstep(0.1, 0.4, p.y));
			c *= 1.0 - 0.4 * line(p.y, 0.415 + 0.02 * p.z, 0.004, 0.003);
			rough = 0.34;
			shine = 0.5;
		}
		dark *= mix(0.55, 1.0, smoothstep(0.0, 0.055, side + max(0.0, 0.80 - p.y) * 0.12));                       // between the legs
	} else if (piece == 6) {
		c = legs;
		float pleat = 0.5 + 0.5 * cos(atan(p.x, p.z) * 10.0);
		dark *= mix(1.0, 0.74 + 0.26 * pleat, smoothstep(0.95, 0.60, p.y));
		if (tweed)
			c *= 0.86 + 0.28 * noise(p.xy * 340.0 + p.z * 200.0);
	} else if (piece == 8) {
		c = p.y < 0.012 ? shoes * 0.35 : shoes;
		rough = 0.36;
		shine = 0.5;
	} else if (piece == 10 || piece == 11) {
		c = coat;
		float front = step(0.0, p.z);
		if (tweed) {
			float knit = noise(vec2(p.x + p.z, p.y) * 420.0) * 0.6 + noise(vec2(p.x - p.z, p.y) * 170.0) * 0.4;
			c *= 0.80 + 0.40 * knit * (0.35 + 0.65 * near) + 0.20 * (1.0 - near) * 0.65;
		}
		if (piece == 10) {
			// Quilted in bands, and zipped.
			float quilt = abs(fract((p.y - 0.89) / 0.074) - 0.5);
			dark *= mix(1.0, 0.70 + 0.30 * smoothstep(0.5, 0.36, quilt), 0.45 + 0.55 * near);
			c = mix(c, vec3(0.30, 0.30, 0.30), line(p.x, 0.0, 0.0030, 0.0012) * front * step(p.y, 1.31));
		} else {
			float button = 1.0 - smoothstep(0.0072, 0.0088, length(vec2(p.x - 0.008, abs(p.y - 1.045) - 0.050)));
			c = mix(c, coat * 0.35, button * front);
			float flap = line(p.y, 0.985 + (side - 0.1) * 0.06, 0.0012, 0.0016) * step(0.070, side) * step(side, 0.150) * front;
			flap += line(p.y, 1.300 + (p.x - 0.1) * 0.10, 0.0010, 0.0016) * step(0.075, p.x) * step(p.x, 0.135) * front;
			c *= 1.0 - 0.45 * clamp(flap, 0.0, 1.0);
			// The turned-back edge, with its notch below the collar.
			float up = clamp((p.y - 1.110) / 0.375, 0.0, 1.0);
			float inner = (size < 0.97 ? 0.066 : 0.080) * pow(smoothstep(0.0, 1.0, up), 0.8);
			float broad = up < 0.62 ? mix(0.012, 0.050, smoothstep(0.0, 0.55, up)) : up < 0.72 ? mix(0.050, 0.028, (up - 0.62) / 0.10) : 0.032;
			float fold = step(1.112, p.y) * front;
			c *= 1.0 - 0.50 * fold * line(side, inner + broad, 0.0012, 0.0026);
			c *= 1.0 + 0.10 * fold * step(side, inner + broad);
		}
		dark *= mix(0.68, 1.0, smoothstep(0.0, 0.10, length(vec2(side - 0.140, (p.y - 1.30) * 0.6))));
	} else if (piece == 12) {
		c = mix(band, band * 0.55 + vec3(0.20), smoothstep(0.30, 0.36, abs(fract((p.x + p.y) / 0.034) - 0.5)) * near);
		rough = 0.5;
	} else if (piece == 17) {
		c = hat;
		rough = 0.24;
		shine = 0.55;
		c = mix(c, vec3(0.02), step(h.y, 0.030) * step(length(h.xz), 0.200) * 0.75);
	} else if (piece == 18) {
		// The silk over a jockey's helmet, as in the saddle (rider.gdshader): the panels, the button on top and the peak.
		vec3 at = h - vec3(0.0, 0.030, -0.008);
		vec2 around = vec2(at.x, -at.z);
		float up = atan(at.y - 0.05 * at.z, length(around)) / (0.5 * PI);
		bool button = length(around) < 0.022;
		bool peak = at.z > 0.100 && up < 0.42;
		c = button ? cap_second : peak ? cap_main : silk_cap(vec2(atan(around.x, around.y) / TAU + 0.5, clamp(up, 0.0, 1.0)), cap, cap_main, cap_second);
		// The seams where the panels meet under the button.
		float panel = abs(fract(atan(around.x, around.y) / TAU * 4.0) - 0.5) * length(around);
		c *= 1.0 - 0.22 * near * smoothstep(0.0022, 0.0008, panel) * step(0.02, at.y) * float(!button);
		rough = 0.38;
		shine = 0.5;
	} else if (piece == 19) {
		// Dark glass in a black rim; the straps are cloth.
		bool glass = h.y > 0.060 && h.z > 0.030;
		c = glass ? mix(vec3(0.020, 0.022, 0.028), vec3(0.10, 0.12, 0.15), smoothstep(0.075, 0.115, h.y)) : vec3(0.030, 0.029, 0.032);
		rough = glass ? 0.10 : 0.7;
		shine = glass ? 0.8 : 0.25;
	} else if (piece >= 13) {
		c = hat;
		if (piece == 13)
			c *= 0.76 + 0.44 * noise(vec2(h.x * 1.0 + h.z, h.y - h.z) * 330.0) * (0.4 + 0.6 * near);
		if (piece == 14 && weave == 3 && h.y > 0.047) {
			vec2 around = vec2(h.x, -h.z);
			c = silk_cap(vec2(atan(around.x, around.y) / TAU + 0.5, clamp((h.y - 0.03) / 0.115, 0.0, 1.0)), cap, cap_main, cap_second);
		} else if (piece == 14) {
			float panel = abs(fract(atan(h.x, h.z) / TAU * 6.0 + 0.5) - 0.5);
			c *= 1.0 - 0.25 * near * (1.0 - smoothstep(0.02, 0.05, panel)) * step(0.05, h.y);
		}
		if (piece == 15 || piece == 16) {
			float ribbon = step(0.0465, h.y) * step(h.y, 0.071) * step(length(h.xz), 0.128);
			c = mix(c, band, ribbon);
			if (piece == 16) {
				// Straw, and the flowers on its side.
				bool flower = h.x > 0.070 && h.y > 0.048 && length(vec2(h.x - 0.092, h.y - 0.070)) < 0.036 && length(h.xz) > 0.098;
				c = flower ? mix(band, vec3(0.92, 0.88, 0.80), step(0.0, h.z - 0.002) * 0.75) : c * (0.88 + 0.24 * noise(vec2(length(h.xz) * 520.0, atan(h.x, h.z) * 40.0)) * near);
			}
		}
		dark *= 1.0;
	}
	if (piece != 0 && piece != 9 && piece < 17)
		dark *= 0.90 + 0.10 * smoothstep(0.0, 0.5, p.y);
	float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = c * dark * mix(1.0, 0.78, wet) * (1.0 + 0.22 * edge);
	ROUGHNESS = mix(rough, rough * 0.55, wet);
	SPECULAR = shine;
	RIM = 0.15;
	RIM_TINT = 0.6;
}
