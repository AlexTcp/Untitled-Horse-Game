# Art brief and model contract

## The look

A good old racetrack on a fine morning. Stylized, not realistic, and not toy-like: smooth, confident forms, real
thoroughbred proportions, soft painterly colour, warm key light and cool shade. Think of a well-made animated film, or a
hand-coloured racing print that moves. Detail goes into silhouette and big forms first; no faceted low-poly look, no
photo textures.

| Use | Colours |
|---|---|
| Paper and cream | `#F3E9D2` paper, `#E4D5B4` paper shade, `#2A211A` ink |
| Greens | `#12261B` deep, `#1F3D2B` racing green, `#3E6B47` mid |
| Accents | `#6E1F2B` burgundy, `#B8893B` brass, `#E3C27A` brass light |
| Wood and leather | `#4A2E1E` walnut, `#7A5233` oak, `#5B3320` saddle leather |
| Track | `#A47C56` dirt, `#7FA35A` turf light stripe, `#6C9149` turf dark stripe, `#8C8175` synthetic |
| Sky | `#2F74B0` overhead in the morning, `#86BCD8` below it, `#F6DCB2` at the horizon toward the sun |

Everything is made for this project or is CC0/OFL. No assets from other games, no real silks, brands or track names.

## Light

One low, warm sun does the work, and shade is deep and has a colour. `game/Lighting` holds it for everything in 3D:

- `Daylight` is the light of a time of day (sun, shade, sky, clouds, the colour distance fades to): Dawn, Morning, Afternoon,
  Evening, Night and Overcast. The track, the barn and the horses' pictures all build their sky, air and sun from it.
- At a track the sun stands to one side of the stand, so that in the stretch it falls on the side of the horses the
  camera sees, and the shadow of the stand ends on the lawn before the rail. Where the camera looks into the sun, a soft
  light of its own keeps coats and silks readable.
- `Grade.Finish` gives a scene its tones and is the only place for them: linear light goes into a table that eases what
  is brighter than paper toward white, each colour by itself, then deepens the shade and strengthens the colours. Do not
  switch on another tone curve beside it. White paint in the sun turns warm white, a yellow saddlecloth stays yellow.
- Distance is blue, not beige: far things fade toward the sky of the hour, and stay clear for the first few hundred metres.
- Even skies fall into bands on a screen. The project's debanding covers the 3D picture; a veil or gradient laid over it needs a grain of its own, of less than one step.

## Ground

The ground takes part in the race. It is seen from horse height, with a low sun across it, so it has a relief of its own:

- `tools/textures/ground.py` draws the pictures in `assets/textures`: harrowed dirt, mown turf, hoofprints and divots,
  clouds of dust. Two channels hold the slope, one the height or tone, one the lightness or cover; colours come from the
  shaders. Run it again after a change, never edit a picture by hand.
- `Racetrack.Soil` gives every track its own earth: pale sand by the sea, grey-brown in the town, red-brown in the park.
- `courses.gdshaderinc` is the ground plan (which course, lawn or paving lies under a place) for the shaders of the ground
  and the grass, so the blades have the colour of the ground they stand on.
- Every step of the race is known when it opens (`RaceMotion.Steps`). `Kickback` lays its hoofprint, its clods and its dust
  once and the shaders show them from that moment on. A track that has been raced over stays churned until the next race.
- Dust is lit like a body: bright toward the sun, glowing against the light. Turf throws sods and hardly any dust, a wet
  track spray.
- Blades of grass grow within 40 m of the camera, on turf courses, on the lawns and longer under the rails.

## Cameras of a race

`game/Race/Director.cs` plans the shots of a race before it is shown, because the whole race is known by then. Rules that keep
it readable and close:

- Close first, wide in between. A wide shot (`Beside`, `High`) says who is where, the next one goes in: riding level with
  the leaders 4 m from the outermost horse, falling back from the leader to the player's own, just over the riders of the
  thickest bunch, or head-on in front of them. A shot lasts four to six seconds, none less than 2.4.
- Every race has its set pieces: the horses jump out of the gate at a camera low in the dirt, they pass the packed stand
  seen from over the inside rail, they come up past the grooms who lean on the rail of the backstretch, they swing into the
  stretch, and they go through the wire at eye level.
- Horses run from left to right. Only head-on and from behind may the camera cross the track.
- After the wire the last 1.8 seconds run once more at about a third of the pace (`Again`): over the inside rail, the stand
  behind them and a little out of focus. This is the one shot in which they run from right to left, so a band of green
  (`Wipe`) covers the change, and dark bars say that it is not live. A click ends it; at four times the speed it is left out.
- Nobody and nothing stands between the camera and the horses by accident: in the stretch the camera rides on the track,
  in front of the people at the rail.
- A camera close by is held by hand: it sways a little (`Held`), not when "calm motion" is on.
- Rails: inside the wide cover that leads a fallen rider over the posts, outside a plain pipe to lean on.

## Cup Day

Three grades of day (`RaceShow.Occasion`): 1 an ordinary race, 2 a stakes race, 3 the Cup.

- **A stakes race** has its cup on a draped dais just past the wire, in the free part of the picture when the winner gets
  there, with an official on either side. `Figures/Trophy.cs` turns every cup from an outline; form and metal follow from the
  name of the race. The great one is gold and has a lid with a horse on it.
- **The Cup** also fills the infield (`Scenery/CupDay.cs`): grass banks 4.2 m high with the crowd on them, tents on top, banners in
  the colours of all runners' stables, and the name of the race in burgundy letters with a cream edge. From the camera at the
  wire the post stands between the last two words when the winner gets there.
- **The parade** (`Race/Parade.cs`) comes before the gate: the runners walk past the stand by their numbers behind an
  outrider, 1.45 s for each, seen from the inside of the track with the people out of focus behind them. A card gives silks,
  number, name, rider and stable. A click goes on to the gate.
- **Paper** in the winner's colours, brass, cream and burgundy is shot up along both rails just ahead of the winner as it
  runs on. Every piece flies by a formula of the time since its shot (`confetti.gdshader`), so a pause, a seek and the slow motion work.

## Portraits of the horses

Every page that shows a horse shows its portrait: head and upper neck, painted, in a gilt frame (`Ui/HorsePicture.cs`).
`Barn/Studio.cs` makes each one from the 3D figure, once, a few frames after a page first asks for it.

- A dark room with one window: a warm spot from the side falls on the head, the neck comes out of the dark and the
  shoulder stays in it, a weak cool light from behind draws the crest. The horse looks to the right, toward the text.
- The cloth behind (`backdrop.gdshader`) is dark and deep in colour, chosen against the coat: two to four for each coat, and
  always the same one for the same horse.
- Then the picture is gone over with a brush (`painting.gdshader`): strokes follow the form, edges stay sharp, the brush
  is fine round the eye, and ridges of paint catch a little light.
- The eye of the model has a brown iris that glows in its lower half, a lying pupil and one catch light, all from
  `horse.gdshader`. Small on the screen they fade out by themselves.
- Portraits stand upright, about four to five; the frame is a twentieth of the shorter side. Small ones hang in better
  light (`HorsePicture`), or their shadows would swallow the horse.
