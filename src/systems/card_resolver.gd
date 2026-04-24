class_name CardResolver extends RefCounted
# Single entry point for playing a card. Handles the Respect threshold check,
# Rebel roll, effect dispatch, and EventBus emission.
#
# Respect cost is a GATE, not a cost: the jockey must have >= respect_cost or
# the card enters the Rebel path (50/50 fail vs. invert). Respect is not
# consumed on success.


static func resolve(card: BaseCard, ctx: CardContext) -> Dictionary:
	if card == null:
		push_error("CardResolver.resolve: null card")
		return {"success": false, "inverted": false, "rebelled": false}

	var rng := ctx.rng if ctx.rng != null else RunRng.rng
	var success := false
	var inverted := false
	var rebelled := false

	var gated: bool = ctx.jockey != null and not ctx.jockey.can_afford_respect(card.respect_cost)

	if gated:
		rebelled = true
		var fail: bool = ctx.jockey.roll_rebel(rng, card)
		if fail:
			success = false
		else:
			success = card.apply_inverted(ctx)
			inverted = true
	else:
		success = card.apply(ctx)

	EventBus.card_played.emit(card, ctx.horse)
	EventBus.card_resolved.emit(card, success, inverted)
	return {"success": success, "inverted": inverted, "rebelled": rebelled}
