# Untitled Horse Game: design

A single-player stable-management roguelike with a training deck. You are a trainer with a handful of
thoroughbreds, a small crew and one season to prove your barn belongs.

The feeling to protect above all others: **you come to know individual horses, and you watch what you decided
play out on the track.**

Research behind the racing side: [`docs/RESEARCH.md`](docs/RESEARCH.md). Numbers in this document are the intent; the
live values are in `data/*.json`.

## 1. Pillars

1. **A horse is someone.** It has a barn name, a temperament, habits you discover, a record you built together. Two
   horses with the same numbers should still ask for different handling.
2. **The race is run, not rolled.** Every horse is simulated from the gate to the wire. The order of finish comes out of
   pace, position, energy and traffic. Afterwards the game can tell you why.
3. **Your deck is your training barn.** What your crew knows how to do is what you can do with your horses this week.
4. **You never know everything.** Ability is shown as a range that narrows as you work, race and watch a horse.
5. **Good horsemanship wins.** Rest, soundness and patience are strong play. Neglect never pays.

## 2. The season

24 weeks in three meets of eight, each at a different track.

| Meet | Track | Main surfaces | Character |
|---|---|---|---|
| Spring, weeks 1-8 | Cinder Creek | 7-furlong dirt oval, synthetic inner course | Small purses, tight turns, short stretch. Speed holds |
| Summer, weeks 9-16 | Alder Point | One-mile dirt oval, wide turf course | Better purses, lots of grass racing |
| Fall, weeks 17-24 | Old Meridian | 9-furlong dirt oval, turf and synthetic inside | Deep fields, long stretch. Week 24 is Cup Day |

**The goal.** Be **leading trainer of the Fall Meet**, which goes to whoever wins most races there, or win a **Cup race**
in week 24. Either makes the season a success. Both is a grand season. The two halves exist so that a big barn of honest
earners and a small barn with one star are both real plans. Every meet has its own title and starts from nothing, so a
slow spring costs stalls, not the season.

**How a season can end early.**

- *No stalls.* After weeks 8 and 16 the next track's racing secretary reads your stall application. Your **standing** with
  the racing office at this meet (points for wins and places, more in better races) decides how many stalls you get, from
  3 to 12. Below the first step you get none, and the season is over. The steps are on the Standings page from the start.
- *Out of money.* Below zero at the end of a week, you have one week to put it right (sell a horse, win something).
  Below zero two weeks running, or with an empty barn and no money for any horse on sale, the barn closes.

**The end.** Cup Day, then the awards, then what became of each horse. The best ones go into the **Hall of Fame**, which
is a record and gives no advantage.

**Why play again.** Six starting barns that ask for different plans, bloodlines and rivals you get to know, new horses
and race cards every seed, five class levels of difficulty, and seeds you can share.

## 3. The week

1. **Monday.** Upkeep is paid, horses recover, news arrives. You draw a hand from the training deck.
2. **Mornings.** Set each horse's daily routine and play training cards on horses.
3. **Entries.** Read the condition book. Enter horses in this week's races, book riders, place claims.
4. **Race day.** For each of your races: read the program, give the jockey instructions, watch, read the chart.
5. **Saturday night.** Purses, claims, how every horse came out of the week and what the next book holds for those who are
   ready. The crew has learned something: pick one of three cards (or decline).

Steps 2 and 3 can be done in any order. A card is a morning's work and happens at once; entries, riders and instructions
can be changed until the race is run.

## 4. Horses

### Identity
Name, barn name (you can change it), age, sex, coat, markings, sire, dam and damsire from fictional bloodlines, where it
came from, and its race record.

### Ability: five trainable attributes, 0 to 100
Each has a present value and a hidden ceiling.

| Attribute | What it does in the race |
|---|---|
| **Speed** | Top speed and the size of the anaerobic reserve |
| **Turn of Foot** | How fast it changes speed, and with that the length of its one run for home |
| **Stamina** | The speed it can hold without spending its reserve |
| **Gate** | How quickly and how reliably it leaves the gate |
| **Racing Sense** | Relaxes until it is asked and so saves energy, takes openings, does what the rider asks |

**Distance preference is not a separate number.** It follows from Speed against Stamina, because the race model spends
energy the way horses do. The game shows it as a trip curve ("best at 6 to 7 furlongs") drawn from what you know so far.

### Nature: fixed, hidden, found out over time
- **Temperament** (one of six): *Kind, Keen, Nervous, Bold, Idle, Professional*. It changes how training lands, how the
  horse rates, and what crowds, company and the gate do to it.