- `demo=Gallery week=9 wide=196 high=245` shows the portraits of a season side by side, `shot=Win` the photos of its wins.

## The winner's circle

When the player's horse has won, the result card leads into the circle past the wire (`Race/WinnersCircle.cs`): the horse is
led in, the rider pats its neck and waves, everybody lines up, the photographer presses the button, and the print lies on
its mount with what belongs under a win photo (`Hud/WinPrint.cs`). A click goes straight to the print.

- It is the real ring of that track, in the light, weather and season of the race. Everything follows from `WinScene`: the
  season's seed, week and race number. `Studio` can therefore take the same photo again after a game has been loaded, at a
  track built for it alone (`RaceShow.Before`, `Racetrack` without a recording).
- No two photos are alike: toward the stand or the infield, the horse looking left or right, from the side, half from the
  front or close, the rider sitting, waving or bent over the neck. The frame closes round whoever is there.
- The people of the barn (groom in its colours, trainer, owners) are the same all season. A stakes win brings friends, a
  blanket of flowers in the colours of the race and a cup; rain brings umbrellas.
- Everybody beams. Rider and people share one painted face (`face.gdshaderinc`) with a `joy` from 0 to 1; riders are who they are by
  `data/faces.json` (`Faces.Of`), and after a win their goggles are up on the cap.
- A photo hangs in cream card with a thin line, three to two; a portrait hangs in a gilt frame.
- `demo=Race until=won` (or `wonstakes`, `woncup`) opens the first race the barn wins. In `race_demo.tscn`, `win=1` gives any winner to
  the player, and `Win(2)` takes another picture of it.

## The paddock

Race Day opens in the paddock of the track (`Race/Paddock.cs`, the page is `Screens/PaddockView.cs`): the runners are led round
the ring, their people stand together on the lawn, and your rider stands before you in your colours and waits for a word.

- The place (`Race/Scenery/Grounds.cs`) has the light, weather and season of the race that follows. Every track has its own: at Cinder
  Creek a brick arcade with a clock over the gate and a fountain, at Alder Point a white veranda with navy number plates and a bench
  round the old tree, at Old Meridian a limestone arcade and a bronze horse. On Cup Day banners in the runners' colours hang before it.
- You hold the program at the left, the picture is composed for what the paper leaves free (`Paddock.Room`). The rider's orders
  lie under it. An order is answered in a bubble beside the rider's head (`Words.Answer`), and the rider nods.
- Your horses carry their names. Another one says its name when you point at it, or at its line in the program; a click opens its page.
- Only your own horse shows how it feels (`Spirits`: head high and looking about, or plodding along). About the others nothing is given away.
- Every horse is led by its groom in the colours of the stable, always the same one for yours. All trainers have a look of their own in
  `data/faces.json` (`Faces.Trainer`).
- Seen this close the sun's shadows have an even edge and end after 60 m (`Weather.Build`, `close`).

## The barn

The home page is the stable yard itself (`Barn/Yard.cs`), early in the morning and seen straight from the front like a stage. Every
horse looks out of its own door, and the one you are with has been led out onto the lawn by its groom.

- Nothing covers the yard but one paper at the right (the horse you are with), your hand of cards at the lower edge and one line along the
  top. The cards are sunk into the edge and rise when you point at them. The camera is set up for what is left free (`Yard.Frame`): the row
  fills the width, the hooves in front stand right above the cards.
- The board over a door says who lives there and how it is; the door under it and the horse in it belong to the same button
  (`StallBoard`). Horses prick their ears when you point at them. The horse in front looks toward the middle, away from its own open door.
- The row has a door for each horse and one for the next free stall, up to thirteen. A small barn shows its horses large.
- Colours: the doors are the darker colour of the silks, the timber leans toward the lighter one, walls and roof are those of the
  track of the meet (`Architecture`), and so is the fence. Blossom, flower tubs or pumpkins and leaves on the grass tell the season.
- The sun is low and warm from the left behind the camera. Trees behind the camera throw their long shadows on the lawn in front, up to the
  hooves and no further: the horse stands in full light, the cards lie on dark grass. The mist begins behind the roof.
- What a card has brought lies on the lawn for a few seconds (`NoteSlip`), and stays in the notebook at the top.

## The mornings

A card that is played opens into a scene of about four seconds: the horse it was played on, doing it (`game/Mornings`, shown by
`Screens/MorningView.cs`). The picture grows out of the card and covers the yard, the cards sink out of the way, the bars on the paper move,
what came of it lies on a slip in the lower left corner. A click, a key or the next card ends it. Nothing waits for it, and *Options, Training,
Only told* switches it off.

- There is one scene for each of the 59 cards. What it shows is what the words on the card say: two horses side by side for a work in company, a hood
  with blinkers, wet bandages, a radio and a cat for a quiet morning. Whoever adds a card adds a scene; the smoke test plays all of them.
- Three places, each a world of its own (`Place`, a `SubViewport`): the track of the meet at sunrise with an empty stand and mist on the infield
  (`TrackPlace`), the yard of the stable with the first sun in it (`YardPlace`), and the paddock on an afternoon (`PaddockPlace`). `Stage` builds them
  in the dark before the first morning at a track and keeps them for the meet.
- A `Scene` is a camera, what everybody does, and a few sounds, all as functions of the time. `Place` has the words for it: `Stands`, `Goes`,
  `Works`, `Walks`, `Leads`, `Holds`, `Has`, `Bucket`, `Breathes`. On the track horses gallop as the field of a race does (`Gallop`, `Mount`), with the same feet and dust.
- The camera is composed for what the paper leaves free (`Aside`), close enough to know the horse. One thing happens, and it is the one the card is about.
- Riders wear work clothes: a vest in the darker stable colour, a plain shirt, the cap in the colours, brown breeches (`Party.Working`, `Riding.Work`).
  The horse has a plain cloth without a number. The groom is the one from the yard, the riders are the same all season.
- Light: `Daylight.Dawn` (the sun 11 degrees high behind the infield) and `Daylight.Night` for two cards before sunrise, with the lamps on the posts lit.
  Mist is real fog (`Mist`, a `FogVolume`), breath and steam are puffs that follow the time (`Vapour`). A long lens against the sun
  takes little mist (`Scene.Mist`), or nothing else is seen.
- The small things (telephone, radio, television, breakfast, pool, wash rack, cat) are put together in code from rounded forms (`Stuff`, `Shapes`).
- What runs on the television is this game: `assets/textures/replay.webp` holds 48 pictures of a race of its own, cut from `race_demo.tscn` (`film=seed=5
  race=2 pause sky=Afternoon`, 28.2 s on, twelve a second, the part at 760,215 to 1264,593 of 1280x720), eight in a row.
- `demo=Morning seed=5 week=6 card=swim at=1.6` shows one scene at one moment.

## The prints

Every training card, every letter and every stakes race carries a hand-coloured print: ink lines, washes, hatching that follows the form, cream paper with a ragged edge.
None is drawn from a picture of somebody else. They are printed from the game's own scenes, in two steps:

1. `demo=Prints to=C:/dir [only=swim,letters/]` (`game/Dev/PrintRoom.cs`) poses each scene at its best moment (`Scene.Still`) and saves five plates:
   its colours, which way the surfaces face, how far away they are, the figures alone, and steam and breath on black.
2. `python tools/prints/press.py C:/dir [names] --out assets/prints` prints them. New files need `compress/mode=2`, `compress/high_quality=true`,
   `mipmaps/generate=true` and `detect_3d/compress_to=0` in their `.import`, else they flicker when they are small.

- A card's scene is the one it opens into when it is played, posed once more for the print: `Easel` is the camera when the usual one is not close enough.
  The picture grows out of the print. A letter's scene (`game/Mornings/Letters.cs`) exists only for its print.
- One stable colour per family of cards (`Words.FamilyColor`), the green of the game for letters.
- The figures are what counts: the press crops round them (`USUAL`, `WIDE`, own numbers in `FRAMES`), draws them with the thick line and full colour, and
  lets what is far away fade into the paper. Mist is lifted, because fog is grey on paper.
- Steam stays white paper with a few curls. Fireworks and lamps keep their colour (`NIGHT`). Dust is left out.
- A card is 178 by 270 units, its print 172 by 112 at the top, with two tabs over the corners: cost at the left, family at the right. The name has one
  line, what a refined card is called comes below it in italics. When the words need more room the print gives way at its sky.
- A letter's print is 620 by 232, and gives way when there are cards to choose from.
- A stakes race has a wide print, 812 by 232 (`game/Dev/PaintedRace.cs`, `only=races/`). A bot plays seasons until each of them has been run, and the
  picture is a moment of that race: `Shots` says on which part of the course, from where, in what light, and what a painter would add (crocuses, gas
  lamps, herons). Of all moments there the one is taken in which most horses are seen whole and apart. What belongs to the landscape goes through
  `Behind` or loses the figures' layer, else it is drawn with their strong line. Judge the compositions with `proofs=1` first.
- The three tracks from above are prints too (`game/Dev/CoursePlace.cs`, `only=courses/`), redrawn as a map: trees, stand and sails larger than they are,
  no mist. `CourseView` is the camera of the picture and of the line `CourseMap` draws on it, so the two always agree.
- The six barns one can begin with have a print each (`game/Mornings/Homes.cs`, `only=barns/`), 220 by 138: the real yard with its own colours, number of doors
  and name, in its own light, and what is said of the barn acted out in front of it. They are printed whole, without a figure cut out of the ground.
- The printer's ornaments (vines behind a number, head and tail pieces) come from `tools/prints/ornaments.py`, in black, and are inked by the page. The damask of the trophy room
  comes from there too: a tile that repeats without a seam.
- `demo=Cards percent=64 [refined=1] [showing=120]` hangs up all cards and logs the ones with the least room. Whoever adds a card or a letter adds its
  print; the smoke test looks for every one of them.

## The booklet

The condition book and the program are one printed booklet (`game/Ui/Booklet.cs`): two facing pages in a cloth cover, held by staples, shaded toward the
fold, with page numbers. Burgundy cloth for the condition book, green for the program. In the paddock it is folded over and shows one page.

- What is printed is ink: engraved headings (`Engraved`, once on a page and for its title only), a race's number on a block of vines (`Initial`), dots that
  lead from a word to its figure (`Leader`), a few words in the middle of a line (`Between`). Green for ordinary races, burgundy for stakes.
- What is written in pencil (`Say.Pencil`, the font Caveat) is yours: which of your horses is in, what the crew thinks of the chance, what you marked up.
  Nothing else is ever set in it.
- The races of a Saturday are tabs at the edge (`Booklet.Tab`): burgundy when one of yours runs, green when not, paper when the race has been run.
- A wide print never takes its height from its width while it is laid out: with a scroll bar beside it that goes on for ever and crashes the game.
- At the largest interface size a page is only about 560 units wide. Rows need a part that may be cut off (`Say.Cell(...).Wide()`).

## The racing paper

On a Saturday night the desk holds the Evening Furlong (`Ui/Newspaper.cs`, the page is `Screens/EveningPage.cs`) and what else lies about: a folder with
the cards on offer, the foreman's pad, next week's program, the photo of a win. One lamp lights it (`lamplight.gdshader`, over everything on the page).

- What is written in it comes from `core/Season/Paper.cs`, out of the results alone: the headline, the line under it, the story, the captions. It says
  nothing a chart would not. The same season gets the same paper; `tests/core/PaperTests.cs` reads eight seasons of it.
- The photo is of the race itself (`Race/PressPhoto.cs`): it builds the track once more, tries moments and places to stand, and keeps the view that shows
  your horse whole, large, in front and in a good moment of its stride (0.29 or 0.79 of it). Won or lost by less than a length: at the wire, with the
  stand behind. Otherwise in the stretch. It is made while you still read the chart. Races that have been run leave their steps only until the next
  Saturday and never in a save, so after loading a portrait or the photo from the winner's circle stands in.
- Black ink only, in dots (`newsphoto.gdshader`), over the whole range from paper to ink. In colour only on Cup Day, when one of yours has won: then the name
  of the paper is red too, the headline takes two lines, and the photo the whole width.
- Three columns of the same width with lines between them, and two where there is little room. Type is Domine, headlines Playfair, the name of the paper
  UnifrakturCook. Small notices (`data/notices.json`) fill the last column.
- Pencil is yours here as well: a ring round the races you had a horse in, names beside next Saturday's.
- The paper is grey, not cream, so that the program and the cards stay the warm things on the desk.
- `demo=Evening seed=5 week=5 until=win` opens one, `demo=Press seed=5 week=1 count=12` hangs many photos on a wall.

## The sales ring

The horses for sale are led round the ring of a sales pavilion in the evening (`Sales/SalesRing.cs`), and you read the catalogue beside it
(`Screens/SalesPage.cs`): a leaf for every lot, and a last one about your own horses and what they would bring.

- The ring is the only bright place. One light comes from over the ring, one from over the desk for the outline of the horse, both with shadows; the dust
  under the wheel of lamps shines (volumetric fog). Buyers and walls stay in the half-dark, and the evening is blue in the windows.
- The house has eight sides and comes from `tools/blender/env/build_sales.py`. The two sides where the camera stands are left out.
- Its air belongs to the camera (`Camera3D.Environment`), not to the world: the yard keeps standing, hidden, behind the other pages, with the morning in it.
- One horse at a time. When you leaf, the lights go down (0.2 s) and come up with the next one already on its way past you; with calm motion it is simply
  there. The number of the lot sticks on both hips (`HipNumber`, a decal at `HorseFigure.Hip`) and stands on the board over the auctioneer with the price.
- The catalogue is print: number, name, a pedigree with its brace, the last races. What you make of it is in pencil, what your vet has found on the green
  slip clipped to the page, with the five abilities. A horse you have bought keeps its leaf with SOLD stamped across, and every lot keeps its number.
