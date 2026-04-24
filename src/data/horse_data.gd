class_name HorseData extends Resource
# Static horse profile. One .tres per horse under res://data/horses/.
# Mutable per-run state (fatigue, form, stat mods) lives on the Horse runtime
# wrapper — never mutate these fields at runtime or changes will persist into
# saved .tres files.

@export var id: StringName = &""
@export var display_name: String = "Unnamed"
@export_multiline var flavor: String = ""
@export var portrait: Texture2D

@export_group("Stats")
@export_range(0, 100) var burst: int = 50
@export_range(0, 100) var stride: int = 50
@export_range(0, 100) var grit: int = 50
@export_range(0, 100) var stamina: int = 50

@export_group("Economy")
@export var claim_price: int = 0
@export var weekly_upkeep: int = 5
