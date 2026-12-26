shader_type spatial;

// A picture in its frame. It is seen in its own light as much as in that of the room, or lamps and fire would take its colours.

uniform sampler2D photo : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float glass = 1.0;
uniform float own_light = 0.62;
// How far it has come up: 0 while nobody has brought it yet.
instance uniform float shown = 0.0;
instance uniform float looked_at = 0.0;

void fragment() {
	vec3 color = texture(photo, UV).rgb * (1.0 + 0.25 * looked_at);
	color = mix(vec3(0.050, 0.052, 0.042), color, shown);
	ALBEDO = color * 0.55;
	EMISSION = color * own_light;
	ROUGHNESS = mix(0.42, 0.10, glass);
	SPECULAR = mix(0.30, 0.42, glass);
}
