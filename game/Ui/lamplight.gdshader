shader_type canvas_item;
render_mode blend_mul;
// The light of one lamp on a desk at night: warm where it falls, and dark toward the corners.

uniform vec2 size = vec2(1600.0, 840.0);
uniform vec2 lamp = vec2(0.40, 0.30);    // where it stands, as shares of the picture
uniform float reach = 900.0;
uniform vec3 night : source_color = vec3(0.32, 0.27, 0.30);
uniform vec3 warm : source_color = vec3(1.0, 0.965, 0.90);

void fragment() {
	vec2 away = (UV - lamp) * size * vec2(0.86, 1.12);
	float fall = 1.0 / (1.0 + pow(length(away) / reach, 3.2));
	COLOR = vec4(mix(night, warm, fall), 1.0);
}
