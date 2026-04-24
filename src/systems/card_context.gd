class_name CardContext extends RefCounted
# Payload handed to BaseCard.apply(). Keeps card effects decoupled from any
# specific subsystem graph — tests can construct a context with just the
# pieces they need.

var horse: Horse
var jockey: Jockey
var stable  # StableManager (Task 5) — untyped so this file has no forward dep.
var rng: RandomNumberGenerator


func _init(p_horse: Horse = null, p_jockey: Jockey = null, p_stable = null, p_rng: RandomNumberGenerator = null) -> void:
	horse = p_horse
	jockey = p_jockey
	stable = p_stable
	rng = p_rng
