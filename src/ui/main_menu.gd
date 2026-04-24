class_name MainMenu extends Control
# Boot screen. The "New Run" button seeds the RNG, resets the stable, generates
# a SeasonMap, and swaps the root scene to the map view.

const MAP_VIEW_SCENE: String = "res://src/ui/season_map_view.tscn"

@onready var _new_run_button: Button = %NewRunButton
@onready var _seed_label: Label = %SeedLabel


func _ready() -> void:
	_new_run_button.pressed.connect(_on_new_run_pressed)
	_seed_label.text = ""
	# Dev-only: `--auto-new-run` kicks straight into a run, for headless smoke tests.
	if "--auto-new-run" in OS.get_cmdline_user_args():
		call_deferred("_on_new_run_pressed")


func _on_new_run_pressed() -> void:
	RunRng.seed_run(0)
	StableManager.reset_for_new_run(100)

	var season: SeasonMap = MapGenerator.generate()
	EventBus.run_started.emit(RunRng.get_seed())
	EventBus.season_started.emit(season)

	var map_scene: PackedScene = load(MAP_VIEW_SCENE)
	var map_view := map_scene.instantiate()
	map_view.set("season", season)
	get_tree().root.add_child(map_view)
	get_tree().current_scene.queue_free()
	get_tree().current_scene = map_view
