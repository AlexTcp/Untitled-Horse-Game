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
| 5f | 68.2% ±3.7 | 0.0% | 98.8% | 6.5 |
| 6f | 64.7% ±3.8 | 0.0% | 97.5% | 6.0 |
| 7f | 48.3% ±4.0 | 0.7% | 93.3% | 4.8 |
| 1m | 22.7% ±3.4 | 3.2% ±1.4 | 72.7% | 2.3 |
| 1 1/8m | 12.5% ±2.6 | 12.2% ±2.6 | 48.7% | -0.0 |
| 1 1/4m | 3.2% ±1.4 | 27.8% ±3.6 | 18.0% | -3.4 |
| 1 1/2m | 0.2% | 65.3% ±3.8 | 1.0% | -12.5 |

### A fast early pace makes leaders fade and helps closers (`lab pace`)

Eight equal horses over a mile. Only the number of front-runners changes. 800 races a line, fair share 12.5%.

| Front-runners | Half mile in | Last quarter in | Each front-runner wins | Each closer wins | Closer beaten by |
|---|---|---|---|---|---|
| 0 | 48.95 | 24.81 |  | 14.4% ±1.7 | 3.5 lengths |
| 1 | 48.74 | 25.01 | **26.8% ±3.1** | 14.8% ±1.7 | 3.0 |
| 2 | 47.36 | 26.13 | 13.5% ±1.7 | 15.9% ±1.8 | 2.9 |
| 3 | 47.21 | 26.27 | 11.8% ±1.3 | 16.5% ±2.6 | 2.6 |
| 4 | 47.16 | 26.36 | **10.1% ±1.0** | **21.9% ±2.9** | 2.3 |

A lone leader gets a soft lead and wins more than twice a fair share. A duel makes the half 1.4 seconds faster and the
last quarter 1.1 seconds slower.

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
| 85 | 88 | 50 | 11.0% ±2.2 | 35.0% | 4.6 lengths |
| 95 | 95 | 80 | **26.0% ±3.0** | 53.5% | 3.3 |
| 70 | 88 | 50 | 4.0% ±1.4 | 18.6% | 6.1 |
| 55 | 88 | 50 | 0.6% ±0.5 | 4.4% | 8.8 |
| 85 | 65 | 50 | 4.6% ±1.5 | 20.0% | 6.0 |
| 85 | 45 | 50 | 0.9% ±0.6 | 6.5% | 8.4 |
| 85 | 88 | 15 | 5.8% ±1.6 | 23.3% | 5.7 |
| 95 | 45 | 80 | 2.0% ±1.0 | 12.1% | 6.8 |

Fitness does not make up for a tired horse (last line).

### The better horse (`lab strength`)

One horse better than seven others by so many points in Speed and Stamina. 800 races a line.

| Better by | Wins at 6f | First three | Wins at 1m | First three |
|---|---|---|---|---|
| 0 | 13.4% ±2.4 | 39.4% | 12.3% ±2.3 | 42.0% |
| 2 | 29.1% ±3.1 | 60.1% | 27.1% ±3.1 | 58.0% |
| 4 | 47.6% ±3.5 | 77.1% | 44.4% ±3.4 | 73.1% |
| 6 | 67.1% ±3.3 | 86.9% | 59.0% ±3.4 | 83.1% |
| 9 | 83.3% ±2.6 | 93.8% | 75.3% ±3.0 | 92.9% |
| 12 | 91.8% ±1.9 | 96.9% | 86.0% ±2.4 | 96.4% |

In the season, where conditions bring like against like, the favourite by public form wins 38% and is in the first three
73% of the time (`lab world`). Real North American favourites win a little over a third of their races.

### Instructions (`lab orders`)

Average lengths behind the winner, one horse of eight equals over a mile, 500 races a cell, about ±0.25.

| Horse, and the pace | Rider's choice | Go to the front | Sit close | Settle | Drop in |
|---|---|---|---|---|---|
| Front-runner, nobody else wants the lead | 2.8 | 2.8 | 5.6 | 5.5 | 4.9 |
| Front-runner, two others want it | 4.1 | 4.5 | 4.4 | 4.1 | **3.8** |
| Stalker, nobody wants the lead | 5.2 | **3.4** | 5.3 | 5.2 | 4.6 |
| Stalker, two others want it | 4.1 | 4.6 | 4.1 | 3.9 | **3.6** |
| Closer, nobody wants the lead | 3.6 | 6.6 | 5.7 | 4.6 | 3.6 |
| Closer, two others want it | 3.0 | 5.4 | 4.7 | 4.0 | 3.0 |

