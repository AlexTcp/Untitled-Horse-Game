class_name RaceData extends Resource
# Static race definition consumed by RaceEvaluator. Attached as payload on
# a Race-type MapNode.

enum Kind { CLAIMING, STAKES }

@export var id: StringName = &""
@export var display_name: String = ""
@export var kind: int = Kind.CLAIMING
@export var distance: int = 1000
@export var purse: int = 100
# For claiming races: what it costs for someone to claim your horse on a loss.
# Task 5's StableManager uses this to decide whether the player's horse is
# actually removed from the stable after placing below a threshold.
@export var claim_price: int = 0
@export var rivals: Array[HorseData] = []


func is_claiming() -> bool:
	return kind == Kind.CLAIMING
