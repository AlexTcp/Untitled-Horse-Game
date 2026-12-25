shader_type spatial;
// One horse, all of it: coat, mane and tail, hooves and eyes. Coats.cs picks the colours from the horse's look.
// COLOR.r is the points of a bay, .g how open a place is to the sky, .b where dapples and roan hairs grow. UV maps the
// face for its markings, UV2 the legs for their socks. CUSTOM0 is the place on the skin at rest, and in w the piece.

uniform vec3 body : source_color;
uniform vec3 points : source_color;
uniform vec3 muzzle : source_color;
uniform vec3 hair : source_color;
uniform vec3 flank : source_color;          // the softer colour inside the legs and along the belly
uniform float flank_share = 0.0;
uniform float sooty = 0.0;                  // darker along the top line
uniform float dapple = 0.0;
uniform float roan = 0.0;                   // share of white hairs on the body
uniform float gloss = 0.5;
uniform int face = 0;                       // HorseLook.Face
uniform float face_size = 0.5;
uniform vec4 socks = vec4(0.0);             // how far up each leg the white goes
uniform float wet = 0.0;
uniform float mud = 0.0;

varying vec4 rest;                          // CUSTOM0

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 345.45));
	p += dot(p, p + 34.345);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

// Distance to the nearest of some scattered points, one to a square.
float scattered(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	float near = 1.0;
	for (int y = -1; y <= 1; y++)
		for (int x = -1; x <= 1; x++) {
			vec2 c = vec2(float(x), float(y));
			vec2 at = c + 0.2 + 0.6 * vec2(hash(i + c), hash(i + c + 17.3)) - f;
			near = min(near, dot(at, at));
		}
	return sqrt(near);
}

// How much of the face is white here. `v` runs from the poll to the lip, `u` across it with 0.5 in the middle.
float marking(vec2 uv) {
	if (face == 0 || uv.x > 1.5)
		return 0.0;
	float edge = 0.035 * (noise(uv * vec2(9.0, 14.0)) - 0.5) + 0.02 * (noise(uv * vec2(34.0, 60.0)) - 0.5);
	float u = abs(uv.x - 0.5 + 0.03 * (noise(vec2(uv.y * 5.0, 3.0)) - 0.5)) + edge;
	float v = uv.y;
	vec2 star = vec2(u / (0.10 + 0.13 * face_size), (v - 0.24) / (0.055 + 0.055 * face_size));
	float white = 0.0;
	if (face == 1 || face >= 3)
		white = 1.0 - smoothstep(0.85, 1.05, abs(star.x) + abs(star.y) * 0.9 + 0.25 * length(star));
	if (face == 2 || face == 3) {
		vec2 snip = vec2(u / (0.07 + 0.09 * face_size), (v - 0.90) / 0.06);
		white = max(white, 1.0 - smoothstep(0.8, 1.05, length(snip)));
	}
	if (face == 4)          // a strip: from the star down the nose, narrow
		white = max(white, (1.0 - smoothstep(0.8, 1.1, u / mix(0.045 + 0.04 * face_size, 0.03, v))) * step(0.22, v) * (1.0 - smoothstep(0.80, 0.86, v)));
	if (face == 5) {        // a blaze: broad from the forehead to the lip
		float wide = (0.13 + 0.15 * face_size) * (0.75 + 0.35 * smoothstep(0.35, 0.15, v) + 0.5 * smoothstep(0.7, 0.95, v));
		white = (1.0 - smoothstep(0.88, 1.06, u / wide)) * smoothstep(0.12, 0.17, v);
	}
	return white;
}

void vertex() {
	rest = CUSTOM0;
}