The best instruction depends on the horse and on who else is in the race, which is the decision the page asks for.

An order has to be right for somebody, and wrong for somebody else. `lab orderscan` compares every order with leaving it
to the rider, over 60 to 90 kinds of races (distance, surface, post, pace, state of the rail) of 24 races each. In lengths
gained, with the kinds of race in which the order was clearly better and clearly worse:

| Horse | Save ground | Stay clear |
|---|---|---|
| Ordinary, inside quick or even | **+0.21** (15 / 3) | -0.12 (2 / 10) |
| Ordinary, inside deep | -0.42 (2 / 10) | -0.03 (2 / 2) |
| Hates kickback | -0.07 (15 / 10) | **+0.64** (30 / 6) |
| Worries in a crowd | -0.09 (9 / 11) | **+0.26** (18 / 8) |
| Shy of the rail | **+0.32** (35 / 6) | -0.03 (6 / 8) |

| Turn of foot, in a field at 60 | Move early | Move on the turn | Wait |
|---|---|---|---|
| 45, a grinder | **+0.21** (20 / 5) | +0.12 (17 / 3) | -0.22 (2 / 28) |
| 55 | -0.28 (6 / 18) | **+0.18** (16 / 3) | -0.35 (0 / 37) |
| 60 | -0.72 (2 / 36) | -0.29 (1 / 26) | -0.41 (0 / 41) |
| 65 | -0.85 (0 / 40) | -0.50 (0 / 36) | -0.13 (1 / 11) |
| 75, a kicker | -0.80 (3 / 39) | -0.44 (1 / 38) | **+0.23** (26 / 0) |
| 60, and stops once in front | -0.79 (0 / 38) | -0.45 (1 / 35) | **+0.15** (18 / 0) |

| Going to the front | Nobody else wants the lead | Others want it too |
|---|---|---|
| Ordinary horse | **+0.69** (20 / 10) | -0.87 (2 / 33) |
| A horse that sulks behind others | **+1.16** (17 / 1) | -0.62 (3 / 22) |

For scale: three points of ability are worth 1.4 lengths over a mile. The page where orders are given says which of these
horses you have, as far as the barn knows.

### Nothing impossible (`lab traffic`)

400 races of six to twelve horses, worst case in any frame: bodies overlap by at most 9 cm (a brush of shoulders), no
jump sideways or forward, at most 7.9 m/s² leaving the gate, 19.5 m/s top speed. The tests check the same limits.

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
| careful | Homebred | 59% | 43% | 21% | 38 | 39% | $508,000 |
| star | One Good Horse | 56% (Cup 53%) | 46% | 23% | 23 | 50% | $1,400,000 |
| claiming | Claiming Outfit | 50% | 49% | 40% | 49 | 36% | $421,000 |
| young | Nursery | 61% (Cup 31%) | 55% | 18% | 40 | 36% | $908,000 |
| turf | Grass Yard | 50% | 36% | 20% | 38 | 37% | $488,000 |
| sprint | Speed Shop | 50% | 36% | 29% | 41 | 39% | $522,000 |
| routes | Homebred | 53% | 30% | 14% | 38 | 39% | $550,000 |
| bigbarn | Homebred | 59% | 38% | 30% | 41 | 39% | $557,000 |

80 seasons a cell, so about ±11 points. No plan stands above the others in every class. The two ways to win are really
different: small barns with a good horse win Cup races, large ones win the title by the number of their winners. The bots of
the specialists hold on to their speciality even when a better race stands beside it; a person need not.

### What the cards are worth, and what neglect costs (`lab plans --seeds 80 --plan careful,nocards,careless,overwork`)

| | Success | Points | Wins a start | Visits by the vet |
|---|---|---|---|---|
| careful | 59% | 92 | 39% | 1.5 |
| the same, but no card is ever played | 10% | 49 | 32% | 0.7 |
| cards and races picked without looking | 0% | 21 | 19% | 5.2 |
| never rests a horse, runs as often as allowed | 1% | 45 | 22% | **18.8** |

### How often to race (`lab plans --class 3 --plan careful --rhythm N`)

