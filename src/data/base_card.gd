class_name BaseCard extends Resource
# Abstract card Resource. Subclasses (TrainingCard, TacticsCard, ManagementCard)
# override apply() and apply_inverted(). CardResolver is the only caller —
# cards never touch EventBus or RunRng directly.
#
# Respect cost is a threshold, not a spent resource: if jockey.respect < cost,
# the Rebel event fires. Passing cards do NOT consume respect.

@export var id: StringName = &""
@export var display_name: String = "Unnamed"
@export_multiline var description: String = ""
@export var art: Texture2D
@export_range(0, 100) var respect_cost: int = 0
@export var exhaust_after_play: bool = false


# Override. Returns true on successful effect application.
func apply(_ctx) -> bool:
	push_error("BaseCard.apply must be overridden by %s" % get_class_name())
	return false


# Override for cards that can be meaningfully inverted during a Rebel event.
# Default = no-op; the Rebel roll will appear to succeed but change nothing.
# Subclasses that represent symmetric effects (stat +N / -N) should invert sign.
func apply_inverted(_ctx) -> bool:
	return true


# Override. Used for UI filtering and deck composition rules. Return one of
# &"training", &"tactics", &"management".
func get_category() -> StringName:
	push_error("BaseCard.get_category must be overridden")
	return &""


func get_class_name() -> String:
	var s := get_script()
	return s.resource_path.get_file() if s else "BaseCard"
