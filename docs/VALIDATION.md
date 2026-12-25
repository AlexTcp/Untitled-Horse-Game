# Validation

What the assignment asked to be demonstrated, how it was measured, and what came out. Every table below can be made again
with one command; the seeds are fixed, so the numbers come out the same.

```bash
bash build.sh test            # core tests, then a headless walk through the real screens for a whole season
bash build.sh lab help        # the experiments
bash build.sh lab distance    # one of them
```

Shares are given with their 95% interval. "Fair share" is what a horse gets when all runners are equal.

## 1. The race

All experiments use the same `RaceSim` as the game. One thing changes, everything else is drawn from the same seeds.

### Distance suits horses differently (`lab distance`)

Eight runners: a sprinter (Speed 72, Stamina 48), a stayer (48, 72) and six horses at 60/60. 600 races a line.

| Distance | Sprinter wins | Stayer wins | Sprinter beats stayer | Lengths between them |
|---|---|---|---|---|
| 5f | 66.0% ±3.8 | 0.0% | 98.7% | 6.4 |
| 6f | 64.0% ±3.8 | 0.0% | 98.5% | 5.9 |
| 7f | 49.5% ±4.0 | 0.3% | 93.0% | 4.6 |
| 1m | 23.7% ±3.4 | 3.8% | 71.0% | 2.3 |
| 1 1/8m | 10.3% ±2.4 | 11.2% ±2.5 | 45.0% | -0.2 |
| 1 1/4m | 2.2% ±1.2 | 28.2% ±3.6 | 17.3% | -3.4 |
| 1 1/2m | 0.0% | 66.0% ±3.8 | 0.8% | -12.8 |

### A fast early pace makes leaders fade and helps closers (`lab pace`)

Eight equal horses over a mile. Only the number of front-runners changes. 800 races a line, fair share 12.5%.

| Front-runners | Half mile in | Last quarter in | Each front-runner wins | Each closer wins | Closer beaten by |
|---|---|---|---|---|---|
| 0 | 48.89 | 25.20 | | 13.6% ±1.7 | 3.6 lengths |
| 1 | 48.75 | 25.31 | **23.0%** ±2.9 | 15.6% ±1.8 | 3.1 |
| 2 | 47.38 | 26.46 | 11.4% ±1.6 | 17.5% ±1.9 | 2.7 |
| 3 | 47.22 | 26.62 | 10.4% ±1.2 | 16.1% ±2.5 | 2.6 |
| 4 | 47.16 | 26.71 | **9.3%** ±1.0 | **21.0%** ±2.8 | 2.4 |

A lone leader gets a soft lead and wins nearly twice a fair share. A duel makes the half 1.4 seconds faster and the last
quarter 1.2 seconds slower.

### Ground lost on turns (`lab ground`)

The same horse alone, held to one path all the way. Lengths lost against the rail path, on an even track:

| Distance | Turns | Path 2 | Path 3 | Path 4 | Path 5 | Plain geometry, path 4 |
|---|---|---|---|---|---|---|
| 6f | 1 | 1.4 | 2.9 | 4.4 | 5.9 | 4.1 |
| 1 1/16m | 2 | 2.9 | 5.9 | 8.9 | 11.9 | 8.3 |
| 1 1/4m | 2 | 3.0 | 6.0 | 9.0 | 12.1 | 8.3 |

Some weeks the inside is deep and going wide costs less; the racing page says so before the race.

### Condition (`lab condition`)

One of eight equal horses over a mile, prepared differently. The others come fit (85), fresh (88) and fairly sharp (50).

| Fitness | Freshness | Edge | Wins | First three | Beaten by |
|---|---|---|---|---|---|
| 85 | 88 | 50 | 13.4% ±2.4 | 35.9% | 4.7 lengths |
| 95 | 95 | 80 | **26.0%** ±3.0 | 51.0% | 3.4 |
| 70 | 88 | 50 | 4.8% ±1.5 | 21.3% | 6.2 |
| 55 | 88 | 50 | 0.6% ±0.5 | 5.4% | 8.9 |
| 85 | 65 | 50 | 5.4% ±1.6 | 22.3% | 6.0 |
| 85 | 45 | 50 | 1.1% ±0.7 | 7.9% | 8.4 |
| 85 | 88 | 15 | 5.8% ±1.6 | 24.1% | 5.8 |
| 95 | 45 | 80 | 3.0% ±1.2 | 14.5% | 7.0 |

