shader_type sky;

// What brass and silver see from the mantel: a dark room with two lamps, a window, and the fire on the floor. Nobody else sees it.

uniform float fire = 1.0;

float spot(vec3 d, vec3 at, float wide, float soft) {
	return smoothstep(wide - soft, wide, dot(d, normalize(at)));
}

void sky() {
	vec3 d = EYEDIR;
	vec3 color = mix(vec3(0.075, 0.042, 0.022), vec3(0.34, 0.25, 0.165), smoothstep(-0.1, 0.85, d.y));
	// Shelves and pictures over there.
	color += vec3(0.16, 0.10, 0.06) * step(0.0, d.z) * (0.5 + 0.5 * sin(d.x * 26.0)) * smoothstep(0.45, 0.10, abs(d.y - 0.05));
	color += vec3(1.0, 0.80, 0.55) * (13.0 * spot(d, vec3(-0.75, 0.62, 0.72), 0.975, 0.010) + 9.0 * spot(d, vec3(0.85, 0.35, 0.60), 0.982, 0.008));
	color += vec3(0.42, 0.58, 1.0) * 2.2 * smoothstep(0.86, 0.90, d.x) * smoothstep(0.42, 0.36, abs(d.y - 0.1));
	color += vec3(1.0, 0.36, 0.07) * 1.9 * fire * smoothstep(0.35, 0.95, -d.y);
	COLOR = color;
}
