class_name TrainingCard extends BaseCard
# Stat-buff cards applied during the Card Prep phase. Inversion flips sign.

@export var stat: StringName = &"burst"  # &"burst" | &"stride" | &"grit" | &"stamina"
@export var amount: int = 5


func apply(ctx) -> bool:
	if ctx.horse == null:
		return false
	ctx.horse.apply_mod(stat, amount)
	return true


func apply_inverted(ctx) -> bool:
	if ctx.horse == null:
		return false
	ctx.horse.apply_mod(stat, -amount)
	return true


func get_category() -> StringName:
	return &"training"
