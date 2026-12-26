shader_type spatial;
// The water of the pool: small waves, those a swimming horse pushes before it, and the wedge it leaves behind.

#include "res://game/Figures/noise.gdshaderinc"

uniform vec3 deep : source_color = vec3(0.07, 0.30, 0.34);
uniform vec3 bright : source_color = vec3(0.30, 0.62, 0.64);
uniform vec4 swimmer = vec4(0.0, 0.0, 1.0, 0.0);      // where its chest is, and the way it goes, on the map
uniform float clock = 0.0;

varying vec3 world;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float waves(vec2 p) {
	float h = noise(p * 1.7 + clock * vec2(0.30, 0.42)) * 0.55 + noise(p * 4.6 - clock * vec2(0.62, 0.38)) * 0.24;
	vec2 d = p - swimmer.xy;
	float along = dot(d, swimmer.zw);
	float aside = dot(d, vec2(-swimmer.w, swimmer.z));
	float behind = max(0.0, -along);
	// Rings round the chest, and two arms that open to both sides behind it.
	float r = length(vec2(along * (along > 0.0 ? 1.0 : 0.45), aside));
	h += 0.42 * sin(r * 11.0 - clock * 7.0) * exp(-r * 1.25);
	float arm = abs(aside) - 0.34 - behind * 0.36;
	h += 0.75 * exp(-arm * arm * 16.0) * smoothstep(0.0, 0.6, behind) * exp(-behind * 0.34) * (0.6 + 0.4 * sin(behind * 6.0 - clock * 5.0));
	return h;
}

void fragment() {
	vec2 p = world.xz;
	float e = 0.03 + max(length(dFdx(p)), length(dFdy(p)));
	float h = waves(p);
	vec2 slope = vec2(waves(p + vec2(e, 0.0)) - h, waves(p + vec2(0.0, e)) - h) / e;
	vec2 d = p - swimmer.xy;
	float along = dot(d, swimmer.zw);
	float aside = dot(d, vec2(-swimmer.w, swimmer.z));
	// White water where it breaks against the chest and the flanks.
	float body = length(vec2(aside * 1.0, max(0.0, abs(along + 0.75) - 0.80)));
	float foam = smoothstep(0.62, 0.30, body + 0.32 * noise(p * 9.0 + clock * 1.6)) * (0.5 + 0.5 * noise(p * 21.0 - clock * 2.0));
	foam = max(foam, smoothstep(0.90, 1.25, h) * 0.55);
	ALBEDO = mix(mix(deep, bright, clamp(0.35 + 0.45 * h, 0.0, 1.0)), vec3(0.90, 0.95, 0.94), foam);
	ROUGHNESS = mix(0.12, 0.60, foam);
	SPECULAR = 0.5;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(-slope.x * 0.060, 1.0, -slope.y * 0.060)), 0.0)).xyz);
}

// The low sun stands over the pool. Its light breaks up into glints: as one white patch it would drown the horse.
void light() {
	float lit = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	DIFFUSE_LIGHT += lit * ATTENUATION * LIGHT_COLOR / PI;
	float glint = pow(clamp(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0, 1.0), 900.0);
	SPECULAR_LIGHT += smoothstep(0.35, 0.95, glint) * ATTENUATION * LIGHT_COLOR * 0.10;
}
