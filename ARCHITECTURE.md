# Architecture

```
game (Godot) ──> Covenant.Content ──> Covenant.Core
                 Covenant.Cli ──────> Covenant.Content
```

Dependencies only point to the right. Core knows nothing about files, engines or clocks.

## Rules that must stay true

1. **Core is deterministic.** Integers only, its own random generator, no clock, no unordered iteration. Tests read the
   compiled code and fail on any floating-point instruction ([ADR 2](docs/adr/0002-deterministic-integer-simulation.md)).
2. **State changes only through commands.** `Campaign.Execute` and `Battle.Give` are the only doors, for players and
   computer opponents alike. They return events, which the interface turns into pictures and sound. What a player has in
   gold changes in `Campaign.Gold.cs` alone, and a test reads the compiled code for that too.
3. **Nobody peeks.** `Campaign.ViewOf` gives a player the campaign as they know it, with everything else left out. The
   interface shows nothing but this view, and the computer player decides by it.
4. **There is one battle simulation.** Played, watched and automatic battles run the same `Battle` class. Game speed
   changes how often it steps, never how far.
5. **Only `Torus` knows that the world wraps.** Subtracting two map coordinates anywhere else is a bug.
6. **Content is data.** No code names a unit, building, element, culture, race or terrain, or assumes how many there are.
   The open set is one content pack, and the [official content](docs/licensing.md) is another that nothing here may need.
7. **Random and hand-made maps share one format**, and nothing that reads it can tell them apart.
8. **Saves are snapshots.** They contain the map and the whole state, so later rule changes cannot rewrite the past.

## Where things are

| Folder in `src/Covenant.Core` | Contents |
|---|---|
| `Numerics` | Rounding, square root, random generator, state hash |
| `World` | Wrapped grid, terrain, pathfinding |
| `Definitions` | Records that content files fill in |
| `Battles` | Arena, squads, the simulation, the battle AI, what captains expect |
| `Campaigns` | World state, commands, rules, events of the map, what each player knows, the world AI |
| `Balance` | Combat formulas, unit prices, simulated duels |

## How figures find their way

A squad chasing another shares one distance field over the arena, and each figure walks downhill on it. Figures slow
each other but never block anybody who was sent somewhere: a push is always weaker than a step, and whoever stands and
fights is not pushed by those who come. So if a route exists, every figure finds it. Only whoever comes to join a fight
waits behind friends who stand in it, and that cannot jam, because those in front fight on. `BattleTests` fights through
a bridge, a row of posts and a pocket to keep it so, and `BodyTests` keeps friends out of each other.

Whoever looks for somebody close by asks the `FigureGrid`, which knows who stood on which tile when the step began. It
finds them in any order. So where it matters who comes first, the one with the lowest number does.

## How captains look ahead

An `Encounter` holds both sides of a battle before it begins. It never changes and knows nothing of the world around it,
so it can be played as often as anybody likes, on any thread. `Campaign` begins the real battle from one. `PlayerView`
makes one from what a player knows, with a seed of its own, so nothing that comes of it can betray the real dice.

In the game `Captains` plays a few battles for each of them in the background and sums them up in a `Forecast`. It
remembers every answer under the hash of the encounter. So whatever can change a battle belongs into that hash, and a test
counts the parts of a squad to make sure of it.

## How computers think quickly

A computer player decides about one order at a time, with a new `PlayerView` for each, so it never acts on something that
is no longer true. In a large world that is a few hundred orders in a turn, and from one to the next almost nothing
changes. So whatever takes long is kept with everything that it depends on, and used again only while all of that is
the same: ways over the map, hopes for undiscovered towns and what a building would earn in the `Findings` of a campaign,
and what follows from the content alone, like the way to a building, beside the `GameContent`. That makes the turns
shorter and never changes a decision: `SameDiceTests` plays whole campaigns to make sure of it.

## How the world is drawn

The camera moves over an endless plane of cells. Each visible cell looks up the map tile it stands for, so a seam looks
like any other place. The furthest zoom is limited so that every tile on the screen is nearer to its middle than any
copy of it. So no tile appears twice, and what stands on a tile is always drawn where its land is.

`LandLayer` holds the land in square patches. `LandPainter` paints each of them once, and after that the graphics card
only moves them. A patch is painted again when something in it looks different, like land that comes in sight.
`TileView` draws places, armies and names on top of it. `Scenery` knows what trees, mountains and buildings look like,
also those that `TownPainter` puts into the picture of a town.

`SceneryFiles` finds the pictures that packs bring for places. `MapScenery` puts them between the same places as the
ones that `Scenery` draws. Places of one kind share a still picture and a sheet. Their position gives them one of eight
starting frames. Only the pixels in the small textures of their moving parts change, so the map can stand still while
the parts move. The rules and the save know nothing about these pictures.

How a culture builds is a `BuildStyle`: the kind of its houses, and the parts in `BuildDef` if it says more. A single
painter in `Scenery.Landmarks.cs` puts keeps and temples together, and `Scenery.Roofs.cs` has the houses. `StyleOf` in
the content finds the side of a culture for a faith, for houses, clothes and shields. A place remembers in `BuiltBy` who
has built it. Nothing of that is ever asked by the rules, and it is no part of what players compare.

The land around a home can have colours that its people name. `Homelands` in Core says how much of which home a tile has.
It only knows where everybody began, and finds the closest home in the same way as the game finds who has built a place.
`LandColors` remembers its answers for one game or one map, and the map, the small map, towns and battlefields all ask it.
What belongs to a kind of land without being one, like the grass on a hill, goes with it through `Land.Fit`. `LandChecks`
refuses colours on which roads, woods or signs would be hard to see, and its rules about brightness hold in every mixture
of two lands, too.