- All lots lie on cards under the ring, so that picture, price and your own estimate can be compared without leafing.
- Everybody comes in the opening week of a meet. In other weeks half of the steps are empty.
- `demo=Sales seed=5 week=9` opens the sale of an opening week, `seed=5 week=1` one with stalls and money to buy.

## The names board

The standings hang on a painted board beside the paddock (`Race/NamesBoard.cs`), in the morning before the races, in the afternoon on race day and in
the evening light afterwards. The leaflet at the left (`Screens/StandingsPage.cs`) says what the season is about, which horses to beat, and the results.

- Every track has painted its own: green with cream at Cinder Creek, navy in a white frame at Alder Point, burgundy in walnut at Old Meridian.
- The nine stables that race here all the time have a plank each, painted in the colours of their silks (`BoardPaint.Plank`). Letters take the second
  colour, made darker or lighter until they can be told from the ground. Visitors are on the board only once they have won, in chalk on the slate.
- What stays is painted (title, heads, names), what is counted hangs on hooks as enamel numbers (place, wins), what changes every week is chalk (seconds,
  thirds, points, purses, the arrows for places won and lost). Yours is the one with a brass edge, a brass number and yellow chalk.
- After a day of racing the board first shows how the names hung before it, and then rehangs them, from the bottom up, with a knock for each
  (`NameBoard.Of` in `core` knows who was where). It does so once; with calm motion the names simply hang where they belong.
- All lettering is drawn flat into pictures of 560 dots to the metre (`BoardPaint`), and the shaders `board_face` and `board_sign` lay it on wood, slate
  and enamel. The height of a hook, the size of a plank and the columns are constants in `NamesBoard` and must match `build_board.py`.
- The place is the paddock with nobody at the fences (`RaceShow.Occasion` 0): up to three of your own horses are walked round behind the board.
- `demo=Standings seed=5 week=8` opens the green board with many visitors, `week=13 until=runner` the blue one, `week=20` the burgundy one.

## The tack room

Deck & Crew is the tack room of the barn (`Barn/TackRoom.cs`, `Screens/DeckPage.cs`), looked at straight from the front: the deck is pinned to its wall,
the tack hangs under it, and the crew sits at the long bench.

- The room is built for one size of the window and again when that changes. Everything has its place in the picture: it is laid out in points of the screen
  and put where the camera sees that point (`At`, `On`; 270 points for a metre at the wall). Nothing is ever cut off or scrolled.
- `Pinboard` gives the cards their places: a group for each family under its painted sign, in one to three rows, as large as they will go. Families
  of many cards lie over each other like a hand. Equal cards hang from one pin, with a tag that counts them.
- The cards are the same drawings as everywhere (`CardView`), drawn once into one picture (`Still`) and laid on bent paper (`pinned_card.gdshader`). The one under
  the mouse is shown large, with a line about the work under it.
- A card that has come since you last looked is brought to the wall and pinned up before your eyes, with a knock. With calm motion it simply hangs there.
- The boards are green in every barn, with a little of the house's own colour in the paint; rails, bench and drawers are in the house's two colours. One bridle
  hangs there for every horse, with its name on brass, then halters on the free hooks, and your silks where most of them can be seen.
- Everyone on the payroll sits at the bench with the things of their work (`Stand`, `Mornings/BenchStuff.cs`) and a slip under them that says what they do. Nobody's face is
  hidden by what they do. Free places have a saddle, the grooming box, the radio and the cat.
- The sun comes through a window outside the picture, from the left in the morning, from the right on race day. In the evening it is the moon, and the
  lamp leaves the corners dark. The lamp is nearly white and stays under the level at which cream paper loses its print.
- `demo=Barn seed=5 week=9` and then the page shows a small deck, `demo=Barn seed=9 week=24 barn=claiming plan=claiming` 26 cards and a crew of four.

## The album of a horse

A horse's page is an album (`Screens/HorseAlbum.cs`): cloth with brass on its corners, leaves of cream card laced with a cord (`Booklet.Album`), index tabs with
a horse, a leaf and a cup. Photos have a white edge and are held by four paper corners (`Corners`). What is written beside them by hand belongs to the barn.

- **The horse** stands on the lawn before its own barn, stood up as for a buyer: the feet apart so that all four legs are seen (`HorseFigure.Rest`, `apart`), the groom always
  on the far side of its head (`Barn/Showing.cs`). One drags to walk round it, and the wheel comes closer. It never turns on a plate: the one who looks moves. A rival
  stands before its own barn, in the colours of its house.
- **Its races** are a strip of photos, the newest first. They are taken again from the charts (`Race/Remembered.cs`): in the last furlong everybody is where the chart has them, with
  the number, the rider and the silks of that day. How they got there is made up, and so is the company in races nobody wrote down. The winter is black and white.
  A click shows one large, on a card with scrolls in its corners, with what the chart says.
- **Its family** is an engraved oak (`Screens/FamilyTree.cs`): the horse on the trunk, the sire at the left, the dam and her sire at the right, names on ribbons. The oak is cut by
  `tools/prints/oak.py`; the places of its frames stand there and in `FamilyTree`. The heads are the real figures under the burin (`Studio.Cut`, `burin.gdshader`): lines run
  round the form and swell with the dark, creases and edges are drawn, level lines behind. White in that picture is ink. What nobody ever saw is
  drawn by lot from the name, but a grey always has a grey parent.
- Beside the trunk stand the horses of the season with the same sire or the same dam's sire. They are links; one comes back with "Back to".
- Everything about it that can be known is on the first leaf. Of a rival nobody has watched that is little, so its photos stand in rows of two.
- `demo=Horse seed=5 week=9` shows an own horse, `lot=1` one of the sale, `focus=40` a rival, `scouted=1` one a clocker has watched, `demo=Gallery shot=Cut` the engraved heads,
  `demo=Press week=1 again=1` photos from the charts beside the real ones.

## The road between meets

Between two meets the country lies there as a painted map with everything standing on it (`Road/RoadMap.cs`), and the letter, the diary and the people who ask for work lie on
the map. When the vans are loaded the papers go away and we drive along to the next track; the next season comes with the vans.

- **What is where** stands in `data/country.json`: tracks, roads, rivers, hills, towns and names, in metres on a table of 48 by 27. A new place goes in there, and nowhere else.
- **The painting** is made from it by `python tools/prints/country_map.py` (numpy and scipy): the lines of the pen in one picture (`ink.webp`), the washes of the three seasons in three others, so
  that the same lines stand over every season. It also writes the lie of the land (`lie.webp`, which must stay lossless and without mipmaps) and the list of trees, houses and
  beasts (`assets/models/country.json`). Ink and washes are imported like the prints. `--look sheet.png` makes a small proof first. No letter is ever covered by a tree.
- **What stands on it** are simple models from code (`Miniatures.cs`): walls in one colour, roofs in another, no shine. They become a drawing because `pen.gdshader` goes round
  everything solid with a line of ink. Whatever should have no line (smoke, dust, petals) needs a see-through material.
- **The season** is a line that runs along the road (`front` in `country.gdshaderinc`). Behind it washes and leaves have changed; where it passes, blossom or leaves fly up.
- The light comes from the front left, like the shading of the painted hills. No lookup table here: painted colours stay as they were painted.
- The barn's vans are painted like its stable doors, three horses to a van, with their coats in the windows; the pick-up brings the hay and the goat. The red pencil line is the
  way so far, the dots are the way ahead.