- **Consistency**: how far a race can fall from its true level on the day.
- **Adaptability**: how much an unsuited surface or a new track costs it.
- **Response to training**: how fast work turns into ability.
- **Growth**: early, average or late. An early horse is close to its ceiling in spring. A late one may bloom in the fall.
- **Surfaces**: dirt, turf, synthetic and wet ground, each on its own scale.
- **Running style**: front-runner, stalker, mid-pack, closer.
- **Quirks** (one or two): *Mudlark, Hates Kickback, Needs the Lead, Hangs, Fights to the Wire, Morning Glory,
  Herd-Bound, Big-Day Horse, Good Doer, Delicate* and others. A Morning Glory works brilliantly and races below it, so
  even your information has personality.

### Condition: three bars and a vet's flag

| | Moves | Matters for |
|---|---|---|
| **Fitness** | Slowly up with gallops and races, slowly down with rest | Holding speed, more so at longer trips |
| **Freshness** | Down with works and races, up with easy days | The energy reserve, the risk of a setback, how well training lands |
| **Edge** | Up quickly with fast work, fades by about a fifth each week | Break, top speed, finish. This is the timing game |
| **Vet's flag** | Sound / Watch / Off for some weeks | A horse that is not right cannot be entered. The vet decides, not you, and looks again on Saturday morning: a horse too tired to race (freshness below 35) is scratched |

**Every race stays in the legs for weeks**, a quarter less each week, and as long as it is there rest and care do less:
about a quarter less after one race, about half as much for a horse that runs every other week. One quick return can be good
business. A third in a row is not, and only weeks without a race put it right. The rule is there because the season's bots
found that running every horse as often as the vet allowed was the best plan of all (`docs/VALIDATION.md`).

There are no breakdowns and no deaths. A setback costs weeks. The numbers are built so that a rested, happy horse is a
faster one, and running a tired horse is a bad bet as well as poor horsemanship.

### What you know
For every hidden number the game keeps your estimate and how sure you are. Works, races, schooling and observation each
give a noisy reading of particular attributes and tighten the range. The screen shows bands, never false precision: the
condition book says "most likely runs a figure of 49 to 60", and horses do so in two races of three. After the race the
chart sets what was run against what was thought. The groom puts the same information into words, and riders report
after races ("he never handled the kickback").

## 5. Training and the deck