`BattleGround` paints the land around a battle from the same tiles of the map, seen from closer by. It leaves out whatever
would hide a part of the field, and the rules know nothing about it.

`OverviewMap` shows the same world small, with one pixel for each tile. It asks the same `TileView` for land and marks, so
it shows nothing that the player does not know.

## How far somebody goes and sees

`Torus.StraightStep` says how many movement points a step over open ground takes. Marches, sight and nearly all other
distances are counted in these points, so that they do not depend on how fine the grid is. What does is listed under
[The grid](docs/design/world.md#the-grid). The battlefield has constants of its own, in `Arena`, and `Formation` says
how large it is for an army and where its squads line up. The simulation knows two sides and not who watches:
`FieldTurn` alone turns the field for the picture, so that the player is at the lower end of it.

A `TravelField` searches the world outwards from one tile, only as far as somebody asks, and gives the costs and the
ways to as many goals as they like. An army of the computer uses one of them for everything that it thinks about.

What a player has explored is a part of the state. `Knowledge` also lists it in the order of discovery, so that each
`Campaign` only has to add what is new to the map that it drew before, whoever discovered it.

## How figures are drawn

`Ground` holds the angle of the view. `FigureModel` puts a figure together from balls, turns it to where it looks and
draws the skin around them, so every direction and movement works without a picture. `LookDef` in the content says what
it carries, and `BattleActor` turns what happens in the battle into movement. The rules ask one thing of it, and only to
tell whoever watches: whether the mount of a dead rider can go on alone. `LooseMounts` then walks it off the field, and
nothing else knows of it.
What a culture wears comes to a look in `LookOf`, and `FigureModel.Dress.cs` draws it. `FigureModel.Bodies.cs` has all
bodies that are neither those of people nor of horses, hounds and cats, and wings, snouts and tails.
`Brush` draws all of them at once. In a large battle `FigurePainters` paints on several threads, each with a brush and a
model of its own, so whatever paints a figure may change nothing else.

A content pack can bring pictures for a unit instead, in `sprites.json`. `ContentLoader.Load` opens every sheet, side by
side, to see whether it fits. The game loads its packs with `LoadToPlay`, which only looks into the folders how long the
pressed sheets are: the first time, opening a file can take several thousandths of a second, however little one reads.
So `SpriteStore.Read` asks `SheetFile` once more before anything is shown, and whoever gets no picture does without.
`SpritePlayer` picks the frame: the battle says when a blow strikes or how long somebody lies on the ground, and the
frames before and after fit in between. `SpriteStore` reads the sheets in the background and drops those that nobody has
needed for a while, because all sheets of a unit can take more than a gigabyte. `SheetPress` makes them a quarter as
large, in a format that graphics cards read as it is. Until a sheet is there, the last frame stays, or the figure of
`FigureModel`. The dead must not depend on that. So `BodyPictures` cuts the last frame of every death out of its sheet
when a battle begins, and these small pictures stay in memory until it ends. `BattleSprites` draws them and gives clear
blue the colour of the side. `Stills` cuts a single frame out of the sheets for cards and buttons. `LargeFigure` shows a
squad large in the panel of a recruit: first such a still, and once `LargeSheet` has read the portrait or the usual
sheet in the background, that one moving. There is never more than one large sheet in memory. On the world map
`MapFigures` shows the leaders of armies with the same sheets, on a layer between the map and its signs. In a town the
guards are single frames, and the people are figures. What somebody throws can have sheets too, and starts from the hand
that the sheets of a throw name. `BattleEffects` moves it and asks `BattleSprites` to draw it.

A breath is not remembered like a spell, because something can stop it at any moment. So `BattleView.Breaths` asks the
battle for every picture who breathes now, and which places of the strip it reaches. `SpellPainter` draws several spells
one after the other there, so that it burns from the first moment to the last, however long it takes.

## How it sounds

`SoundCue` lists everything that can be heard, and `sounds.json` in a content pack says which files belong to each. Only
the interface knows about sound: `SoundPlayer` plays what an order of the player or a moment of a battle calls for, from
where it happens on the screen. A pack without sounds makes a silent game, not a broken one.

## What the engine is given

An exported game lets go of an object as soon as it has passed it on. If garbage is collected in that moment, the object
can be gone while the engine still takes it over, and Godot 4.7 cannot deal with that
([godot#125198](https://github.com/godotengine/godot/issues/125198)). Then the game crashes, or it logs "Handle is not
initialized" once or twice, much later and somewhere else.

So whatever is new and kept by nobody else goes through `HandOver`: style boxes, icons, and the clicks of the self-test.
`game/BannedSymbols.txt` forbids the direct calls. Anything else that is not a node, like a font, a material or a
texture, belongs into a field, or `GC.KeepAlive` follows the call. The same goes for a name, a path or a list that is
only made for one call: a field or a `using` keeps it. Names that the engine knows by then, like "panel" or "font_size",
are safe.

`verify.ps1` cannot show any of this, because code for debugging keeps everything until a method ends. That is why the
self-test gives the engine many things while garbage is collected, and why CI looks for errors in what an exported game
logs.

## Known limits

- Saving during a battle is not possible. A battle that is waiting to be fought is saved.
- On Linux an exported game logs errors about `tree_exited` and `focus_entered` when a list or an explanation goes away.
  Godot does that by itself ([godot#89657](https://github.com/godotengine/godot/issues/89657)), and it harms nothing. CI
  lets exactly these pass until the game moves to Godot 4.8.
