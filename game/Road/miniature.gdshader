shader_type spatial;
render_mode specular_schlick_ggx;
// The little houses and vans: painted wood in the colours of its corners.

#include "country.gdshaderinc"

varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	ALBEDO = pow(COLOR.rgb, vec3(2.2)) * overcast(at);
	ROUGHNESS = 0.80;
	SPECULAR = 0.25;
}