void fragment() {
	int piece = int(rest.w + 0.5);
	vec3 skin = rest.xyz;
	float open = COLOR.g;
	float detail = 1.0 - smoothstep(0.003, 0.012, fwidth(skin.y) + fwidth(skin.z));      // small things fade out before they shimmer
	vec3 c;
	float rough = 0.6;
	float shine = 0.35;
	if (piece == 0) {
		float broad = noise(skin.zy * 3.1 + 5.0) - 0.5;
		c = body * (1.0 + 0.16 * broad);
		float top = smoothstep(1.15, 1.62, skin.y - 0.25 * max(0.0, skin.z - 0.5)) * (1.0 - smoothstep(0.7, 1.1, skin.z));
		c = mix(c, points, sooty * top * 0.55);
		c = mix(c, flank, flank_share * smoothstep(0.95, 0.45, open));
		if (dapple > 0.0) {
			vec2 p = skin.zy * 12.5 + 0.7 * vec2(noise(skin.zy * 6.0), noise(skin.zy * 6.0 + 9.0));
			float spot = 1.0 - smoothstep(0.18, 0.62, scattered(p));
			float net = mix(-1.0, 1.0, spot);
			c *= 1.0 + dapple * COLOR.b * (0.20 * net);
		}
		if (roan > 0.0) {
			// White hairs all through the body, thinning out toward the head, the legs and the top of the tail.
			float grown = smoothstep(0.72, 1.12, skin.y) * smoothstep(1.02, 0.42, skin.z + 0.35 * (skin.y - 1.3)) * smoothstep(-1.02, -0.72, skin.z);
			float hairs = mix(0.5, noise(skin.zy * vec2(230.0, 130.0)), detail);
			float patch = noise(skin.zy * 7.0) - 0.5;
			c = mix(c, vec3(0.50, 0.46, 0.46), roan * grown * clamp(0.80 + 0.8 * (hairs - 0.5) + 0.45 * patch, 0.0, 1.0));
		}
		bool nose = skin.z > 1.2 && skin.y < 1.85;
		c = mix(c, nose ? muzzle : points, smoothstep(0.08, 0.80, COLOR.r));
		// White: its skin shows pink round the lips.
		float white = marking(UV);
		int leg = int(UV2.x + 0.5);
		if (leg > 0) {
			float top_of_sock = socks[leg - 1];
			float ragged = 0.05 * (noise(vec2(atan(skin.x - sign(skin.x) * 0.125, skin.z) * 2.0, float(leg) * 7.0)) - 0.5) + 0.03 * (noise(skin.xz * 160.0) - 0.5);
			white = max(white, step(0.001, top_of_sock) * (1.0 - smoothstep(-0.03, 0.03, UV2.y - top_of_sock + ragged)));
		}
		vec3 snow = mix(vec3(0.83, 0.80, 0.75), vec3(0.74, 0.50, 0.44), smoothstep(0.90, 0.98, UV.y) * step(UV.x, 1.5));
		c = mix(c, snow, white);
		rough = mix(0.62, 0.40, gloss);
		shine = mix(0.25, 0.55, gloss);
	} else if (piece == 1) {
		float strand = noise(vec2((skin.z + skin.x * 1.7 - skin.y * 0.25) * 95.0, skin.y * 7.0));
		c = hair * mix(1.0, 0.72 + 0.56 * strand, 0.4 + 0.6 * detail);
		rough = 0.5;
	} else if (piece == 2) {
		int leg = int(UV2.x + 0.5);
		bool pale = leg > 0 && socks[leg - 1] > 0.0;
		c = pale ? vec3(0.42, 0.34, 0.26) : vec3(0.075, 0.066, 0.060);
		rough = 0.45;
	} else {
		// Dark brown and moist. More shine than this mirrors the whole sky, and the eye turns pale blue.
		c = vec3(0.030, 0.014, 0.008);
		rough = 0.16;
		shine = 0.22;
	}
	if (mud > 0.0 && piece < 3) {
		// Thrown up from below and in front: legs, belly and chest first, then in spots everywhere.
		float reach = smoothstep(1.5, 0.35, skin.y) + 0.5 * smoothstep(0.5, 1.3, skin.z);
		float spots = noise(skin.zy * 26.0) * 0.6 + noise(skin.zy * 71.0) * 0.4;
		c = mix(c, vec3(0.115, 0.075, 0.048), smoothstep(1.02, 0.90, spots + (1.0 - mud * reach) * 0.75) * 0.9);
	}
	c *= mix(1.0, 0.66, wet);
	// The short hair catches light along the edge of the form.
	float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = c * (1.0 + 0.45 * edge) * mix(vec3(0.62, 0.55, 0.55), vec3(1.0), open);
	ROUGHNESS = mix(rough, rough * 0.55, wet);
	SPECULAR = mix(shine, 0.7, wet);
	RIM = piece < 2 ? 0.22 : 0.0;
	RIM_TINT = 0.7;
	AO = mix(0.35, 1.0, open);
	AO_LIGHT_AFFECT = 0.35;
}
