# Heroes of the Covenant

A fantasy strategy game about small bands of heroes, each bound to a god. You explore a world that wraps around in
every direction, turn by turn, and fight battles in real time with pause. Built with Godot and C#, free and open source.

**Status: early prototype.** The core loop can be played. All graphics are placeholders.

| Part | State |
|---|---|
| Wrapped world map, path preview, movement, fog, stealthy rangers | Works |
| Battles: squads, pause, 0.5x to 10x speed, retreat, automatic battles | Works |
| Experience, levels, healing, loot, save and load | Works |
| Temples, villages, recruiting, buildings | Works |
| Gold, and drink, armaments and crystal that turn into gold every turn | Works. Renown and followers are planned |
| Lairs that fill again, roaming creatures | Works |
| Computer opponent | Basic: explores, expands, recruits, builds, attacks what it expects to beat. Three levels of difficulty change only its income |
| Random maps | Work for all factions, with a fairness check |
| Factions from two elements, a culture and three races | 2 are ready-made, and you can put together your own |
| Content | 22 units, 12 spells, 8 buildings, 6 artifacts, 1 hand-made map |
| Magic | Champions cast the spells of their faith, 6 for Order and 6 for Chaos. The other 34 faiths have none yet |
| Artifacts | Works. They lie in the most dangerous lairs, and champions carry them |
| Mods | Packs of JSON files add units, factions, spells and maps, or replace them ([how](docs/procedures/make-a-pack.md)) |
| Map editor | Paint land, place temples, villages, lairs and starts, plan events, and play at once ([how](docs/procedures/make-a-map.md)) |
| Art, sound, music | Planned |

## Run it

You need [Godot 4.7.2 .NET](https://godotengine.org/download/archive/4.7.2-stable/) and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```sh
git clone https://github.com/Ensrick/heroes-of-the-covenant.git
cd heroes-of-the-covenant
dotnet build game/Covenant.Game.csproj
godot --path game
```

Windows builds of each change are attached to the [CI runs](https://github.com/Ensrick/heroes-of-the-covenant/actions).

**Controls.** World: click a tile to see the path, click it again to go. Right-drag or arrow keys move the camera, the
wheel zooms, Enter ends the turn, F5 saves, F9 loads. Battle: click a squad or drag a box to select, right-click to
move or attack, Space pauses. Esc opens the menu during your turn and in battle, with the size of text and buttons.

## How it is built

- `src/Covenant.Core`: all rules, as plain C# with no engine and no floating point. The same input gives the same game
  on every machine.
- `src/Covenant.Content`: loads and checks content, maps and saves, and holds the rules of the map editor.
- `src/Covenant.Cli`: checks content and plays thousands of battles to measure balance.
- `game`: the Godot project. It draws the state and sends commands. It decides nothing.
- `content/base`: units, factions, terrain and maps as JSON. The base game is loaded like a mod.

[ARCHITECTURE.md](ARCHITECTURE.md) explains the reasons. [docs/design](docs/design) holds the game rules.

## Contribute

See [CONTRIBUTING.md](CONTRIBUTING.md). Changing a unit needs no programming:
[docs/procedures/change-balance.md](docs/procedures/change-balance.md).

## Licence and credits

Code, data and documentation are [MIT](LICENSE). Art will come in separate packs, each with its own licence.

The game is inspired by the party-based fantasy strategy games of the 1990s. It is independently written, contains
nothing from any other game, and is not affiliated with any publisher.

Most of the code is written by an AI (Claude) under the direction of a human designer, who owns every design decision.