The careful plan, told to leave at least so many weeks between two races of one horse. 80 seasons a cell.

| Weeks between races, at least | 1 | 2 | 3 |
|---|---|---|---|
| Before (`--racecost 0`) | **56%** | 33% | 15% |
| Now | 49% | 43% | 23% |
| Wins a start, now | 35% | 37% | 39% |

Before, the best thing to do was to run every horse as often as the vet allowed, which is neither good racing nor good
care. A race now stays in the legs for weeks, and as long as it is there rest and care do less (`Condition.Comeback`).
Rivals live by the same rule. Four strengths were tried (0, 0.15, 0.22, 0.30); the strongest was needed to bring the two
rhythms level. A long wait still costs too many chances to be a plan of its own.

### What balancing found

Findings came from crossing plans with barns, and were changed in the rules, not covered with luck:

- Every plan won two seasons in three from the Speed Shop: its horses were worth three points more at their own distances
  than their price said. They now start two points lower.
- At class 5 the claiming plan stood alone, because only the good end of the horse population gets harder with the class.
  Rivals now also claim more on the better circuits.
- The claiming plan was the steadiest of all in two runs (68, 50 and 29%, then 68, 51 and 40%). Its barn made it so: from
  the Homebred Barn it wins 35% of its seasons in class 3. The barn now starts with $95,000 instead of $110,000.
- The turf plan was the weakest (46, 24 and 18%). Of the 45 cards one could win only one was about turf, and the Grass
  Yard's gift was worth nothing to horses that already like grass. There are four turf cards now, and gallops take less out
  of the yard's horses. Three runs with nearly these cards gave 41, 42 and 35% over all classes, against 29% before, and
  the careful plan does as well from the Grass Yard (48% in class 3) as from the Homebred Barn.
- The gate man was not worth his wage. His horses now miss the start half as often.
- The plan with young horses lost at the higher classes only because its bot raced them every third week.
- Running as often as possible was the best plan of all: see above.
- Gate, one of five attributes, was worth 0.2 to 0.3 points of a figure for ten points. A horse with a poor gate now loses
  the start more often, and lessons in the gate are learned faster: see "What an attribute is worth".
- With fewer stalls than horses at a break, and the spare ones on the vet's list, nothing could be sold and the season
  stood still. A horse that is off can now be sold as it is, for less; bots stop with an error when a season does not move.

### What an attribute is worth (`lab worth`)

Points of the figure gained by ten more points of one attribute, against equals, from 50 to 60 and from 60 to 70. 1,200
races each. A horse's rating counts them in the same proportions.

| | Six furlongs | A mile and a sixteenth | A mile and a quarter |
|---|---|---|---|
| Speed | 6.8 / 6.3 | 4.8 / 4.3 | 4.1 / 3.4 |
| Stamina | 2.6 / 2.3 | 4.5 / 3.9 | 5.6 / 4.8 |
| Turn of Foot, ridden for it | 1.7 / 0.6 | 1.3 / 0.4 | 1.0 / 0.3 |
| Gate | 0.6 / 0.4 | 0.4 / 0.2 | 0.4 / 0.2 |
| Racing Sense | 0.4 / 0.4 | 0.5 / 0.5 | 0.5 / 0.4 |

Speed and Stamina make the horse; the other three decide how it has to be ridden and what goes wrong. What they cost on a
bad day is more than the average says: a poor start costs a length and a half to five lengths.

### Figures (`lab variant`)

A figure should tell how well a horse ran, not where. The same fields ran the same races on a rail that rides quick, fair or
deep. Before the correction the average figure fell from 61.0 to 56.7 between a quick and a deep rail at six furlongs, and
by up to six points on the turf. Now it moves by about one point at any distance.

### Riders (`lab riders`)

Lengths gained on an ordinary rider by horses that are otherwise equal, 500 races each.

| | 6f, calm horse | 6f, keen horse | 1 1/16m, calm | 1 1/16m, keen | Wins |
|---|---|---|---|---|---|
| Two pips more in tactics | +0.24 | +0.29 | +0.62 | +0.56 | 13.8% |
| Two pips more in hands | -0.02 | +0.13 | +0.07 | **+0.39** | 9.7% |
| Two pips more in drive | +0.20 | +0.23 | +0.25 | +0.24 | 10.8% |
| Seven pounds less | +0.46 | +0.59 | +0.76 | +0.81 | 15.5% |
| Halloran Fitch, the best on the grounds | +0.45 | +0.57 | +0.85 | +0.95 | 16.8% |
| Pip Larkin, an apprentice with seven pounds off | 0.00 | -0.01 | -0.10 | -0.16 | 8.3% |
| Osmund Greer | -0.42 | -0.58 | -0.66 | -0.94 | 4.3% |

