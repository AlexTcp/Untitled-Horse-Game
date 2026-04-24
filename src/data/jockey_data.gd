class_name JockeyData extends Resource
# Static jockey profile. Trust/Respect live on the Jockey runtime wrapper so
# meter changes don't persist into the authored .tres asset.

@export var id: StringName = &""
@export var display_name: String = "Unnamed"
@export_multiline var flavor: String = ""
@export var portrait: Texture2D

@export_group("Starting Meters")
@export_range(0, 100) var starting_trust: int = 50
@export_range(0, 100) var starting_respect: int = 50

@export_group("Personality")
# Free-form tags consumed by event/card logic (e.g. &"superstitious", &"greedy").
@export var personality_tags: Array[StringName] = []
@export var weekly_wage: int = 10
