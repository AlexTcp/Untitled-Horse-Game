shader_type spatial;
// One horse, all of it: coat, mane and tail, hooves and eyes. Coats.cs picks the colours from the horse's look.
// COLOR.r is the points of a bay, .g how open a place is to the sky, .b where dapples and roan hairs grow. UV maps the
// face for its markings, UV2 the legs for their socks. CUSTOM0 is the place on the skin at rest, and in w the piece.
// The tangent is the way the hair lies; CUSTOM1 says how it and the binormal lie at rest (JoinedMesh.cs), so that the
// muscles, drawn from the side in horse_relief.png, turn with the skin.

#include "noise.gdshaderinc"

uniform sampler2D relief : filter_linear_mipmap_anisotropic, repeat_disable;
uniform float muscle = 1.0;                 // how far the muscles stand out: a fit horse 1
uniform vec3 body : source_color;
uniform vec3 points : source_color;
uniform vec3 muzzle : source_color;
uniform vec3 hair : source_color;
uniform vec3 flank : source_color;          // the softer colour inside the legs and along the belly
uniform vec3 sheen : source_color = vec3(1.0);          // what the coat turns the light into
uniform float flank_share = 0.0;
uniform float sooty = 0.0;                  // darker along the top line
uniform float dapple = 0.0;
uniform float bloom = 0.0;                  // the pale dapples of a coat in full health
uniform float roan = 0.0;                   // share of white hairs on the body
uniform float flecks = 0.0;                 // a white grey's brown specks
uniform float gloss = 0.5;
uniform int face = 0;                       // HorseLook.Face
uniform float face_size = 0.5;
uniform vec4 socks = vec4(0.0);             // how far up each leg the white goes
uniform vec4 own = vec4(0.5);               // four numbers of its own, for the shape of its white
uniform vec4 frame = vec4(0.0);             // quarters, shoulder and arm, crest of the neck, belly: metres more or less than the model
uniform float profile = 0.0;                // the line of the face: hollow below 0, arched above
uniform float wet = 0.0;
uniform float mud = 0.0;
uniform vec3 mud_colour : source_color = vec3(0.37, 0.29, 0.22);

varying vec4 rest;                          // CUSTOM0
varying vec4 lie;                           // CUSTOM1
varying vec3 along;                         // the way of the hair, and the way across it, for the light
varying vec3 across;
varying vec3 gleam;                         // strength of the narrow shine, of the coat's own sheen, and of the light through the edge

// Distance to the nearest of some scattered points, one to a square.
float scattered(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	float near = 1.0;
	for (int y = -1; y <= 1; y++)
		for (int x = -1; x <= 1; x++) {
			vec2 c = vec2(float(x), float(y));
			vec2 at = c + 0.2 + 0.6 * vec2(hash(i + c), hash(i + c + 17.0)) - f;
			near = min(near, dot(at, at));
		}
	return sqrt(near);
}