- The trip takes ten and a half seconds. A click, Escape or "Go on" ends it, with calm motion the camera stays where it is, and without training scenes there is none.
- `demo=Between_Meets seed=5 week=8 phase=Break` shows the first break, `seed=9 week=16 barn=claiming plan=claiming phase=Break` the second, `stalls=5` one with too many horses, `nobody=1` one
  where nobody asks for work; `scenes/dev/road.tscn` the map alone.

## The trophy room

A season ends on a winter evening in a panelled room (`Barn/TrophyRoom.cs`). At the left the yearbook lies over it (`EndScreen`), everything else is what the season left behind.

- **Every win hangs on the wall** as the photo from the winner's circle, in the order they came, a stakes win in gilt, the others in dark wood. One or two of them, the greatest, are
  large and have the horse's name by hand on their card. The grid finds itself for any number up to thirty (`Arrange`). Nothing won: a hook, and a pale patch on the cloth.
- **A cup for every stakes race** stands on the mantel, the greatest in the middle. Without one the clock stands there. A plank under the ceiling for every meet you led.
- **The horse of the season** is the one that brought home the most: its portrait hangs over the fire, with its name lettered on the canvas.
- When the barn had to close early (`Shut`) there are embers instead of a fire, no garland, no lamp, and things are half packed.
- Whatever hangs or stands there comes a little nearer under the mouse and says what it is; a click shows the photo large, and one can leaf on from it. The lines of the
  yearbook hold up their picture on the wall the same way.
- **The light** is the fire: a warm one that flickers from the grate, a weak lamp of the room without shadows from the beams, small lamps over the pictures. The night at the window
  is the only cold colour. Brass, gilt and cups need something to reflect, a sky of their own that is never seen (`den_shine`).
- **Materials are shaders**, seen this close: `den_wood` (grain along the piece), `den_cloth` (damask from `tools/prints/ornaments.py`, a horseshoe in every mesh), `den_gilt` (carved
  leaves under gold, red clay where it is worn), `den_floor`, `den_rug`, `den_night`, `den_photo`. Flames are cards with `den_fire`, the glow under the logs is `den_ember`.
- The room is seen straight from the front and built for one size of the window; it is built anew when that changes. The window shows more of itself the wider the screen is.
- `demo=End seed=5 week=24 phase=Over` (one title), `seed=7 barn=star plan=star` (seven cups), `seed=7 plan=bigbarn` (title and Cup), `seed=3 barn=claiming plan=claiming` (three titles),
  `seed=2 plan=careless` (no stalls) show it; wait 420 frames until all photos are taken.

## The title page

The game opens in the dark. The words are there first, then the sun comes up behind the hills and a horse gallops out of the mist toward you, goes past, and you ride along
(`Screens/TitleScreen.cs`, `Race/Daybreak.cs`).

- It is a race with one runner: the track, the horse, its hoofprints and its breath are those of the races, and the picture follows from the time alone (`ShowAt`). The horse goes
  five times round, about seven minutes; when nobody has done anything by then, night falls and the morning begins again.
- **It is your morning**: the track and the leaves of the meet your newest season is in, your colours, and the horse that has won most for you in it, with its name on brass in the
  corner. Before the first season it is summer at Alder Point, with a chestnut in the colours a new stable is offered first.
- **The light is the story.** The sky is painted anew as the sun rises, the mist glows toward it and thins out, a bank of it lies across the end of the stretch until the horse has
  come through. The brighter the sun, the less it lights the mist, or that burns out to white. Whatever crosses the sun is a flat dark outline without mist on it (`geese_far`).
- **The name stands in that light too** (`title.gdshader`): cold letters that the sun reaches from the right. Under the words lies what is left of the night (`night.gdshader`): a
  veil that multiplies, so a pink sky turns violet there and not grey.
- What can be done is listed like the runners of a race, each line with its saddlecloth, the likeliest first and larger. Point at a line and the horse wears that number.
- The picture is built bit by bit once the words stand (`Daybreak.Build`), because loading a track takes a second. With calm motion it is one still moment (`Best`).
- `demo=Title` opens the page; `demo=Barn seed=5 week=21 slot=1` before it leaves a season on the desk.

## Choosing a barn

A new season is filled in on a form (`Screens/NewSeasonScreen.cs`), and between the papers stands what you are filling it in for (`Barn/Fitting.cs`): the yard
as it will be on the first morning, painted in your colours, with a rider in front who has your jacket on.

- Nothing in the picture is a stand-in. The horses at the doors, their names on brass, the one out on the lawn and its groom are those the season's number
  brings (`SeasonEngine.HorsesOf`); a unit test holds that to the season that opens. Another barn or another number dissolves into the next one.
- Whatever is changed on the form is changed out there: dyes and patterns on the rider, the groom's shirt, doors and board, the name on the gable while it is
  typed. The rider looks down at the new jacket, turns once round in it and smiles, and can be turned by hand.
- One camera shows both: it stands at the height of a chest, the rider fills two thirds of the picture's height, and the barn's board lies under the upper edge.
  `Fitting.Aim` works out the places from the part of the screen that the papers leave free, so nothing is hidden in any window.
- The left paper has the prints of the six barns and the facts, the cards that only this barn starts with are held like a hand, the right one is the form:
  printed hints in italics, your own writing by hand, and your name again as the signature at its foot.
- `demo=New [calm=1]` opens the page.

## Portraits of the people

Every rider, every trainer, everybody who may apply for a job and Dot, the foreman, has a drawn portrait in the manner of the prints. Nobody is drawn
after a real person, a photograph or somebody else's picture: `tools/prints/sculpt.py` models each head out of distances (skull, jaw, nose, lids,
hair, hats, collars), and `tools/prints/portraits.py [names]` prints it into `assets/prints/faces`. Import settings as for the prints.

- What somebody looks like stands in `data/faces.json`, one line each. The upper fields are for the figure at the track as well (`Faces.Of`,
  `Faces.Trainer`), so the trainer in the paddock wears the hat of the portrait; under `print` is what only a drawing can tell: features from -1 to 1
  (`long wide jaw chin cheeks nose hook tip ears brow eyes lids mouth lips smile neck heavy brows`), `hair`, `hat`, `wear`, `glasses`, `ring`, `freckles`.
- Head and shoulders, three quarters to one side, fading out toward the bottom. Behind it one loose wash: dusty blue for riders, sage for trainers,
  straw for the crew. Riders are bareheaded, in the silks they ride for most, with a white stock.
- The crew goes by first names (`Faces.File`): each of the forty in `data/names.json` is one person, and no two in a barn share a name.
- The player has a name but no face: a back, a hat and a tweed coat (`Portrait.You`).
- `Portrait.Of` is for paper, `Portrait.Card` for everything else, `Portrait.Cameo` shows only the head, for places under 50 units.
- Whoever adds a rider, a trainer or a first name adds a line and draws it; the smoke test looks for every one of them.

