// The colours a tree wears. INSTANCE_CUSTOM.x picks two of the colours of the year, .y how far apart they are, and .z is
// 1 for a tree in blossom.

uniform vec3 leaves[5] : source_color;
uniform vec3 blossom[3] : source_color;
uniform int blossoms = 1;

void worn(vec4 own, out vec3 one, out vec3 other) {
	int first = int(own.x * 4.999), second = (first + 1 + int(own.y * 2.999)) % 5;
	one = leaves[first];
	other = mix(one, leaves[second], 0.75);
	if (own.z > 0.5) {
		one = blossom[first % blossoms];
		other = mix(blossom[second % blossoms], leaves[second], 0.12);
	}
}