// How much of the face is white here. `v` runs from the poll to the lip, `u` across it with 0.5 in the middle.
float marking(vec2 uv) {
	if (face == 0 || uv.x > 1.5)
		return 0.0;
	float edge = 0.045 * (noise(uv * vec2(9.0, 14.0) + own.xy * 40.0) - 0.5) + 0.02 * (noise(uv * vec2(34.0, 60.0)) - 0.5);
	float v = uv.y;
	// No white sits quite in the middle, and none runs quite straight.
	float bend = (own.x - 0.5) * 0.14 * smoothstep(0.25, 0.95, v) + (own.y - 0.5) * 0.05 + 0.05 * (noise(vec2(v * 4.0, own.z * 30.0)) - 0.5);
	float across_face = uv.x - 0.5 + bend;
	float u = abs(across_face) + edge;
	vec2 star = vec2(u / (0.10 + 0.14 * face_size), (v - 0.235 - 0.02 * own.z) / (0.055 + 0.06 * face_size));
	float white = 0.0;
	if (face == 1 || face >= 3) {
		float diamond = abs(star.x) + abs(star.y) * 0.9 + 0.25 * length(star);
		float round_ = 1.12 * length(star * vec2(1.0, 0.9));
		float moon = max(1.05 * length(star), 1.55 - 1.15 * length(star - vec2(sign(across_face) * -0.55 * sign(own.x - 0.5), -0.55)));
		float drop = max(length(star * vec2(1.15 + 0.5 * star.y, 0.8)), abs(star.x) + 0.55 * star.y);
		float shape = own.y < 0.35 ? diamond : own.y < 0.6 ? round_ : own.y < 0.8 ? drop : moon;
		white = 1.0 - smoothstep(0.85, 1.05, shape);
	}
	if (face == 2 || face == 3) {
		vec2 snip = vec2((u + (own.w - 0.5) * 0.10 * sign(across_face)) / (0.06 + 0.10 * face_size), (v - 0.90) / (0.05 + 0.03 * own.z));
		white = max(white, 1.0 - smoothstep(0.8, 1.05, length(snip)));
	}
	if (face == 4) {        // a strip: from the star down the nose, narrow, sometimes broken
		float line = (1.0 - smoothstep(0.8, 1.1, u / mix(0.045 + 0.045 * face_size, 0.028 + 0.02 * own.w, v))) * step(0.22, v) * (1.0 - smoothstep(0.76 + 0.08 * own.z, 0.84 + 0.08 * own.z, v));
		if (own.w < 0.35)
			line *= 1.0 - smoothstep(0.06, 0.03, abs(v - 0.44 - 0.12 * own.x) + 0.3 * edge);
		white = max(white, line);
	}
	if (face == 5) {        // a blaze: broad from the forehead to the lip
		float wide = (0.13 + 0.17 * face_size) * (0.75 + 0.35 * smoothstep(0.35, 0.15, v) + (0.15 + 0.8 * own.z) * smoothstep(0.7, 0.95, v));
		white = (1.0 - smoothstep(0.88, 1.06, u / wide)) * smoothstep(0.12, 0.17, v);
	}
	return white;
}

// A soft bump on the side view: 1 at `at`, 0 beyond `far`.
float around(vec3 p, vec2 at, vec2 far) {
	return smoothstep(1.0, 0.0, length((p.zy - at) / far));
}

void vertex() {
	rest = CUSTOM0;
	lie = CUSTOM1;
	int part = int(CUSTOM0.w + 0.5);
	vec3 p = CUSTOM0.xyz;
	float crest = frame.z * around(p, vec2(0.82, 1.62), vec2(0.36, 0.30)) * (0.45 + 0.55 * smoothstep(1.45, 1.75, p.y - 0.4 * (p.z - 0.8)));
	if (part == 0) {
		float out_ = frame.x * max(around(p, vec2(-0.57, 1.26), vec2(0.30, 0.42)), 0.8 * around(p, vec2(-0.60, 0.84), vec2(0.17, 0.22)))
			+ frame.y * max(around(p, vec2(0.50, 1.10), vec2(0.17, 0.24)), 0.7 * around(p, vec2(0.52, 0.80), vec2(0.13, 0.22)))
			+ crest
			+ profile * around(p, vec2(1.375, 1.695), vec2(0.17, 0.17)) * smoothstep(0.25, 0.75, abs(NORMAL.z) + abs(NORMAL.y)) * step(1.3, p.z + 0.5 * (p.y - 1.6));
		VERTEX += NORMAL * out_;
		VERTEX.y += frame.w * smoothstep(1.12, 0.90, p.y) * smoothstep(-0.42, -0.10, p.z) * smoothstep(0.30, 0.05, p.z);
	} else if (part == 1 && p.z > 0.0) {
		// The mane lies on a neck that may be fuller than the model's.
		VERTEX += NORMAL * (crest + 0.004 * smoothstep(1.16, 1.02, p.z));
	}
}

