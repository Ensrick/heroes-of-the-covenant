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
   computer opponents alike. They return events, which the interface turns into pictures and sound.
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
| `Battles` | Arena, squads, the simulation, the battle AI |
| `Campaigns` | World state, commands, rules, events of the map, what each player knows, the world AI |
| `Balance` | Combat formulas, unit prices, simulated duels |

## How figures find their way

A squad chasing another shares one distance field over the arena, and each figure walks downhill on it. Figures push
each other gently but never block. So if a route exists, every figure finds it, and nobody waits behind a comrade on a
bridge. `BattleTests` fights through a bridge, a row of posts and a pocket to keep it so.

## How the world is drawn

The camera moves over an endless plane of cells. Each visible cell looks up the map tile it stands for, so a seam looks
like any other place. The furthest zoom is limited so that no tile can appear twice on screen.

A tile is much smaller than what stands on it. So the ground is drawn first, then all places, then all armies, each
from the back to the front. A click goes through the same layers the other way round and means the first thing that
covers it, its name included, and otherwise the ground.

## How far somebody goes and sees

`Torus.StraightStep` says how many movement points a step over open ground takes, and nothing else says how fine the
grid is. Marches, sight and all other distances are counted in movement points. The battlefield has constants of its
own.

A `TravelField` searches the world outwards from one tile, only as far as somebody asks, and gives the costs and the
ways to as many goals as they like. An army of the computer uses one of them for everything that it thinks about.

## Known limits

- All of the world on the screen is drawn again whenever it changes. That is fine for placeholders, not for final art.
- Saving during a battle is not possible. A battle that is waiting to be fought is saved.
