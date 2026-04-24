class_name MapGenerator extends RefCounted
# Generates a SeasonMap via the "P-paths walk" algorithm (Slay the Spire style):
# we trace P random paths from start to final across COLUMNS columns. Where
# paths cross they share a node. This guarantees every node is reachable from
# start and reaches final without a separate prune pass.

const DEFAULT_COLUMNS := 8
const DEFAULT_ROWS := 4
const DEFAULT_PATHS := 4

# Type weights for intermediate nodes. RACE_STAKES weight here is intentionally
# low — the guaranteed Stakes race is the final node, so mid-map stakes are rare.
const TYPE_WEIGHTS := {
	MapNode.Type.STABLE: 15,
	MapNode.Type.EVENT: 30,
	MapNode.Type.RACE_CLAIMING: 50,
	MapNode.Type.RACE_STAKES: 5,
}


static func generate(
	columns: int = DEFAULT_COLUMNS,
	rows: int = DEFAULT_ROWS,
	paths: int = DEFAULT_PATHS,
	rng: RandomNumberGenerator = null
) -> SeasonMap:
	if rng == null:
		rng = RunRng.fork(hash("map"))

	var season := SeasonMap.new()
	season.seed_value = int(rng.seed)

	# grid[col][row] = MapNode or null
	var grid: Array = []
	for col in columns:
		var col_arr: Array = []
		for r in rows:
			col_arr.append(null)
		grid.append(col_arr)

	var mid: int = rows / 2
	var start := _make_node(&"start", MapNode.Type.START, 0, mid)
	var final_node := _make_node(&"final", MapNode.Type.RACE_STAKES, columns - 1, mid)
	grid[0][mid] = start
	grid[columns - 1][mid] = final_node
	season.start_id = start.id
	season.final_id = final_node.id

	for p in paths:
		var row: int = rng.randi_range(0, rows - 1)
		var prev: MapNode = start
		for col in range(1, columns - 1):
			var next_row: int = clampi(row + rng.randi_range(-1, 1), 0, rows - 1)
			var node: MapNode = grid[col][next_row]
			if node == null:
				var t: int = _weighted_type(rng)
				node = _make_node(_node_id(col, next_row), t, col, next_row)
				grid[col][next_row] = node
			if not prev.connections.has(node.id):
				prev.connections.append(node.id)
			prev = node
			row = next_row
		if not prev.connections.has(final_node.id):
			prev.connections.append(final_node.id)

	for col in grid:
		for node in col:
			if node != null:
				season.nodes.append(node)
	return season


static func _make_node(id: StringName, t: int, col: int, row: int) -> MapNode:
	var n := MapNode.new()
	n.id = id
	n.type = t
	n.column = col
	n.row = row
	return n


static func _node_id(col: int, row: int) -> StringName:
	return StringName("n_%d_%d" % [col, row])


static func _weighted_type(rng: RandomNumberGenerator) -> int:
	var total: int = 0
	for w in TYPE_WEIGHTS.values():
		total += w
	var r: int = rng.randi_range(0, total - 1)
	var acc: int = 0
	for t in TYPE_WEIGHTS:
		acc += TYPE_WEIGHTS[t]
		if r < acc:
			return t
	return MapNode.Type.EVENT
