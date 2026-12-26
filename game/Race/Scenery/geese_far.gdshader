shader_type spatial;
render_mode cull_disabled, unshaded, fog_disabled;
// Geese far off with the light behind them: only their outline is seen, in the colour of the hills.

#include "res://game/Race/Scenery/geese.gdshaderinc"

uniform vec3 colour : source_color = vec3(0.23, 0.17, 0.33);

void vertex() {
	vec3 at = VERTEX, normal = NORMAL;
	fly(at, normal, COLOR.g, INSTANCE_CUSTOM.xy);
	VERTEX = at;
}

void fragment() {
	ALBEDO = colour;
}
