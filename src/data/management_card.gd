class_name ManagementCard extends BaseCard
# Economy + relationship effects. Reads ctx.stable via duck typing so Task 5's
# StableManager can be wired in without editing this file.

@export var scrip_delta: int = 0
@export var trust_delta: int = 0
@export var respect_delta: int = 0


func apply(ctx) -> bool:
	_apply_deltas(ctx, 1)
	return true


func apply_inverted(ctx) -> bool:
	_apply_deltas(ctx, -1)
	return true


func get_category() -> StringName:
	return &"management"


func _apply_deltas(ctx, sign: int) -> void:
	if ctx.jockey != null:
		if trust_delta != 0:
			ctx.jockey.modify_trust(trust_delta * sign)
		if respect_delta != 0:
			ctx.jockey.modify_respect(respect_delta * sign)
	if scrip_delta != 0 and ctx.stable != null and ctx.stable.has_method("add_scrip"):
		ctx.stable.add_scrip(scrip_delta * sign)
