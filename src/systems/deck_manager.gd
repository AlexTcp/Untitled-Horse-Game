class_name DeckManager extends RefCounted
# Owns draw pile, discard pile, hand, and exhaust pile for a single run.
# Shuffle uses an injected RNG stream so deck state is deterministic against
# the run seed and independent of map/race randomness.

signal drew(card: BaseCard)
signal discarded(card: BaseCard)
signal shuffled
signal deck_empty

var draw_pile: Array[BaseCard] = []
var discard_pile: Array[BaseCard] = []
var hand: Array[BaseCard] = []
var exhausted: Array[BaseCard] = []

var _rng: RandomNumberGenerator


func _init(starter: Array[BaseCard], rng: RandomNumberGenerator = null) -> void:
	_rng = rng if rng != null else RunRng.fork(hash("deck"))
	draw_pile = starter.duplicate()
	shuffle_draw_pile()


func draw(n: int = 1) -> Array[BaseCard]:
	var drawn: Array[BaseCard] = []
	for i in n:
		if draw_pile.is_empty():
			if discard_pile.is_empty():
				deck_empty.emit()
				break
			_reshuffle_discard()
		var c: BaseCard = draw_pile.pop_back()
		hand.append(c)
		drawn.append(c)
		drew.emit(c)
		EventBus.card_drawn.emit(c)
	return drawn


func discard(card: BaseCard) -> void:
	hand.erase(card)
	discard_pile.append(card)
	discarded.emit(card)


func exhaust(card: BaseCard) -> void:
	hand.erase(card)
	exhausted.append(card)


func discard_hand() -> void:
	while not hand.is_empty():
		discard(hand[0])


func shuffle_draw_pile() -> void:
	_shuffle(draw_pile)
	shuffled.emit()


func total_cards() -> int:
	return draw_pile.size() + discard_pile.size() + hand.size() + exhausted.size()


func _reshuffle_discard() -> void:
	draw_pile.append_array(discard_pile)
	discard_pile.clear()
	shuffle_draw_pile()


# Fisher-Yates, seeded. Don't call Array.shuffle() — it uses the engine's
# global RNG, which would break run-seed determinism.
func _shuffle(arr: Array) -> void:
	for i in range(arr.size() - 1, 0, -1):
		var j: int = _rng.randi_range(0, i)
		if i != j:
			var tmp: Variant = arr[i]
			arr[i] = arr[j]
			arr[j] = tmp
