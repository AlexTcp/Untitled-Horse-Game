shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;

// The night at the window of the trophy room: the barn over there with its lamp on, and snow.

#include "res://game/Figures/noise.gdshaderinc"

uniform float time = 0.0;

varying vec2 at; // metres, from the middle of the sill

void vertex() {
	at = VERTEX.xy;
}

float hill(float x, float far) {
	return 0.10 * noise(vec2(x * 1.4 + far * 9.0, far)) + 0.045 * noise(vec2(x * 4.0 + far * 3.0, far + 5.0));
}

// A fir with snow on it: 1 inside.
float fir(vec2 p, float high) {
	float y = p.y / high;
	float tiers = 0.30 * (1.0 - y) * (0.72 + 0.45 * fract(y * 5.0 + 0.02)) * high;
	return step(0.0, y) * step(y, 1.0) * smoothstep(0.006, -0.002, abs(p.x) - tiers);
}

float flakes(vec2 p, float size, float fall, float seed) {
	p.y += time * fall;
	p.x += 0.35 * size * sin(time * 0.6 + p.y * 2.0 + seed) + time * fall * 0.18;
	vec2 cell = floor(p / size);
	vec2 spot = (vec2(hash(cell + seed), hash(cell + seed + 31.0)) - 0.5) * 0.7;
	float d = length(fract(p / size) - 0.5 - spot);
	return smoothstep(0.11, 0.03, d) * step(0.35, hash(cell + seed + 77.0));
}

void fragment() {
	vec2 p = at;
	vec3 color = mix(vec3(0.115, 0.165, 0.270), vec3(0.022, 0.040, 0.092), smoothstep(0.50, 1.55, p.y));
	// The moon behind thin cloud.
	float moon = length((p - vec2(-0.16, 1.34)) * vec2(1.0, 1.0));
	float cloud = noise(p * vec2(2.2, 5.0) + vec2(time * 0.010, 0.0)) * 0.6 + noise(p * vec2(6.0, 14.0)) * 0.4;
	color += vec3(0.30, 0.38, 0.52) * (0.50 * exp(-moon * moon * 9.0) + 0.9 * smoothstep(0.076, 0.066, moon)) * (0.45 + 0.75 * cloud);
	// Hills, and the wood before them.
	color = mix(color, vec3(0.060, 0.092, 0.160), smoothstep(0.006, -0.006, p.y - 0.63 - hill(p.x, 1.0)));
	color = mix(color, vec3(0.034, 0.055, 0.098), smoothstep(0.010, -0.004, p.y - 0.555 - 0.6 * hill(p.x * 1.6 + 4.0, 2.0) - 0.035 * noise(vec2(p.x * 60.0, 2.0))));
	// Snow on the ground, brighter toward the lamp.
	float ground = 0.50 + 0.05 * sin(p.x * 2.1 + 1.0);
	float drift = 0.5 + 0.5 * noise(p * vec2(4.0, 22.0));
	vec3 snow = mix(vec3(0.150, 0.205, 0.320), vec3(0.095, 0.135, 0.225), smoothstep(0.10, 0.50, p.y)) * (0.85 + 0.35 * drift);
	color = mix(color, snow, smoothstep(0.004, -0.004, p.y - ground));
	// The barn.
	vec2 b = p - vec2(0.21, ground - 0.015);
	float wall = step(abs(b.x), 0.25) * step(0.0, b.y) * step(b.y, 0.155);
	color = mix(color, vec3(0.062, 0.030, 0.034), wall);
	float roof = step(0.150, b.y) * step(b.y, 0.285) * smoothstep(0.004, 0.0, abs(b.x) - 0.285 + (b.y - 0.150) * 0.62);
	color = mix(color, vec3(0.215, 0.275, 0.400) * (0.9 + 0.2 * drift), roof);
	vec2 w = vec2(abs(b.x) - 0.150, b.y - 0.088);
	float lit = step(abs(w.x), 0.034) * step(abs(w.y), 0.036) * (1.0 - 0.75 * step(abs(w.x), 0.004)) * (1.0 - 0.75 * step(abs(w.y), 0.004));
	color = mix(color, vec3(1.0, 0.46, 0.12) * 1.7, lit);
	float door = step(abs(b.x), 0.045) * step(b.y, 0.115) * step(0.0, b.y);
	color = mix(color, vec3(0.95, 0.40, 0.10) * 1.1, door);
	float lamp = length((b - vec2(0.0, 0.140)) * vec2(1.0, 1.0));
	color += vec3(1.0, 0.45, 0.12) * (0.30 * exp(-lamp * lamp * 120.0) + 0.9 * smoothstep(0.012, 0.004, lamp));
	// What falls out of its door on the snow.
	float pool = step(p.y, ground) * exp(-pow((p.x - 0.21) / (0.09 + 0.9 * (ground - p.y)), 2.0)) * exp(-(ground - p.y) * 7.0);
	color += vec3(0.95, 0.42, 0.13) * 0.55 * pool;
	// Firs, near ones darker.
	float tree = max(max(fir(p - vec2(-0.36, 0.42), 0.52), fir(p - vec2(0.62, 0.40), 0.60)), fir(p - vec2(-0.55, 0.36), 0.74));
	float capped = noise(vec2(p.x * 34.0, p.y * 60.0)) * 0.6 + 0.6 * smoothstep(0.55, 0.95, fract((p.y - 0.40) * 9.0));
	color = mix(color, mix(vec3(0.018, 0.034, 0.055), vec3(0.200, 0.255, 0.370), smoothstep(0.62, 0.80, capped)), tree);
	// The fence of the paddock.
	float rails = max(step(abs(p.y - 0.225 - 0.02 * p.x), 0.0075), step(abs(p.y - 0.300 - 0.02 * p.x), 0.0075));
	float posts = step(abs(fract(p.x / 0.27 + 0.3) - 0.5) * 0.27, 0.011) * step(0.130, p.y) * step(p.y, 0.345);
	color = mix(color, vec3(0.034, 0.042, 0.066), max(rails, posts));
	color = mix(color, vec3(0.230, 0.290, 0.415), step(abs(p.y - 0.311 - 0.02 * p.x), 0.0045));
	// Snow, in three depths.
	color += vec3(0.42, 0.50, 0.64) * (0.35 * flakes(p, 0.045, 0.075, 3.0) + 0.6 * flakes(p, 0.085, 0.125, 11.0) + 0.9 * flakes(p, 0.170, 0.190, 23.0));
	// The room shows a little in the glass.
	color += vec3(0.085, 0.036, 0.012) * exp(-dot(p - vec2(-0.42, 0.30), p - vec2(-0.42, 0.30)) * 5.0);
	ALBEDO = color * color * 1.1 + color * 0.95;
}
