# Development progress

Where the game stands and what is left. Read this before continuing the work.

## Now

All seven milestones are done. The game is complete from the title to the hall of fame and ready for its owner to play. What
it needs most is that opinion: is a horse worth caring about, is a week too long or too short, is the race worth watching.

## Done

- **1 Foundation.** Fresh Godot 4.8 .NET project; the old prototype's files are gone from this branch only. Research
  (`docs/RESEARCH.md`), design (`GAME_DESIGN.md`), plan (`IMPLEMENTATION_PLAN.md`), art brief (`docs/ART.md`). Content in
  `data/`, seeded generation of horses, families, stables and jockeys.
- **2 Racing.** `RaceSim` with gate, pace, energy, cover, traffic, ground lost on turns, rail conditions, riders and
  instructions; recording, chart and an explanation of every result. Same bytes on Windows x64 and the Mac (arm64).
- **3 Training.** Deck of cards, sets, daily routines, development, condition, setbacks, knowledge that grows. Every race
  stays in the legs for weeks, so racing often has a price.
- **4 Season.** Calendar and condition book, entries, claiming, market, rivals who follow the same rules, books, stall
  applications, endings, hall of fame.
- **5 Depth.** Six barns, class levels 1 to 5, staff with their own cards, refinements, events, three-card rewards.
- **6 Presentation.** Horse, jockey and tack models with gaits; environment kit; the race in 3D with gate, stands, tote
  board, three cameras, caller, photo finish, replay; every page of a season; title, new season with a silks designer,
  options, help, the foreman's advice for the first weeks; synthesised sounds and music; three save slots. After that a visual
  rework of 28 ideas, from the light to the title page: pairs of pictures in `docs/pictures/before_after`.
- **7 Validation.** 91 core tests, a walk through the real screens for a whole season (`tests/smoke`), the lab
  (`tools/simlab`) with controlled race experiments and season bots for eleven plans, balance at classes 1, 3 and 5, frame
  times, two code reviews and a newcomer's playtest with all findings dealt with, a picture check of every page, the Windows
  version. Numbers in `docs/VALIDATION.md`.

## Next

The art will be reworked (its owner, 2026-12-26): the look as it is now is not final, so nothing in it is polished until then.

Nothing is half done. In the order I would take them:

1. The owner's impressions, before anything new.
2. Listen to the sounds; none has been heard by a person. The crowd's voices, the snort and the birds are the most doubtful.
3. Something of their own for barns that specialise in long races (`lab plans --class 3 --plan routes`).
4. With the new art: better people at the rail, and feet that stay put in the jump from the gate.
5. Growth that was left out on purpose: `GAME_DESIGN.md`, section 12.

## Known gaps

See "Known limits" in `docs/VALIDATION.md`.