An ordinary rider wins 9.0%. Good hands matter on a horse that pulls, and more so over a distance. The apprentice's
allowance makes up for what is still to be learned, and costs less.

### The forecast (`lab estimates`)

The condition book says "most likely runs a figure of 49 to 61". Two starts in three should fall in the range. Over 944
starts 72% did, 15% ran below it and 13% above. It holds for horses that have never started (73%) and for old hands (75%).
Winners land in the middle of their range (-0.8 points); a beaten horse is not asked for its last effort and runs lower.

### The claiming market (`lab bargains`, `lab flip`)

About 21 rivals' horses a week run for a tag. Six in ten are worth less than half of it, which is why they are in the race;
7% would bring over a quarter more than the tag, and those are the finds the claiming plan lives on. A barn that claims only
to sell again a month later wins the season in 8% of the tries, against 48% for the same barn racing what it claims.

### Rivals can be known (`lab character`)

The record of every rival's horse over whole seasons, set against its nature, which no page of the game shows, and the
starts of every trainer against the description the player reads. Sixteen seasons, 24,821 starts

| Running style by nature | Field in front at the first call | In the first third | In the last third |
|---|---|---|---|
| Front-runner | 13% | 90% | 3% |
| Stalker | 37% | 56% | 21% |
| Mid-pack | 61% | 20% | 49% |
| Closer | 79% | 7% | 78% |

The odd and the even starts of one horse agree: correlation 0.77 in early position, 0.94 in figures. The style read
from three past performances is right, or next to it, for 87% of all later starts. Horses that are built to stay run
3.6 points better in routes; on a surface that should suit a horse 3 to 6 points better it ran 3.0 points better.

| Trainer | What the game says | Theirs | Everybody |
|---|---|---|---|
| Walt Treadaway | King of the claiming ranks | 84% of starts for a tag | 47% |
| Ingrid Solvang | Turf and distance. Her horses come late | 45% on turf, 68% in routes, 4.7 points better in the fall than in spring | 27%, 53%, 1.7 |
| Desmond Okafor | Blue blood and big targets | 57% in stakes | 22% |
| Rosalind Tarrant | Speed, speed, speed | 74% sprints; only 25% of the field in front of hers at the first call | 47%; 51% |
| Teo Villaseñor | Two- and three-year-olds, mostly, and better every month | 68% aged two or three; 2.3 points better in the fall than in spring | 44%; 1.7 |
| Cormac Hale | Good at everything and best at none of it | 17% wins, and second most points | 13% |
| Mirela Dragan | Wins on the synthetic when nobody is looking | 21% of starts there, 19% of them won | 13%, 12% |
| Augustus Whitlock | Older horses, longer races | 52% aged five and up, 77% in routes | 32%, 53% |

Three descriptions were not true when this was first measured. The barns of older and of young horses are now filled
accordingly, and one promise about the fall has been taken out of the text.

### The racing world (`lab world`)

Post positions matter as they should: over two turns the inside four posts win 1.1 to 1.4 times their share, posts eight to
ten 0.3 to 0.7. Rivals come to their races fit (82) and fresh (79). One runner in 23 changes hands through a claim. A race
is won by 2.3 lengths in the middle case, and one in ten by more than 6.6. The leading rival scores 152 to 282 points; every
rival trainer has a different book of races.

### Speed on the screen

GeForce GTX 1070 Ti, 1600x900, measured with `godot-perf` on 2026-12-26, after the visual rework and with the card free.
Eleven horses over a mile and a quarter in the rain (`race_demo.tscn` with `seed=7 race=24`): 124 to 172 frames a second on
average at four moments of the race, 99 of 100 frames under 6.5 to 13.6 ms. The pages: the horse's page 132, the sales ring
149, the trophy room 165, title, barn, choosing a barn, standings, deck, paddock and the map between meets 190 to 211 frames
a second. Before the rework the barn ran at 373 and a race with twelve horses at 173 to 266. A horse's page, the evening paper
and the trophy room take one to two seconds after they open to develop their photos, with single frames of 50 to 300 ms.
Nothing slower than this card was measured, so a weak one is an open question.