Fitness does not make up for a tired horse (last line).

### The better horse (`lab strength`)

One horse better than seven others by so many points in Speed and Stamina. 800 races a line.

| Better by | Wins at 6f | First three | Wins at 1m | First three |
|---|---|---|---|---|
| 0 | 13.5% ±2.4 | 38.3% | 12.8% ±2.3 | 39.6% |
| 2 | 30.6% ±3.2 | 59.6% | 27.6% ±3.1 | 58.9% |
| 4 | 47.5% ±3.5 | 78.1% | 46.0% ±3.5 | 74.3% |
| 6 | 67.3% ±3.3 | 85.8% | 62.8% ±3.4 | 85.0% |
| 9 | 86.6% ±2.4 | 94.9% | 78.8% ±2.8 | 92.8% |
| 12 | 91.6% ±1.9 | 96.6% | 89.5% ±2.1 | 96.6% |

In the season, where conditions bring like against like, the favourite by public form wins 38% and is in the first three
73% of the time (`lab world`). Real North American favourites win a little over a third of their races.

### Instructions (`lab orders`)

Average lengths behind the winner, one horse of eight equals over a mile, 500 races a cell, about ±0.25.

| Horse, and the pace | Rider's choice | Go to the front | Sit close | Settle | Drop in |
|---|---|---|---|---|---|
| Front-runner, nobody else wants the lead | 3.1 | 3.1 | 5.7 | 5.3 | 4.8 |
| Front-runner, two others want it | 4.1 | 4.7 | 4.1 | 3.9 | **3.7** |
| Stalker, nobody wants the lead | 5.2 | **3.7** | 5.4 | 5.0 | 4.3 |
| Stalker, two others want it | 4.0 | 4.6 | 4.0 | 3.8 | **3.4** |
| Closer, nobody wants the lead | 3.7 | 6.5 | 5.7 | 4.4 | 3.7 |
| Closer, two others want it | 3.0 | 5.3 | 4.5 | 3.7 | 3.0 |

The best instruction depends on the horse and on who else is in the race, which is the decision the page asks for.

### Nothing impossible (`lab traffic`)

400 races of six to twelve horses, worst case in any frame: bodies overlap by at most 9 cm (a brush of shoulders), no
jump sideways or forward, at most 8.3 m/s² leaving the gate, 19.2 m/s top speed. The tests check the same limits.

### The same everywhere

A race with one seed gives the same bytes on Windows (x64) and macOS (arm64): `SameRaceOnEveryMachine` compares a
fingerprint of the whole recording. `SameSeedSameSeason` does the same for a season, and `ASaveGoesOnExactlyWhereItWas`
for a season that was saved and loaded half way. The race runs at its own fixed step; the picture only plays the recording.

## 2. The season

Bots play whole seasons through the same commands as the screens, and judge a horse only by what the player would know.
They are plain: they never bluff, never save a card for later, and keep money they could spend. A person should do better.
A season counts as a success when it wins the Fall Meet title or a Cup race.

### Different plans work (`lab plans --seeds 80 --class N`)

| Plan | Barn | Class 1 | Class 3 | Class 5 | Starts | Wins a start | Earned, class 1 |
|---|---|---|---|---|---|---|---|
| careful | Homebred | 44% | 43% | 21% | 47 | 30% | $531,000 |
| star | One Good Horse | 44% (Cup 41%) | 33% | 16% | 24 | 42% | $1,160,000 |
| claiming | Claiming Outfit | 54% | 44% | 34% | 65 | 28% | $482,000 |
| young | Nursery | 44% (Cup 29%) | 28% | 5% | 34 | 34% | $698,000 |
| turf | Grass Yard | 51% | 26% | 26% | 47 | 30% | $537,000 |
| sprint | Speed Shop | 56% | 41% | 23% | 50 | 31% | $550,000 |
| routes | Homebred | 40% | 23% | 11% | 45 | 29% | $542,000 |
| bigbarn | Homebred | 56% | 24% | 23% | 48 | 30% | $499,000 |

