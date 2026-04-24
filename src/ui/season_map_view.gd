class_name SeasonMapView extends Control
# Minimal run map. Renders the generated SeasonMap as a column/row grid of
# labelled buttons; clicking one emits EventBus.node_entered. No per-node
# gameplay screens yet — this is just the navigation skeleton.

const TYPE_COLORS := {
	MapNode.Type.START:         Color(0.5, 0.5, 0.5),
	MapNode.Type.STABLE:        Color(0.25, 0.55, 0.35),
	MapNode.Type.EVENT:         Color(0.35, 0.45, 0.75),
	MapNode.Type.RACE_CLAIMING: Color(0.75, 0.55, 0.25),
	MapNode.Type.RACE_STAKES:   Color(0.85, 0.30, 0.35),
}

const TYPE_LABELS := {
	MapNode.Type.START:         "Start",
	MapNode.Type.STABLE:        "Stable",
	MapNode.Type.EVENT:         "Event",
	MapNode.Type.RACE_CLAIMING: "Claim",
	MapNode.Type.RACE_STAKES:   "Stakes",
}

var season: SeasonMap

@onready var _grid: GridContainer = %Grid
@onready var _scrip_label: Label = %ScripLabel
@onready var _seed_label: Label = %SeedLabel
@onready var _status_label: Label = %StatusLabel


func _ready() -> void:
	if season == null:
		push_error("SeasonMapView: no season assigned")
		return

	_seed_label.text = "Seed: %d" % season.seed_value
	_update_scrip(StableManager.scrip)
	StableManager.scrip_changed_local.connect(func(total, _delta): _update_scrip(total))
	_status_label.text = "Choose a node to enter."

	_build_grid()


func _update_scrip(total: int) -> void:
	_scrip_label.text = "Scrip: %d" % total


func _build_grid() -> void:
	var columns := 0
	var rows := 0
	for n in season.nodes:
		columns = max(columns, n.column + 1)
		rows = max(rows, n.row + 1)

	_grid.columns = columns

	# Cell-by-cell so empty grid slots still get a spacer and the layout reads
	# column-major like the generator intended.
	for r in rows:
		for c in columns:
			var node: MapNode = _node_at(c, r)
			if node == null:
				_grid.add_child(_make_spacer())
			else:
				_grid.add_child(_make_node_button(node))


func _node_at(col: int, row: int) -> MapNode:
	for n in season.nodes:
		if n.column == col and n.row == row:
			return n
	return null


func _make_spacer() -> Control:
	var c := Control.new()
	c.custom_minimum_size = Vector2(96, 72)
	return c


func _make_node_button(node: MapNode) -> Button:
	var b := Button.new()
	b.custom_minimum_size = Vector2(96, 72)
	b.text = "%s\n(%d,%d)" % [TYPE_LABELS.get(node.type, "?"), node.column, node.row]
	b.add_theme_font_size_override("font_size", 16)

	var style := StyleBoxFlat.new()
	style.bg_color = TYPE_COLORS.get(node.type, Color.WEB_GRAY)
	style.corner_radius_top_left = 6
	style.corner_radius_top_right = 6
	style.corner_radius_bottom_left = 6
	style.corner_radius_bottom_right = 6
	b.add_theme_stylebox_override("normal", style)

	b.pressed.connect(func(): _on_node_pressed(node))
	return b


func _on_node_pressed(node: MapNode) -> void:
	_status_label.text = "Entered %s (%s). Children: %s" % [
		node.id,
		TYPE_LABELS.get(node.type, "?"),
		", ".join(node.connections.map(func(id): return String(id))),
	]
	EventBus.node_entered.emit(node)