Single frames of 120 to 145 ms that come every few seconds are not the game: an empty scene has them, too, while other
programs use the card, and with the card free they are gone.

The rest of this chapter is from before the rework and was not measured again. The first race on a profile that has never run
the game has shaders to compile, so every frame of it was timed, twice. The curtain stands still for 0.7 to 2.1 seconds. While
the horses wait in the gate one to three frames take 33 to 88 ms. From the bell to the wire (from the 15th second on at four
times the speed) one frame of about 7,000 takes more than 25 ms.

The finished Windows version shows the title 8 to 9 seconds after a very first start, on a machine that was busy with other
work, and its start picture until then.

## 3. Tests

`tests/core` holds 91 tests that need no engine: content, races, the experiments above in short form, the rules of a
season, saves, and whole seasons by nine kinds of bot with checks after every step: every dollar is in the books, never more
horses than stalls, nobody runs outside the conditions or from the vet's list, no horse runs twice in a week, every runner
has its own rider, no horse is past its ceiling. `tests/smoke` starts the real game without a window and presses its buttons
for a whole season, watching one race from every camera.

Closing the game while a race was still loading could hang or crash it (2 of 8 tries with a fresh profile), because Godot
4.8 for .NET does not wait for its own background work. `game/App/Farewell.cs` waits for it: 40 of 40 tries then ended
cleanly.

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

### A newcomer's playtest

A second reader who knew nothing about racing or the code played the early weeks, a break and a last week from pictures
alone, and wrote down every moment of doubt. What it found, and what was done:

| Found | Now |
|---|---|
| The book promised figures the horses did not run: 27% of starts came within the doubt it showed | It gives the range a start will most likely fall in, with the horse's condition in it (see The forecast) |
| A good horse was lost for a $16,000 tag, because "Fits well" was all the page said | The market price stands beside the tag, and a horse worth much more needs a second word |
| Rivals' horses came from other tracks with an empty record | They bring up to three past races, run in the simulator |
| "Tired" for a race three weeks away | Condition counts only for this week |
| Seven pounds less was always better than a good rider | See Riders |
| A letter covered the horses it asked about | It can be laid aside, and waits in the barn |
| Escape did nothing during a race, or while choosing a barn | It pauses, and goes back |
| The goal of a meet and what a horse is worth were nowhere explained | Foreman, horse page and Help do |
| A Cup win looked like any other | It has a large picture of its own, first on the last evening |

What it liked and would not change: orders with the pace map, the notes on pedigree, the free daily routine, the preview on
the bars, the voices, the yearbook. It said it would start another season, for one of the horses.

### A second review

After those changes another reader who had not written them went over the whole game again. Eleven defects, each with a test
that failed (`tests/core/Review2Tests.cs`):

| Found | Now |
|---|---|
| Loading a game after a race my horse was claimed from gave that race another result (10 of 10 such races) | The race is kept as it ran |
| In classes 4 and 5 one win was not enough to be given stalls, though the page said so | One win is enough |
| The marks on the condition bars (70, 70, 60) promised a horse at its best; it was 2.3 points short | The marks are 80, 80, 60: within half a point of the best |
| 59 of 226 horses had more wins, places and recent defeats than starts | Every record adds up |
| The advice for the rider ignored what schooling had cured | It uses what the horse does today |
| "Takes a while to get going" was said of ordinary horses (40 of 60) | Only of those that do |
| New staff were paid twice for the first week | Once |
| "First race" beside horses with a record | Only for horses that never ran |
| Buyers knew what only my barn knows, and paid another price than the one shown | One price, from the public record |
| Two paths were advised at once | One |
| Entering a horse changed its forecast | It does not |

## 4. Known limits

- Of the specialists, the plan that wants long races only does worst in the higher classes (30% and 14%). Whether a person
  does better with a speciality is open.
- A post far outside over a mile, where the first turn comes at once, is worse than in real racing for equal horses. The
  race page shows the post before you give instructions.
- The balance comes from bots and two readers. No person has played a whole season with the mouse yet.
- All sounds and music are synthesised. They were measured (level, length, clicks), but nobody has listened to them.
- Close up, the people at the rail are simple figures, and hooves slide a little in the jump from the gate.
