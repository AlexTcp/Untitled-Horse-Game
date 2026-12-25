# Development progress

Kept current while the game is being built. Newest state first; read this before continuing the work.

## Now

Milestone 6, presentation: all pages of a season are on screen and playable. The race itself is being put on screen by a
separate agent (`reimagined-race-view`), sounds and music by another (`reimagined-audio`).

## Done

- **1 Foundation.** Fresh Godot 4.8 .NET project; the old prototype's files are gone from this branch only. Research
  (`docs/RESEARCH.md`), design (`GAME_DESIGN.md`), plan (`IMPLEMENTATION_PLAN.md`), art brief (`docs/ART.md`). Content in
  `data/`, seeded generation of horses, families, stables and jockeys.
- **2 Racing.** `RaceSim` with gate, pace, energy, cover, traffic, ground lost on turns, rail conditions, riders and
  instructions; recording, chart and an explanation of every result. Same bytes on Windows x64 and the Mac (arm64).
- **3 Training.** Deck of cards, sets, daily routines, development, condition, setbacks, knowledge that grows.
- **4 Season.** Calendar and condition book, entries, claiming, market, rivals who follow the same rules, books, stall
  applications, endings, hall of fame.
- **5 Depth.** Six barns, class levels 1 to 5, staff with their own cards, refinements, events, three-card rewards.
- **6 Presentation, so far.** Horse, jockey and tack models with gaits; environment kit; barn, condition book, race day,
  evening, break, sales, standings, deck, horse page, yearbook, title, new season with a silks designer, options, help,
  foreman's advice; three save slots.
- **7 Validation, so far.** 46 core tests; `tests/smoke` walks through the real screens for a whole season; the lab
  (`tools/simlab`) with controlled race experiments and season bots for eleven plans.

## Next

1. Merge the race view and the sounds, then play race days from the gate to the chart.
2. Balance the eight plans at classes 1 to 5 and write down the numbers (`docs/VALIDATION.md`).
3. Performance measurement, and independent reviews of code and design. Fix or list what they find.

## Known gaps

- Nothing tells the player in the game which cards a staff member brings until the break.
