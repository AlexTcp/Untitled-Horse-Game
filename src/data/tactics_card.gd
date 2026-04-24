class_name TacticsCard extends BaseCard
# Records a tactical intent on the horse. RaceEvaluator (Task 4) consumes the
# intent list when computing splits — tactics don't touch stats directly, they
# reshape how stats get applied during the race.
#
# Intents: &"pace" (stamina-weighted), &"push" (burst-weighted),
#          &"hold" (grit-weighted), &"surge" (late burst-weighted).

@export var intent: StringName = &"pace"
@export var magnitude: int = 10


func apply(ctx) -> bool:
	if ctx.horse == null:
		return false
	ctx.horse.add_tactic(intent, magnitude)
	return true


func apply_inverted(ctx) -> bool:
	if ctx.horse == null:
		return false
	ctx.horse.add_tactic(intent, -magnitude)
	return true


func get_category() -> StringName:
	return &"tactics"