80 seasons a cell, so about ±11 points. The two ways to win are really different: small barns with a good horse win Cup
races, large ones win the title by the number of their winners.

### What the cards are worth, and what neglect costs (`lab plans --plan careful,nocards,careless,overwork`)

| | Success | Points | Wins a start | Visits by the vet |
|---|---|---|---|---|
| careful | 48% | 93 | 31% | 1.3 |
| the same, but no card is ever played | 8% | 55 | 23% | 1.4 |
| cards and races picked without looking | 2% | 25 | 17% | 3.3 |
| never rests a horse, runs as often as allowed | 10% | 54 | 17% | **15.0** |

### What balancing found

Findings came from crossing plans with barns, and were changed in the rules, not covered with luck:

- Every plan won two seasons in three from the Speed Shop: its horses were worth three points more at their own distances
  than their price said. They now start two points lower.
- At class 5 the claiming plan stood alone, because only the good end of the horse population gets harder with the class.
  Rivals now also claim more on the better circuits.
- With fewer stalls than horses at a break, and the spare ones on the vet's list, nothing could be sold and the season
  stood still. A horse that is off can now be sold as it is, for less; bots stop with an error when a season does not move.

### The racing world (`lab world`)

Post positions matter as they should: over two turns the inside three posts win 1.2 to 1.4 times their share, posts nine
and ten 0.4 and 0.25. Rivals come to their races fit (85) and fresh (85). About one runner in thirteen is claimed out of a
claiming race. The leading rival scores 150 to 240 points; every rival trainer has a different book of races.

## 3. Tests

`tests/core` holds 47 tests that need no engine: content, races, the experiments above in short form, the rules of a
season, saves, and whole seasons by nine kinds of bot with checks after every step: every dollar is in the books, never more
horses than stalls, nobody runs outside the conditions or from the vet's list, no horse runs twice in a week, every runner
has its own rider, no horse is past its ceiling. `tests/smoke` starts the real game without a window and presses its buttons
for a whole season, watching one race from every camera.

`ContentTests.NothingRealIsNamed` compares every name in the game with a list of real tracks, races, horses and people.

### An independent review

A reviewer that had not written the game read the rules and tried to break them. Each defect came with a test that failed,
now in `tests/core/ReviewTests.cs`, and each was fixed at its cause:

| Found | Now |
|---|---|
| In debt no letter could be answered, not even with a free choice: the season stood still | What is free can always be chosen |
| With a few refined cards a hand never ended: played cards were drawn again at once, with money and sets each time | A played card is out until next week |
| Closing the game on race day gave a race another try with other orders (34% wins became 55%) | A race is saved the moment it has run |
| A horse claimed on Saturday was sold on Monday for its full value | For a month nobody pays more than you did |
| Watching a race gave other margins, and other tiredness, than skipping it | Everything is measured at the wire |
| The shown risk of a setback was the risk before the work, lower than the one taken | The risk after the work is shown |
| A week off found on Saturday was over on Monday | It counts from Monday |
| "Stay clear" was never the right order | See Instructions |
| A preview gave away a horse's unknown temperament, and a race written on request its real ability | Both use what the barn knows |
| Two Cup places could be bought with the money for one | Fees are added up, and an entry that cannot be paid is scratched |
| A horse too tired for the vet still ran if its routine was changed after the entry | The vet looks again on Saturday |
| Smaller ones | Half cups no longer make a horse pull, unraced youngsters are really unraced, staff are paid from the first day, the review of a race names a cause only if it cost or gave something |

## 4. Known limits

- The bots are weak at the young and long-distance plans in class 5 (5% and 11%). Whether a person does better is open.
- A post far outside over a mile, where the first turn comes at once, is worse than in real racing for equal horses. The
  race page shows the post before you give instructions.
