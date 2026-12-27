# Heroes of the Covenant

A fantasy strategy game about small bands of heroes, each bound to a god. You explore a world that wraps around in
every direction, turn by turn, and fight battles in real time with pause. Built with Godot and C#.

This repository holds the open engine of the game, with a small open set of content: enough to play whole games, to make
maps and mods, or to build something of your own. The story, art and music of the finished game will not be open. See
[what is open and what is not](docs/licensing.md).

![The world around a capital between hills and mountains, with a temple, a village, hamlets and
camps](docs/pictures/world.webp)

**Status: early prototype.** Whole games can be played. All graphics are placeholders, which the game draws itself.

| | |
|---|---|
| ![A town in which every building stands, and what its followers work at](docs/pictures/town.webp) | ![Two armies in battle, one with shields and one with great weapons](docs/pictures/battle.webp) |
| Towns grow building by building, and followers work there, join your armies or stand guard. | Battles run in real time, and you can pause them whenever you like. |

| Part | State |
|---|---|
| Wrapped world map, path preview, movement, fog, small armies that are hard to see | Works |
| Battles: squads, pause, 0.5x to 10x speed, retreat, automatic battles | Works. Simple figures drawn by the game stand in for the art to come |
| Experience, levels, healing, loot, save and load | Works |
| Towns, temples, villages, recruiting, districts and guilds | Works. Pictures of towns drawn by the game stand in for the art to come |
| Gold, and food, drink, armaments and crystal that turn into gold every turn | Works |
| Fame, and followers who travel from the villages to the towns, work there, join armies and guard places, also where you send them | Works |
| People who defend the village, town or capital where they live | Works |
| Lairs that fill again, roaming creatures | Works |
| Mercenaries and merchants who walk the map, visit every player in turn, and deal with armies on the road | Works. Patrols and legendary creatures are planned |
| Computer opponent | Basic: explores, expands, recruits, builds, attacks what it expects to beat, and keeps away from what it does not. Four levels of difficulty change its income, and on the two easier ones fewer people defend its places |
| Random maps | Work for any factions and any number of players, with a fairness check |
| Factions from two elements, a culture and three races | 2 are ready-made, and you can put together your own: each has its own spells, creatures, customs and looks ([picture](docs/pictures/factions.webp)) |
| Open set of content | 39 units, 48 spells, 59 buildings in 9 districts, 6 artifacts, 6 skills, 9 abilities, 1 hand-made map, all with working names |
| Magic | Mages cast the spells of their faith, 6 for each of the 36, which stand in until the designer decides |
| Equipment | Factions fight with shields or with both hands, each race has weapons of its own, and better ones for whole squads come from workshops, out of lairs and from merchants. An Enchanter puts magic into them |
| Artifacts | Works. They lie in the most dangerous lairs or are sold by merchants, and champions carry them |
| Abilities | Warriors, rogues and mages each have their own for battles. On the map, rogues steal, damage places and lead armies quietly, and mages heal. All of them stand in until the designer decides |
| Skills | Champions learn one of six with every level, and each has a specialization. All of it stands in until the designer decides |
| Mods | Packs of JSON files add units, factions, spells and maps, or replace them ([how](docs/procedures/make-a-pack.md)) |
| Map editor | Paint land, place towns, temples, villages, lairs and starts, plan events, and play at once ([how](docs/procedures/make-a-map.md)) |
| Sounds | Buttons, marches, battles and the land around, from a free collection. The options make them louder and quieter |
| Final art, sound and music | Planned for the finished game, not for this repository |

## Run it

You need [Godot 4.7.2 .NET](https://godotengine.org/download/archive/4.7.2-stable/) and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```sh
git clone https://github.com/Ensrick/heroes-of-the-covenant.git
cd heroes-of-the-covenant
dotnet build game/Covenant.Game.csproj
godot --headless --path game --import
godot --path game
```

The import prepares the typeface. Let it finish before the game starts, and repeat it when a pull brings new files of that
kind.

Windows builds of each change are attached to the [CI runs](https://github.com/Ensrick/heroes-of-the-covenant/actions).
They hold the engine and the open set.

**Controls.** World: a left click selects an army or a place, a right-click shows the path of the selected army, and a
second one on the same tile goes. The list at the left says what is left to do, and a click on a line goes there. The
mouse at an edge of the screen, right-drag and the arrow keys move the camera, the wheel zooms, a click on the small map
goes there, Tab goes to the next army and P to the next place, W shows where your followers are going, Space ends the
turn, F5 saves, F9 loads, and the game saves itself when a turn begins and when you quit. An army whose goal is farther
than one turn marches on by itself when the turn ends, and S or a right-click on the selected army lets it stay. Town:
build, recruit, let guards join the army and set followers on guard with a click, the wheel scrolls, P goes to the next
town, Esc leaves. Battle: click a squad or drag a box to select, right-click to advance or attack, with Ctrl they only
walk, H tells the selected squads to hold their place, F swaps the weapons of the selected shooters to fight hand to
hand or to shoot again, 1 to 9 use the abilities and aim the spells of a selected champion, C lets selected champions
choose both alone or stops that, Space pauses. The view moves as on the world map, but the right button gives orders, so
the middle one drags it, and Home shows everybody. The buttons above the orders explain themselves with their keys. Esc
or the button at the upper right opens the menu during your turn and in battle, with the options, and F1 shows all of
these controls. The game fills the screen as a window without a frame, and F11 or Alt+Enter switches to an ordinary
window and back. The mouse stays inside until you open a menu or switch to another program, and the options can turn
that off.

## How it is built

- `src/Covenant.Core`: all rules, as plain C# with no engine and no floating point. The same input gives the same game
  on every machine.
- `src/Covenant.Content`: loads and checks content, maps and saves, and holds the rules of the map editor.
- `src/Covenant.Cli`: checks content and plays thousands of battles to measure balance.
- `game`: the Godot project. It draws the state and sends commands. It decides nothing.
- `content/base`: the open set of units, factions, terrain and maps, as JSON. It is loaded like a mod.
- `content/sounds`: free sounds, and which of them belongs to what.

[ARCHITECTURE.md](ARCHITECTURE.md) explains the reasons. [docs/design](docs/design) holds the game rules.

## Contribute

See [CONTRIBUTING.md](CONTRIBUTING.md). Changing a unit needs no programming:
[docs/procedures/change-balance.md](docs/procedures/change-balance.md).

## Licence and credits

| What | Licence |
|---|---|
| Everything in this repository: engine, map editor, tools, documentation, and the open set of content | [MIT](LICENSE), except for the code of conduct (CC BY 4.0) |
| The sounds in `content/sounds`, from the "Oculus Audio Pack 01" by Oculus VR, LLC | [CC BY 4.0](content/sounds/SOURCES.toml) |
| The typeface in `game/fonts`, Almendra Bold by Ana Sanfelippo | [Open Font License 1.1](game/fonts/SOURCES.toml) |
| The official content of the finished game: story, gods, campaigns, maps, units and their numbers, art, music, sound | All rights reserved. It ships with the finished game only, and is not here |
| The name "Heroes of the Covenant" | Not covered by the MIT licence |

So you may play, change, share and sell what you build from this repository, under a name of your own, as long as the
licence texts stay with it. [What is open and what is not](docs/licensing.md) has the details.

The game is inspired by the party-based fantasy strategy games of the 1990s. It is independently written, contains
nothing from any other game, and is not affiliated with any publisher.

Most of the code is written by an AI (Claude) under the direction of a human designer, who owns every design decision.