void fragment() {
	int piece = int(rest.w + 0.5);
	vec3 skin = rest.xyz;
	float open = COLOR.g;
	float detail = 1.0 - smoothstep(0.003, 0.012, fwidth(skin.y) + fwidth(skin.z));      // small things fade out before they shimmer
	vec3 c;
	vec3 n = NORMAL;
	float rough = 0.6;
	gleam = vec3(0.0);
	along = TANGENT;
	across = BINORMAL;
	if (piece == 0) {
		vec4 map = texture(relief, vec2((skin.z + 1.0) / 2.75, (2.2 - skin.y) / 2.2));
		float side = smoothstep(0.12, 0.60, abs(lie.x * lie.w - lie.y * lie.z));          // how far the skin looks to the side
		vec2 slope = (map.gr - 0.5) * 1.8 * muscle * side;
		n = normalize(n - TANGENT * dot(slope, lie.xy) - BINORMAL * dot(slope, lie.zw));
		float high = (map.b - 0.5) * 2.0 * side * muscle;
		float strand = (map.a - 0.5) * 2.0 * detail * mix(0.4, 1.0, side);

		float broad = noise(skin.zy * 3.1 + 5.0 + own.xy * 9.0) - 0.5;
		c = body * (1.0 + 0.18 * broad);
		float top = smoothstep(1.15, 1.62, skin.y - 0.25 * max(0.0, skin.z - 0.5)) * (1.0 - smoothstep(0.7, 1.1, skin.z));
		c = mix(c, points, sooty * top * 0.55);
		// Paler where the hair is thin: the flank, inside the legs, along the belly and behind the elbow.
		float soft = max(smoothstep(0.95, 0.45, open), 0.75 * around(skin, vec2(-0.24, 1.10), vec2(0.15, 0.17)));
		soft = max(soft, 0.5 * smoothstep(1.06, 0.92, skin.y) * smoothstep(-0.4, -0.2, skin.z) * smoothstep(0.55, 0.35, skin.z));
		c = mix(c, flank, flank_share * soft);
		if (dapple + bloom > 0.0) {
			vec2 p = skin.zy * 17.0 + 2.6 * (vec2(noise(skin.zy * 4.3 + own.zw * 9.0), noise(skin.zy * 4.3 + 9.0)) - 0.5) + own.zw * 31.0;
			float spot = 1.0 - smoothstep(0.12, 0.66, scattered(p) + 0.16 * (noise(p * 2.7) - 0.5));
			float some = smoothstep(0.22, 0.70, noise(skin.zy * 3.1 + own.yx * 17.0)) * COLOR.b;
			c *= 1.0 + dapple * some * 0.42 * (spot - 0.42);
			c *= 1.0 + bloom * some * 0.24 * (spot - 0.35);
		}
		if (roan > 0.0) {
			// White hairs all through the body, thinning out toward the head, the legs and the top of the tail.
			float grown = smoothstep(0.72, 1.12, skin.y) * smoothstep(1.02, 0.42, skin.z + 0.35 * (skin.y - 1.3)) * smoothstep(-1.02, -0.72, skin.z);
			float cloud = noise(skin.zy * 7.0 + own.zw * 21.0) - 0.5;
			c = mix(c, vec3(0.50, 0.46, 0.46), roan * grown * clamp(0.80 + 0.55 * strand + 0.55 * cloud - 0.35 * high, 0.0, 1.0));
		}
		if (flecks > 0.0) {
			float speck = scattered(skin.zy * 74.0 + skin.x * 3.0);
			float some = step(1.0 - 0.55 * flecks, hash(floor(skin.zy * 74.0 + skin.x * 3.0) + 5.0));
			c = mix(c, vec3(0.24, 0.12, 0.07), 0.75 * some * smoothstep(0.42, 0.22, speck) * smoothstep(0.002, 0.0, fwidth(skin.y) - 0.004));
		}
		bool nose = skin.z > 1.2 && skin.y < 1.85;
		float black = smoothstep(0.08, 0.80, COLOR.r + 0.10 * strand * step(0.05, COLOR.r));
		if (nose) {
			// It darkens slowly down the face to the lips. (Metres from the poll.)
			float down = dot(skin - vec3(0.0, 1.93, 1.15), vec3(0.0, -0.7558, 0.6548));
			black = smoothstep(0.36, 0.565, down + 0.05 * (noise(skin.zy * 31.0 + own.xy * 7.0) - 0.5) + 0.02 * strand);
		}
		c = mix(c, nose ? muzzle : points, black);
		// White: its skin shows pink round the lips.
		float white = marking(UV + vec2(0.012, 0.010) * strand);
		int leg = int(UV2.x + 0.5);
		if (leg > 0) {
			float top_of_sock = socks[leg - 1];
			float turn = atan(skin.x - sign(skin.x) * 0.125, skin.z);
			float ragged = (0.05 + 0.10 * own[leg - 1]) * (noise(vec2(turn * 1.6, float(leg) * 7.0 + own.x * 9.0)) - 0.5) + 0.03 * (noise(skin.xz * 160.0) - 0.5) + 0.03 * strand;
			white = max(white, step(0.001, top_of_sock) * (1.0 - smoothstep(-0.03, 0.03, UV2.y - top_of_sock + ragged)));
			// Dark spots above a white hoof, on some.
			if (own[leg - 1] > 0.6)
				white *= 1.0 - smoothstep(0.42, 0.30, scattered(vec2(turn * 1.3, UV2.y * 9.0) + float(leg))) * smoothstep(0.24, 0.10, UV2.y);
		}
		vec3 snow = mix(vec3(0.83, 0.80, 0.75), vec3(0.74, 0.50, 0.44), smoothstep(0.90, 0.98, UV.y) * step(UV.x, 1.5));
		c = mix(c, snow, white);
		c *= 1.0 + 0.42 * high + 0.13 * strand;
		float live = gloss * (1.0 - 0.5 * white) * (1.0 - 0.35 * black);
		rough = mix(0.46, 0.33, live);
		gleam = vec3(mix(0.35, 1.0, live) * (1.0 + 0.5 * strand), mix(0.45, 1.0, live) * (1.0 + 0.7 * strand), 1.0) * smoothstep(0.1, 0.8, open);
	} else if (piece == 1) {
		// Mane and tail, in locks and strands.
		vec2 p = vec2(dot(skin.yz, lie.zw) + skin.x * 0.8, dot(skin.yz, lie.xy));
		float strand = noise(vec2(p.x * 150.0, p.y * 6.0)) - 0.5, lock_ = noise(vec2(p.x * 34.0, p.y * 3.0) + 7.0) - 0.5;
		c = hair * (1.0 + 0.55 * strand * detail + 0.45 * lock_);
		n = normalize(n + BINORMAL * (0.9 * lock_ + 0.6 * strand * detail));
		rough = 0.34;
		gleam = vec3(0.55, 1.0, 1.2) * (1.0 + 0.8 * strand);
	} else if (piece == 2) {
		int leg = int(UV2.x + 0.5);
		bool pale = leg > 0 && socks[leg - 1] > 0.0;
		c = pale ? vec3(0.42, 0.34, 0.26) : vec3(0.075, 0.066, 0.060);
		c *= 0.85 + 0.3 * noise(vec2(skin.y * 260.0, 1.0)) + 0.12 * (noise(skin.xz * 120.0) - 0.5);
		rough = 0.36;
		gleam = vec3(0.7, 0.0, 0.3);
	} else {
		// The eyeball, in measures of its own: across along the lids, up, and out. A dark brown iris, a pupil that lies on its
		// side, and light that comes in from above and glows in the lower half.
		vec3 ball = (vec3(abs(skin.x), skin.yz) - vec3(0.0740, 1.7537, 1.2366)) / 0.031;
		vec2 at = vec2(dot(ball, vec3(-0.0610, -0.7243, 0.6868)), dot(ball, vec3(-0.2394, 0.6786, 0.6944)));
		float fine = max(fwidth(at.x), fwidth(at.y));
		float iris = 1.0 - smoothstep(0.70 - fine, 0.78 + fine, length(at));
		float pupil = 1.0 - smoothstep(0.85, 1.15 + 3.0 * fine, length(at / vec2(0.44, 0.23)));
		float glow = smoothstep(0.35, -0.55, at.y) * (0.75 + 0.5 * noise(vec2(atan(at.y, at.x) * 9.0, 3.0)));
		c = mix(vec3(0.110, 0.080, 0.066), mix(vec3(0.026, 0.011, 0.006), vec3(0.190, 0.072, 0.022), glow), iris);
		c = mix(c, vec3(0.004, 0.004, 0.006), pupil * iris);
		// The window, or the sky, in it.
		float glint = 1.0 - smoothstep(0.75, 1.15 + 2.0 * fine, length((at - vec2(-0.16, 0.34)) / vec2(0.17, 0.12)));
		c = mix(c, vec3(1.0), glint * smoothstep(0.55, 0.15, fine));
		// More shine than this mirrors the whole sky, and the eye turns pale blue.
		rough = 0.13;
		gleam = vec3(0.8, 0.0, 0.0);
	}
	if (mud > 0.0 && piece < 3) {
		// Thrown up from below and in front: legs, belly and chest first, then in spots everywhere.
		float reach = clamp(0.25 + 0.75 * smoothstep(1.45, 0.45, skin.y) + 0.75 * smoothstep(0.35, 1.20, skin.z), 0.0, 1.1);
		float hit = spattered(skin.zy + skin.x * vec2(1.3, 0.7), mud * reach);
		c = mix(c, mud_colour * (0.8 + 0.4 * noise(skin.zy * 33.0)), hit);
		gleam *= 1.0 - 0.7 * hit;
	}
	c *= mix(1.0, 0.66, wet);
	gleam.x *= mix(1.0, 2.2, wet);
	NORMAL = n;
	// The hair must lie on the skin the relief has bent.
	along = normalize(along - n * dot(along, n));
	across = cross(n, along);
	ALBEDO = c * mix(vec3(0.62, 0.55, 0.55), vec3(1.0), open);
	ROUGHNESS = mix(rough, rough * 0.62, wet);
	SPECULAR = mix(0.25, 0.6, wet);
	AO = mix(0.35, 1.0, open);
	AO_LIGHT_AFFECT = 0.35;
}

