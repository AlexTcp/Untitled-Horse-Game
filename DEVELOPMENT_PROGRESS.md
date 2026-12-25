# Development progress

Kept current while the game is being built. Newest state first; read this before continuing the work.

## Now

Milestone 7, validation. The game is complete and playable from the title to the hall of fame. An independent code review
found 17 defects and proved each with a failing test; the fixes are in, with the tests (`tests/core/ReviewTests.cs`).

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
- **6 Presentation.** Horse, jockey and tack models with gaits; environment kit; the race in 3D with gate, stands, tote
  board, three cameras, caller, photo finish, replay; every page of a season; title, new season with a silks designer,
  options, help, the foreman's advice for the first weeks; synthesised sounds and music; three save slots.
- **7 Validation, so far.** Core tests, a walk through the real screens for a whole season (`tests/smoke`), the lab
  (`tools/simlab`) with controlled race experiments and season bots for eleven plans, balance at classes 1, 3 and 5
  (`docs/VALIDATION.md`), Windows export.

## Next

1. Findings of the newcomer's playtest.
2. Measure the plans again after the review's fixes, and write the numbers down.

## Known gaps

See "Known limits" in `docs/VALIDATION.md`.