## Written over a race

The race fills the screen; what is written over it (`game/Race/Hud`) keeps to the edges and is seen through:

- One dark strip of 46 px along the bottom edge: every runner in its silks (`Badge`), with its cloth number and the lengths
  it is behind, in the order they run. The player's own stand on burgundy.
- In the upper right corner the clock, how far there is to go, the last two fractions, and the course as a thin line with a
  dot for every runner. No box: the corner is a little darker (`Shade`), and letters have a soft dark edge (`OverPicture`).
- The caller's words stand over the strip like a subtitle.
- Title and buttons are there while the mouse moves, a key is pressed or the race is paused, and fade after 2.4 seconds.

## Seasons

Every meet has a time of year (`TimeOfYear`, after the meet's id), and everything that grows takes its colours from
`game/Nature/Foliage.cs`: one palette for spring, summer and fall.

- Spring at Cinder Creek is fresh green and pink blossom, summer at Alder Point deep green, the fall at Old Meridian red,
  gold and rust with a lower, warmer sun.
- The trees are the same models all year. Their light and shade come from the model, their colour from
  `leaves.gdshader`, which mixes two colours of the palette for each tree. Folds go blue in a green crown, wine in a red
  one, mauve in a pink one.
- What a tree sheds lies round its foot (`carpet.gdshader`), over the lawns (`litter_at` in `courses.gdshaderinc`), as
  single petals and leaves on the blades near the camera (`fallen.gdshader`), and drifts through the air
  (`drift.gdshader`). Courses and paving are kept clear of it.
- The hills on the horizon carry the woods of the season.

## Buildings

Each track has its own stand, and `Architecture` (`game/Race/Scenery/Architecture.cs`) says which, with the colours its
barns, tote board and finish post take from it.

- Cinder Creek, the railway town: brick with limestone bands, a row of arched iron roofs with fan windows, two square
  towers. Alder Point, the lake: white boards and lattice, a navy striped awning, a terrace with parasols on the roof, two
  round turrets. Old Meridian, the old park: limestone, a gallery over the benches, a slate mansard with copper-hooded
  windows, and a clock tower whose hands show the time of the card.
- The models come in 12 m sections from `tools/blender/env/build_stands.py` (`NAME_mid`, `NAME_end` with its tower outside
  the section, `meridian_tower` for the middle). All share the seating of `build_stand.py`, so the crowd fits any of them.
- The stand turns its back to the sun. The soft light from the camera, made for the horses, falls on stand and crowd, too.
- Every race opens with three seconds along the stand (`Director.Opening`), then goes to the gate.
- What stands behind a gate is seen at eye level by everybody who watches a race from there, so no wall is bare. The streets of Cinder Creek (`Streets.cs`, meshes made by the
  code): brick houses with windows on all four sides, steps and painted doors toward the track, yards with the washing out, allotments at the end of a row and an old painted
  advertisement on its last wall. The ground under them is level (`Streets.Off`), trees keep out of them. Signs say what is sold, never a name.
- To see every start of a track in one run: `race_demo.tscn` with `eval get_tree().current_scene.Over("cinder", "Dirt", 6.0)`, then `Seek(4.0)`.

## Rain

A rainy day is a look of its own, not the dry one with streaks over it:

- `Daylight.Rain` is low and dark, with a pale band at the horizon and curtains of rain in the distance. Silks and
  umbrellas are the strongest colours in the picture.
- Soaked ground mirrors. `puddle()` in `courses.gdshaderinc` says where water stands: in long sheets on a sealed dirt
  track, in the hollows of the grass. There the ground shader throws back more than water does, and screen reflections
  are on, so horses and rails stand in it upside down.
- Three layers fall: single streaks near the camera, two veils further off, and small crowns where drops land. Every hoof
  beats a splash out of the ground (`splash.gdshader`).
- Mud has the colour of the track's own earth. Those who run behind others end up brown from the front; the leader stays
  clean (`RaceField.Splash`). Numbers on the cloth stay readable.
- Most people on the lawn have an umbrella up, and there are fewer of them. The benches under the roof are as full as ever.

## Shared rules for every model

- Built by a script in `tools/blender/` for **Blender 4.0** (`blender --background --factory-startup --python ...`). The
  `.glb` in `assets/models/` is output and is never edited by hand. Scripts are seeded and repeatable.
- Metres. In glTF/Godot: **+Y up, model faces +Z**, feet at `y = 0`. Apply transforms.
- Smooth shading with sensible hard edges. Named materials with flat base colours; the game assigns final materials by name.
- Look at every build (`glb-sheet MODEL --engine workbench --size 320 --out FILE`), then again after import in Godot.

## Horse: `assets/models/horse.glb`

One adult thoroughbred, used for every horse in the game; coat, markings and size vary in the shader and by scale.

**Proportions** (standing square): 1.63 m at the withers; point of shoulder to point of buttock about 1.62 m; depth of
girth about 0.74 m, belly tucked up behind; elbow to ground a little more than half the height. Long sloping shoulder,
clear withers, long lean neck set on high, a dry refined head about 0.62 m long with a tapering muzzle, big jaw, large eye
and alert ears. Powerful rounded hindquarters, long gaskin, well-angled hocks near 0.55 m, long forearm, flat knees, short
cannons, sloping pasterns, small hooves. Lean and fit, not heavy. Muscle shown by broad planes (shoulder, triceps, chest,
stifle, gaskin), not by fine lines.

**Mesh**: node `Horse`, one skinned mesh, 8,000 to 14,000 triangles. Surfaces by material name: `Coat` (body), `Hair`
(mane, forelock, tail; full shapes with some thickness, no alpha cards), `Hoof`, `Eye`. At most 4 bone weights.

**Masks for the coat shader** (export them all; do not bake a coat colour in):

| Attribute | Meaning |
|---|---|
| `COLOR_0.r` | Points: 1 on the parts that are black on a bay (lower legs from hoof fading out above knee and hock, muzzle, ear rims), 0 elsewhere, soft edges |
| `COLOR_0.g` | Baked occlusion and form shade, 1 = open. Deep in the armpit, groin, under the jaw, between the legs |
| `COLOR_0.b` | Dapple area: 1 on barrel, shoulder and quarters, fading to 0 at legs, head and belly line |
| `UV0` | Face map for markings, only on the front of the face: `u` across the face (0.5 = midline, 0 to 1 = eye to eye), `v` from 0 at the poll to 1 at the lip. Everything else (2, 2) |
| `UV1` | Leg map for socks: `x` = leg (1 left fore, 2 right fore, 3 left hind, 4 right hind, 0 none), `y` = 0 at the hoof top to 1 at the knee or hock |

**Muscles and coat**: the model carries the broad planes, `assets/textures/horse_relief.png` the rest: muscles, tendons, veins and
the bones of the face as a relief drawn from the side (`tools/textures/horse.py`), laid on by resting place and turned with the
skin. `assets/models/horse_hair.json` says how the hair lies; the relief's strands and the tangent of the mesh come from it, and
`horse.gdshader` stretches the shine across it in the colour of the coat (`sheen`): gold on a bay, copper on a chestnut, blue on a
black. No plastic highlights.

**One of its own**: `Coats.Own(look)` gives four numbers that never change for a horse. They shape its star or blaze, the edge of its
socks, dapples, a crest, a hollow or an arched face. `HorseLook.Build` widens quarters and shoulder or leaves them lean. `Gear.Of`
picks what it wears from the same numbers: bridle, sheepskin roll, bandages, in its stable's colours. Blinkers come from the game only.

**Skeleton** (`Armature`), rest pose standing square. Names are the contract:
`Root` (ground, never animated) > `Body` (centre of the barrel; carries bounce and pitch) >
`Pelvis`, `Spine`, `Chest`; `Chest` > `Neck1` > `Neck2` > `Neck3` > `Head` > `Jaw`, `Ear.L`, `Ear.R`;
`Pelvis` > `Tail1` .. `Tail5`; `Chest` > `Scapula.L` > `Humerus.L` > `Radius.L` > `CannonF.L` > `PasternF.L` > `HoofF.L`;
`Pelvis` > `Femur.L` > `Tibia.L` > `CannonH.L` > `PasternH.L` > `HoofH.L`; the same with `.R`.
`Body` also carries `Saddle`: an unweighted bone at the seat, whose rest axes are the model's axes.

**Clips** (30 fps, in place, `Root` still, first and last key equal for loops):

| Clip | Notes |
|---|---|
| `gallop_left-loop` | The most important clip. One stride, exactly 1.0 s long; the game sets its phase from ground speed. Left lead |
| `gallop_right-loop` | Mirror image, right lead |
| `canter-loop` | One stride in 1.0 s, for pulling up and the post parade |
| `trot-loop` | One stride in 1.0 s, legs in diagonal pairs, 2.75 m |
| `walk-loop` | One stride in 1.0 s, four even beats, head nodding |
| `stand-loop` | 6 to 8 s. Breathing, weight shift, an ear turning, a tail swish |
| `alert-loop` | 4 s. In the gate: gathered, head up, small shifting |
| `break` | 0.8 s, once. From `alert` sitting back on the hocks and driving out into `gallop_left` at phase 0 |
| `stall-loop` | 8 s. Relaxed over a stall door: neck lowered a little, looking around, ears, a slow chew |
| `shod-loop` | 8 s. Stands with the left forefoot held up |

**The gallop.** Four beats, then a gathered suspension. One stride covers **7.1 m** at racing speed and takes about 0.43 s.
On the left lead, as a fraction of the stride:

| Limb | Lands | Leaves |
|---|---|---|
| Right hind | 0.00 | 0.21 |
| Left hind | 0.11 | 0.32 |
| Right fore | 0.31 | 0.51 |
| Left fore (lead) | 0.45 | 0.65 |
| All four off the ground, legs gathered under the body | 0.65 | 1.00 |

While a foot is down it moves straight back under the body at constant speed (7.1 m per cycle, so about 1.45 m of travel
in stance) at ground height: this is what stops sliding, and it must hold to within 2 cm. Swing legs fold: knee to about
90 degrees with the hoof near elbow height; hind hoof to 0.4 to 0.5 m. The fetlock sinks deeply at mid-stance. The pelvis tucks before the
hind feet land and extends as they push. The body bounces about 5 cm and pitches about 4 degrees: forehand up as the hinds land,
down over the fores. Neck long and low, about 30 degrees above level, reaching out and down over the fore stance and rising in
the suspension. Tail streams. Ears half back.

## Jockey: `assets/models/jockey.glb`

About 1.6 m tall standing, slight. Own skeleton (`Armature`), whose origin sits on the horse's `Saddle` bone. Meshes by material: `Silk`
(torso and sleeves), `Cap`, `Breeches`, `Boot`, `Skin`, `Goggle` (over the eyes) or `GoggleUp` (on the cap), `Chin` (the strap), `Glove`. 3,000 to 5,000 triangles.
`UV0` on `Silk`: torso `u` 0 to 1 around with 0.5 at the middle of the back, `v` 0 at the waist to 1 at the collar; sleeves use `u` 2 to 3 around and `v`
0 at the shoulder to 1 at the cuff. The game draws silks patterns with it. No whip.

Clips: `ride-loop` (1.0 s, same phase as the gallop: racing crouch, seat off the saddle, back flat and quiet, knees and hips
taking the bounce, hands following the horse's head), `drive-loop` (1.0 s: lower, arms pushing with each stride), `sit-loop` (4 s, upright in
the gate), `easy-loop` (1.0 s, standing in the irons after the wire), `post-loop` (1.0 s, up and down with the trot), `salute-loop` (4 s, one arm up)
and `pat-loop` (1.2 s, bent over the neck).

## People: `assets/models/man.glb`, `woman.glb`

Everybody on foot, and whoever sits on a pony, is one of two figures with all garments on it. `Person`
(`game/Figures/Person.cs`) wears some of them; `person.gdshader` paints face, cloth, buttons and seams from the resting
place of each point. All of them are invented.

- Garments, in the order the shader counts them: skin, short hair, bob, bun, shirt, trousers, skirt, calves, shoes, hands,
  vest, jacket, tie, flat cap, cap, felt hat, sun hat, helmet, a jockey's cap and its goggles (the ones of the rider in the saddle).
  `Outfit` says who wears what and in which colours.
- `Cast.For(job, rng)` dresses somebody for their work: outrider, gate crew, starter, groom, photographer, trainer, owner,
  official. The same stream gives the same person.
- They are modelled with the arms held out by 40 degrees, so that sleeves come free of the body. The clips let them down.
- Clips, all looping: `stand`, `hips`, `folded`, `walk`, `lead`, `hold`, `clap`, `cheer`, `photo`, `talk`, `point`,
  `brush`, `lean` (on a rail), `mount` (the origin on the seat), `sit` (on a bench), `cup` (something fine in both hands), `wave`,
  `shelter` (an umbrella in the right hand), `rub` (both hands on a back), `kneel` (hands at a leg), `shoe` (bent over a hoof), `carry` (a bucket at the right),
  `hose` (the right hand forward), `phone` (at the right ear). `walk`, `lead` and `carry` cover 1.30 m/s.
- Built by `tools/blender/build_people.py` from `person_shape.py` (form), `person_mesh.py` (garments), `person_rig.py`
  (skeleton, weights, movements). `person_data.py` works out the meshes without Blender.
- An arm swings, reaches for a place or holds a thing: `('hold', wrist, elbow's way, where the fingers point, where the palm looks)`. A camera at the eye (`photo`) lies at `CAMERA`
  from the joint of the head, and `HeldCamera` in the game puts it at the same place: change both together.

`Life` (`game/Race/Scenery/Life.cs`) puts them round the track: starter and crew at the gate, outriders on ponies,
photographers on the wire, grooms along the backstretch, and geese on the water that go up as the field passes. Children
with balloons are part of the crowd.

## Tack: `assets/models/tack.glb`

Skinned to the same bone names as the horse. Meshes: `Saddle`, `Cloth` (saddlecloth; `UV0` 0 to 1 on each side, the
number reading correctly from both sides), `Bridle`, `Reins`, `Girth`, `Blinkers`, `Stock` and `Blanket` (a pony's), `Roll`, `Halter`,
`Wraps` and `Flowers` (a winner's; `UV0` runs from the heart of a blossom to its rim, and numbers it). The game puts on what is worn (`HorseFigure.Tack`, `Saddle`, `Halter`) and joins it into one mesh. Materials, in the order
of the shader's pieces: `Leather`, `Steel`, `Cloth`, `Girth`, `Blinkers`, `Saddle`, `Iron`, `Stock`, `Blanket`, `Roll`, `Halter`, `Brass`,
`WrapF`, `WrapH`, `Flower`, `Leaf`.

## Environment kit: `assets/models/env/*.glb`

Separate files so the game can place them. Origin at ground level, on the piece's own reference point.

| File | What |
|---|---|
| `gate_stall.glb` | One starting-gate stall, 1.05 m wide, tiled sideways. Padded partition, front doors as nodes `DoorL`, `DoorR` hinged at their pivots, tail gate, number plate node `Plate` |
| `gate_end.glb` | Gate end frame with wheels and tow bar |
| `rail_post.glb`, `rail_bar.glb` | White safety rail: goose-neck post, and a 1 m bar tiled between posts |
| `pole.glb` | Striped furlong pole, 3.2 m, materials `StripeA`, `StripeB`, a ball on top |
| `finish_post.glb` | Finish arch or post with a round sign and a mirror |
| `grandstand_mid.glb`, `grandstand_end.glb` | Old-fashioned timber and iron grandstand in modules of 12 m: raked seating, columns, pitched roof, finials and bunting. Materials `Wood`, `Iron`, `Roof`, `Trim`, `Seat` |
| `tote.glb` | Infield results board, blank panel node `Panel` |
| `tree_a.glb` .. `tree_d.glb`, `hedge.glb`, `flowerbed.glb` | Soft rounded broadleaf trees, a poplar, a clipped hedge, a bed. Under 1,500 triangles each |
| `barn_stall.glb` | One stall front of a wooden shedrow, 3.6 m wide, tiled sideways: board walls, Dutch door with the top leaf open (opening 1.2 m wide, 1.3 to 2.5 m high), post, eave, nameplate node `Plate`, hook with a halter |
| `barn_end.glb`, `hay_bale.glb`, `bucket.glb`, `lantern.glb`, `saddle_rack.glb`, `wheelbarrow.glb` | Barn dressing |
| `winners_circle.glb` | Low hedge ring, sign, flower urns |
| `saddling_cinder.glb`, `saddling_alder.glb`, `saddling_meridian.glb`, `fence_*.glb` | The paddock of each track: eight saddling stalls with a gate in the middle, and a 3 m panel of its fence |
| `fountain.glb`, `tree_bench.glb`, `plinth.glb` | What stands in the middle of the walking ring |
| `yard_stall_a.glb`, `yard_stall_b.glb`, `yard_door.glb` | One door of the player's yard, 2.4 m wide, tiled sideways: with a flower basket or a lantern on its post. The door has a leaf below and two shutters |
| `yard_end.glb`, `yard_loft.glb`, `yard_vane.glb` | The end of the row, the gable with the hay door over its middle, the horse that shows the wind |
| `flower_tub.glb`, `pumpkins.glb`, `trough.glb` | What stands about in the yard |
| `sales_wall.glb`, `sales_door.glb`, `sales_post.glb` | One of the eight sides of the sales pavilion, 8.4 m wide and 10.14 m from its middle, one with the great door, and the post in a corner with its beam to the middle |
| `board.glb`, `board_plank.glb`, `board_edge.glb`, `board_tile.glb`, `board_hook.glb` | The names board (parts `Face` and `Slate` are painted by the game), a plank for a name, the brass round yours, a number, a hook. Pieces hang from their origin |
| `paint_pots.glb` | Three tins, a brush and a rag, for whoever is painting |
| `tack_bench.glb`, `tack_rail.glb`, `tack_hook.glb`, `tack_sign.glb`, `tack_pin.glb` | The tack room: 4.4 m of the bench (top at y = 0) and of the board for the hooks, a hook, a sign for a family of cards (`Plate` is painted by the game), a pin |
| `tack_bridle.glb`, `tack_halter.glb`, `tack_silks.glb` | What hangs from the hooks, hook at the origin, wall at z = 0. The silks are painted by the game (nodes `Body`, `Sleeves`, `Cap`) |
| `tack_saddle.glb`, `tack_box.glb`, `tack_soap.glb`, `tack_rugs.glb`, `tack_jar.glb`, `tack_slate.glb` | What lies on the bench: a saddle on its stand, the grooming box, saddle soap, folded rugs, brushes in a jar, a slate to write on (node `Slate`) |
| `den_wall.glb`, `den_breast.glb`, `den_hearth.glb`, `den_window.glb`, `den_curtain.glb` | The trophy room (`build_den.py`): 0.9 m of panelling with its crown, the chimney breast, the fireplace (z = 0 is the face of the breast, the firebox reaches 0.42 m back), a sash window, its left curtain |
| `den_grate.glb`, `den_fender.glb`, `den_irons.glb`, `den_basket.glb`, `den_garland.glb`, `den_candle.glb`, `den_clock.glb` | What belongs to the fire. `den_grate` has the nodes `Dogs`, `Logs`, `Ash` |
| `den_shelf.glb`, `den_chair.glb`, `den_lamp.glb`, `den_lamplet.glb`, `den_crate.glb` | Bookcase, wing chair, reading lamp (node `Screen` is its shade), the small lamp over a picture (node `Glow`), a crate for moving out |
| `sales_kerb.glb`, `sales_wheel.glb`, `sales_rostrum.glb`, `sales_stand.glb` | The padded edge of the ring, the wheel of lamps, the desk of the auctioneer with its board, and the steps for the buyers |

### Placing the pieces

Everything faces +Z and tiles along X. Ends are built for the +X side; use `Scale.X = -1` on the other.

| Piece | Origin | Step | Moving nodes (turn about Y) |
|---|---|---|---|
| `gate_stall` | Centre of the front-door hinge line | 1.05 m | `DoorL` +55° (+X side), `DoorR` -55°, `TailL` -54°, `TailR` +54° |
| `gate_end`, `barn_end` | At half the row's width from its centre | | `Vane` on the barn |
| `grandstand_mid`, `grandstand_end` | Module centre on the front wall | 12 m | `Pennant` on the end |
| `barn_stall` | Door centre on the wall face | 3.6 m | `DoorLow` -105° opens, `DoorTop` +171° shuts |
| `yard_stall_*`, `yard_door` | Door centre on the wall face | 2.4 m | `DoorLow` opens about its left edge, `ShutterL` 172° and `ShutterR` -172° shut |
| `rail_bar`, `rail_post` | Rail face | 1 m, a post every 3 m | |
| `hedge` | Centre | 2 m | |

Light and tones come from `game/Lighting` (see Light above). `scenes/dev/env_track.tscn` and `env_barn.tscn` show the kit.
