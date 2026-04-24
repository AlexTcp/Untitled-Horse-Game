class_name MapNode extends Resource
# One node on the Season Map. Types map to the game modes the user enters:
#   START           — run entry point (column 0, auto-traversed).
#   STABLE          — shop (buy/sell cards & horses, rest for fatigue relief).
#   EVENT           — narrative choice; payload points at an EventData resource.
#   RACE_CLAIMING   — claiming race; loss can delete a HorseData (Task 5).
#   RACE_STAKES     — higher-purse race; the final node is always this type.

enum Type { START, STABLE, EVENT, RACE_CLAIMING, RACE_STAKES }

@export var id: StringName = &""
@export var type: int = Type.EVENT
@export var column: int = 0
@export var row: int = 0
@export var connections: Array[StringName] = []  # ids of next-column children
@export var payload: Resource  # EventData, RaceData, ShopData — assigned on run init


func type_name() -> StringName:
	match type:
		Type.START:         return &"start"
		Type.STABLE:        return &"stable"
		Type.EVENT:         return &"event"
		Type.RACE_CLAIMING: return &"race_claiming"
		Type.RACE_STAKES:   return &"race_stakes"
	return &""
