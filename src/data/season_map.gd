class_name SeasonMap extends Resource
# Generated season graph. One per run. Immutable after generation — player
# progress is tracked separately by the map runtime layer, not on this asset.

@export var nodes: Array[MapNode] = []
@export var start_id: StringName = &""
@export var final_id: StringName = &""
@export var seed_value: int = 0  # The RNG seed used to generate this map.


func get_node(id: StringName) -> MapNode:
	for n in nodes:
		if n.id == id:
			return n
	return null


func children_of(node: MapNode) -> Array[MapNode]:
	var out: Array[MapNode] = []
	for conn_id in node.connections:
		var c := get_node(conn_id)
		if c != null:
			out.append(c)
	return out


func count_by_type(t: int) -> int:
	var n := 0
	for node in nodes:
		if node.type == t:
			n += 1
	return n