- Each week you draw **5 cards** and have **4 sets** to spend (a set is a group of horses going out to the track in the
  morning, so it is your crew's time). Cards cost 0 to 3 sets.
- A horse can take **two cards a week, and only one of them a Work**.
- Every horse also has a free **daily routine**, whatever you drew: **Rest** (turned out, walked), **Easy** (walk and
  jog), or **Gallops**. Rest and recovery never depend on the draw.
- Unplayed cards are discarded. When the deck runs out, the discard pile is shuffled in. A card that has been played is
  out until next week, so one card is one morning's work, however many cards you draw.
- A freelance rider can be hired for one more set, at a price that rises with each one, up to three a week.

| Family | For | Examples |
|---|---|---|
| **Gallop** (green) | Fitness and Stamina | Steady Gallop, Two-Minute Lick, Long Gallop, Gallop on the Grass |
| **Work** (burgundy) | Edge, Speed, Turn of Foot, a good look at the horse | Breeze Four, Bullet Work, Blowout, Over the Dogs, Sit and Sprint |
| **School** (navy) | Gate, Racing Sense, nerves | Gate Schooling, Sit Behind Horses, Baby School, Paddock Schooling |
| **Care** (brass) | Freshness and soundness | Hand-Graze, Ice and Bandages, Swim, Turnout |
| **Office** (plum) | Information, races, horses, planning | Clocker's Notebook, Point for a Race, Walk the Course, A Word with the Secretary |

The interesting decisions:

- **Timing.** Edge fades, so sharpen for a race, not in general. *Blowout* is best in race week. *Point for a Race* pays
  only if the horse runs in the week you named.
- **Who gets it.** A keen horse sharpens on nothing and boils over on too much. An idle one needs company. A tired one
  learns little.
- **Spread or focus.** *First Set* moves three horses a little. *Ask the Question* moves one horse a lot.
- **Now or later.** Schooling a young horse costs this week's race sharpness and pays in the fall.

**Improving the deck.** After each week in which you ran a horse you may take one of three cards. What you ran steers the
offer: sprint, route and turf runners bring different ideas, and good results bring rarer ones. At the breaks between
meets you can refine cards (each has one better version; the first are free, more cost money), drop cards, and hire staff.

**Staff** are permanent for the season: each has a weekly wage, a standing effect and brings one signature card into the
deck. The first week's wage is paid on hiring. You have room for four, so a barn becomes *about* something.

There is no other currency: sets are this week's time, money is everything else, reputation is only ever a score.

## 6. Racing

### The class ladder

| Race | Who may run | What it means to you |
|---|---|---|
| Maiden claiming | Never won, and for sale at the tag | Easiest place to win. Someone may take your horse |
| Maiden special weight | Never won | Where promising horses begin |
| Claiming | For sale at the tag, 8,000 to 62,500 | Reliable money at the right level, at the risk of losing the horse |
| Allowance, first and second level | Limited by wins other than maiden, claiming or starter | The ladder for improving horses. No tag |
| Optional claiming | Meets the condition, or runs for the tag | A way back in for horses that ran out of conditions |
| Stakes, then Grade 3, 2, 1 | Open, entry fee, best records get in | Purses and reputation. The Cup is here |

Races are also limited by age and sex, and written over dirt, turf or synthetic from 5 to 12 furlongs. Each race is
printed the way a condition book prints it, with a plain summary beside it. Entry fees are paid on race day, and the book
only takes an entry you can pay for along with the ones already made.

**The book is published ahead.** This week and the next two are firm. The whole season's stakes are listed from the
start, so you can plan backwards from a target. Two-year-olds start racing in week 6.

**Cup races.** A horse earns its place by winning a graded race this season or one of the named preps. Anyone else can buy
in for five times the fee.

### Claiming
Entering a claiming race puts your horse up for sale at the tag. Claims are made before the race. If a rival claims it,
you keep the purse from that race, get the tag, and lose the horse. You can claim too, if you have the money and a stall.
Several claims for one horse are settled by lot. A claim is void if the horse comes back with a setback. For four weeks a
claimed horse must run for a tag at least 25% higher, or outside claiming races. For the first month nobody pays more for
a horse than you did, bought or claimed: a bargain has to be raced, not flipped.

### Tactics
You are the trainer, so your part ends when the gate opens. Three short choices, each of which can be left to the jockey:

- **Position:** go for the lead / sit just behind / settle in mid-pack / drop in and conserve.
- **Path:** save ground on the rail, unless the rail is deep / keep in the clear, for a horse that hates dirt in its face
  or a crowd around it.
- **Move:** early, three furlongs from home / on the turn, two and a half / wait until little more than one. A horse has
  one run in it. A sharp one's is short, a grinder's is long, and it is worth most when it lasts just to the wire.

Each order is right for some horses and wrong for others, which `lab orderscan` keeps an eye on. Left alone, a rider gives
an ordinary horse an ordinary trip and hardly thinks of its habits: it is the trainer who knows the horse. The page where
orders are given repeats what the barn has found out so far, and which order follows from it.

**Riders** have three skills. *Tactics* is the seat and the clock in the head: it saves energy until the horse is asked.
*Drive* saves it on the run for home. *Hands* settle a horse that pulls or worries. The best rider is worth most of a length
over a mile, but goes where the winners are. Two apprentices carry five and seven pounds less, which makes up for what they
have not learned yet.

How well instructions are carried out depends on the rider's skill, how well the rider knows the horse, the horse's
Racing Sense and temperament, and what the race allows. A keen horse told to drop in will fight and waste energy. The
program page shows the likely pace from what is known of the field, so instructions are an answer to something.

### The simulation
Fixed step, seeded, independent of the screen. Each horse has a position along the track, a distance from the rail, a
speed and an energy reserve.

- **Energy.** Each horse has a speed it can sustain (Stamina, Fitness). Going faster drains a reserve (Speed,
  Freshness), and the cost rises steeply with speed, so uneven pace is wasteful. Below a third of the reserve, top speed
  falls away. That is what tiring is; there is no "fade" roll.
- **The run for home.** Once asked, a horse runs cheaper and faster for a while: 200 metres for the sharpest, 700 for the
  slowest to get going. After that it flattens out. How sharp a horse is counts against its own speed and stamina, so
  every class has its grinders.
- **Riding.** Every few tenths of a second the jockey weighs what is left, how far is left, the plan, and where rivals
  are. Better riders judge pace better.
- **Ground.** On a turn, a horse three paths wide really runs further. The strip next to the rail is some weeks the
  quickest way round and some weeks deep and tiring; the morning line says which, and the post draw matters accordingly.
- **Traffic.** Horses are solid. A horse can move over only if the space is there, and one that is boxed in waits.
- **Cover.** Following a rival closely saves a little energy. On dirt it also means kickback, which some horses hate.
- **Surface and going** change speed, grip and cost, and suit some horses better than others.

What must emerge, and is tested rather than scripted: contested speed sets up closers, a lone leader on a slow pace is
hard to catch, wide trips lose, sprinters do not stay, better horses win more often but not always.

### After the race
A result chart with margins, fractions and a trip note for each horse, and **where the race was won and lost**: the break,
ground lost, traffic, dirt and company, the timing of the run, pace, trip and surface, condition. Each is measured in
lengths by the simulation as it runs.

## 7. Rivals

Eight rival barns stay for the season, with a wider population of small stables filling the fields. Rival horses follow
the same rules for condition, eligibility and claiming, and their races are run in the same simulator whether or not you
are in them. Each rival trainer has a recognisable way of working: one lives in the claiming ranks, one points for turf
stakes, one sends everything to the front. You can read any rival's record, and after a few weeks you will know which grey
closer you do not want to see in a long race.

Every horse with a career has past performances you can read. When a race does not fill, horses are shipped in from
Larkmoor, across the state line. Their last races are run in the same simulator, against company of their class, before
they arrive.

## 8. Money

Money comes from purses (60/20/10/6/4 to the first five), selling horses and having them claimed. It goes on upkeep per
horse, wages, jockeys (10% of a win, 5% of second or third, otherwise a flat fee), stakes fees, and buying or claiming
horses. Buyers go by a horse's last three figures and its age, not by what your barn knows, and the horse's page shows
both numbers. Before a horse runs for a tag well below what it would bring, the game asks. Three horses are for sale
each week, six in the first week of a meet, and a vet will look one over for a fee. A barn of average horses run
sensibly should roughly break even; judgement is the profit. There is no betting.

## 9. Starting barns

| Barn | Start | Plan it suggests |
|---|---|---|
| **The Homebred Barn** | Four horses with known families, balanced deck | Learn the game; do a bit of everything |
| **One Good Horse** | One outstanding three-year-old and one stablemate, little cash | Protect and place a star |
| **The Claiming Outfit** | Six modest veterans, cash, claiming cards | Volume, placement, dealing |
| **The Nursery** | Five unraced youngsters, schooling cards | Patience; bloom in the fall |
| **The Grass Yard** | Four with turf pedigrees, turf cards, gallops that take less out of a horse | Survive spring, own the summer |
| **The Speed Shop** | Four quick ones, gate and work cards | Sprints and front-running |

All six are open from the start. Class levels 1 to 5 raise the standard of the rivals, how often they claim and the stall thresholds.

## 10. Presentation

**Look.** A racing program from a good old track: cream paper, deep green, burgundy, brass and stained wood. Data is set
like past performances, dense but calm. Nothing neon, no gambling signage.

**The barn** is the home screen: a shedrow in morning light with your horses looking out over their stall doors, and your
hand of training cards below. The camera walks along the row to the horse you are looking at.

**Horses.** Bay, dark bay, chestnut, grey, black and roan with their own shade, face markings and socks. The same horse is
recognisable in its stall, on its page and in the race.

**The race.** Stylized 3D with real thoroughbred proportions and a four-beat gallop timed to ground speed so feet do not
slide. Silks per stable, saddlecloths in standard colours with numbers, gate, rails, striped poles, a tote board and a grandstand.
On the day of the season's great Cup the runners first walk past the stand one by one (a click goes on to the gate).
A director cuts between cameras close to the horses and wide ones that show who is where, with pause, 1x/2x/4x and replay. A running order strip and a track map show
who is where. A race is saved the moment it has been run, before it is shown, so it cannot be run again with other orders.

**Sound.** Hoofbeats that follow the field, the gate, a crowd that rises in the stretch, morning birds in the barn. All of
it made for this project.

**Letters.** On some Mondays a letter waits with a decision that no card covers. It can be laid aside to look at the
horses first; the week only waits for the answer.

**Keepsakes.** Each win saves a win picture to the horse's page. The season's last pages use them.

## 11. Learning the game

The first season opens with a short guided first two weeks: one idea at a time, spoken by the barn foreman, skippable. Every
term of the trade is explained in the help pages.

## 12. Not in this version

Breeding, more than one season, multiplayer, betting, online accounts, building a farm, real licences, permanent upgrades.
Room is left for them: horses carry parents as references, the season is one state object, and content is data.