// A highlight stretched across the hair: `x` how rough it is along it, `y` across.
float streak(vec3 n, vec3 h, float x, float y) {
	vec3 d = vec3(dot(along, h) / x, dot(across, h) / y, dot(n, h));
	float s = dot(d, d);
	return 1.0 / (PI * x * y * s * s);
}

void light() {
	float nl = dot(NORMAL, LIGHT), nv = clamp(dot(NORMAL, VIEW), 0.08, 1.0);
	float day = clamp(nl, 0.0, 1.0);
	vec3 come = LIGHT_COLOR * ATTENUATION;
	// Short hair lets a little light round the edge of the shadow.
	DIFFUSE_LIGHT += clamp((nl + 0.10) / 1.10, 0.0, 1.0) * come / PI;
	vec3 h = normalize(LIGHT + VIEW);
	float r = ROUGHNESS * ROUGHNESS;
	float seen = 0.25 / (mix(day, 1.0, 0.4) * mix(nv, 1.0, 0.4));
	float narrow = streak(NORMAL, h, r * 0.75, r * 1.9), wide = streak(NORMAL, h, 0.26, 0.42);
	SPECULAR_LIGHT += come * day * seen * (gleam.x * 0.040 * narrow + gleam.y * 0.10 * wide * sheen);
	// Light from behind catches in the hair along the outline.
	SPECULAR_LIGHT += come * gleam.z * 0.055 * pow(1.0 - nv, 3.0) * smoothstep(-0.5, 0.5, nl) * sheen;
}
