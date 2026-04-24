class_name Jockey extends RefCounted
# Runtime wrapper around JockeyData. Owns the two meters that gate card play:
#   Trust   — affinity; shifts narrative outcomes and some card-success rolls.
#   Respect — authority; if respect < card.respect_cost, a Rebel event fires
#             (50/50 fail vs. invert the card's effect — see CardResolver).

signal trust_changed(new_value: int, delta: int)
signal respect_changed(new_value: int, delta: int)
signal rebelled(card)

var data: JockeyData
var trust: int
var respect: int


func _init(jockey_data: JockeyData) -> void:
	data = jockey_data
	trust = data.starting_trust
	respect = data.starting_respect


func modify_trust(delta: int) -> void:
	var new_val := clampi(trust + delta, 0, 100)
	if new_val == trust:
		return
	var actual := new_val - trust
	trust = new_val
	trust_changed.emit(trust, actual)
	EventBus.jockey_trust_changed.emit(self, trust, actual)


func modify_respect(delta: int) -> void:
	var new_val := clampi(respect + delta, 0, 100)
	if new_val == respect:
		return
	var actual := new_val - respect
	respect = new_val
	respect_changed.emit(respect, actual)
	EventBus.jockey_respect_changed.emit(self, respect, actual)


func can_afford_respect(cost: int) -> bool:
	return respect >= cost


# Called by CardResolver when respect < cost. Returns true → card fails
# outright; false → invert the card's effect. RNG passed in so resolution
# stays deterministic against the run seed.
func roll_rebel(rng: RandomNumberGenerator, card = null) -> bool:
	rebelled.emit(card)
	EventBus.rebel_triggered.emit(card, self)
	return rng.randf() < 0.5
