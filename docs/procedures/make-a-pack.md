# Make a content pack

A pack is a folder of JSON files. It adds units, factions, spells, places, maps and more to the open set, or replaces
what is there. It cannot contain code.

1. Make a folder for it in `content`, beside `base`, and put a file `pack.json` into it:

   ```json
   { "id": "marsh", "name": "Folk of the Marsh", "version": "1.0.0" }
   ```

2. Add what you want in files with the same names as in `content/base`. You need none of them. This `artifacts.json`
   adds an artifact:

   ```json
   [{ "id": "marsh:lantern", "name": "Marsh Lantern", "sight": 200 }]
   ```

   An id is the name of the pack, a colon and a name, all in lower case. Files in the folders `units` and `maps` may have
   any name, but maps end with `.map.json`.
3. To change something that exists, copy its whole record and keep the id, like `base:archer`. The last pack with an id
   wins. `rules.json` holds the numbers of the game itself, and a pack can only replace all of it.
4. Check the pack: `dotnet run --project src/Covenant.Cli -c Release -- validate` names every mistake. `balance` shows
   what your units are worth, and `campaigns` lets the computer play with them.
5. Start the game. It loads the open set and the free sounds first, and then all other packs in the order of their folder
   names.

### How far things are

Distances in the world are counted in movement points, and a step over open ground costs 50 of them. So a `march` of 650
takes an army over 13 tiles of land with a `moveCost` of 50.

Until December 2026 a tile was twice as wide, and open ground cost 100. If your pack is older than that and has one of
these files, change it:

- `terrains.json`: halve every `moveCost`. Otherwise armies get only half as far. Nothing warns you when you forget it,
  because slow land is allowed.
- `rules.json`: copy the new file and make your changes again. `roam` in `wild` is counted in movement points now, so
  `validate` refuses the old number.

All other distances, like `sight` and `march`, stay as they are.

### What a unit looks like

There are no pictures yet. The game draws simple figures itself, and `look` in the record of a unit says how:

```json
"look": { "weapon": "axe", "shield": "round", "mount": "horse", "size": 10800, "helmet": true, "hide": "4b3a2c" }
```

| Part | What it can be |
|---|---|
| `body` | `person`, `horse`, `hound` or `cat` |
| `weapon` | `none`, `sword`, `spear`, `lance`, `axe`, `club`, `dagger` or `staff` |
| `shot` | `bow` or `javelin`, for units that shoot |
| `shield` | `none`, `round` or `tall` |
| `mount` | `horse`, `hound` or `cat` |
| `size`, `girth` | Height and width. 10000 is a grown human, or an ordinary animal. With a mount they are those of the rider |
| `skin`, `hair`, `hide`, `cloth` | Colours as RRGGBB. `skin` is also the coat of an animal, `hide` is that of the mount. Without `cloth` it wears the colour of its side |
| `helmet`, `armoured`, `cape`, `horn`, `mane` | `true` or `false`. The mane of a person is a beard |

Without a `look` the game picks something that fits the role of the unit. Inside of one it picks nothing: what you leave
out is as usual, which is a grown person on foot with empty hands. The `traits` of a race can have a `size`, a `girth` and
a `beard`, for all of its troops.

### What land, places and districts look like

The game draws them too. `shape` in the record of a terrain says what stands on it: `plain`, `meadow`, `trees`, `hills`,
`peaks`, `reeds`, `road` or `water`. Without it the ground is `plain`, also that of a sea. Its `color` is that of the ground,
and of the trees and rocks on it. A road becomes a line to the roads beside it, and water gets a shore.

`shape` in the record of a place is `castle`, `town`, `village`, `temple`, `cave`, `camp`, `mound` or `fort`. Without it a
town is a `town`, a village a `village`, a temple a `temple` and a lair a `cave`.

`shape` in the record of a district says what is built there: `barracks`, `range`, `tower`, `vault`, `brewery`, `smithy`,
`temple`, `guardhouse` or `market`. Without it, or with `houses`, they are plain houses. In the first three a building shows what it
is for: riders come from a barn, `training` happens in a yard, and spells are taught under a dome.

### What it sounds like

`sounds.json` says which files belong to what. This one has two sounds for a shot, and chance picks one of them each time:

```json
[{ "cue": "shot", "volume": 40, "files": ["files/bow-1.ogg", "files/bow-2.ogg"] }]
```

The files are Ogg Vorbis (`.ogg`) and lie in the folder of the pack. `volume` goes from 1 to 100, and is 100 without it.

| `cue` | When it is heard |
|---|---|
| `button`, `refused`, `message` | A button, an order that is not possible, a message |
| `turn`, `march`, `join`, `coins`, `build`, `triumph` | The turn ends, an army marches, somebody joins, something is bought or built, a place or an artifact is yours |
| `battle`, `victory`, `defeat` | A battle begins, or it or the whole game ends |
| `blow`, `blowOnArmour`, `parry`, `miss`, `shot`, `rideDown`, `spell` | What happens in a battle |
| `death`, `giantDeath`, `animalDeath` | Somebody falls |
| `land` | The land all the time, over and over |

What a pack leaves out sounds as before.

To share a pack, send its folder. Others put it into the folder `content` beside the program. Maps and saves open only
where the packs are that they were made with.

Your pack is yours, under any licence you like. What you copied from the open set stays under MIT. See
[what is open and what is not](../licensing.md).
