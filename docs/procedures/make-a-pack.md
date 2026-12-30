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
3. To change something that exists, keep its id, like `base:archer`, and write what is different as in
   [Like another one](#like-another-one). The last pack with an id wins. `rules.json` holds the numbers of the game
   itself, and a pack can only replace all of it.
4. Check the pack: `dotnet run --project src/Covenant.Cli -c Release -- validate` names every mistake. `balance` shows
   what your units and spells are worth, `prices marsh:` does it for the units of your pack alone within a minute or
   two, `lairs` looks at your lairs and whoever lives there, `words` names everybody without words of their own, and
   `campaigns` lets the computer play with them. `offers` lists whom every faith and culture can recruit, with their
   numbers, for a spreadsheet or a script. `match every` [plays a short game](#does-everybody-work) with each of them,
   and `match` lets two of them play against each other.
5. Start the game. It loads the open set and the free sounds first, and then all other packs in the order of their folder
   names.
6. Whoever builds the game can let it test itself with the pack: `godot --headless --path game -- --smoke-test`. It asks
   the content for all names, so it also passes with a pack that gives the cultures of the open set other names, has
   titles of its own for everybody and adds more cultures, races, maps and pictures of places. CI plays it with the
   invented one in `tests/packs/heath`, which has all of that.

### Like another one

A record with `like` is the same as another one except for what it writes itself. This file in `units` adds a boar that
is harder to kill:

```json
[{
  "id": "marsh:reed-boar", "like": "base:boar", "name": "Reed Boar", "glyph": "Rb", "price": 230, "health": 3500,
  "melee": { "attack": 210 }, "look": { "skin": "4a5a3c" }
}]
```

It strikes as often as the boar of the open set, eats as much and is as fast. If those numbers change one day, its own
change with them. With the id of an existing record, `like` changes that one and keeps the rest. This `places.json` lets
the new boars live in boar woods, too:

```json
[{ "id": "base:boar-wood", "like": "base:boar-wood", "otherGuards": ["...", [{ "unit": "marsh:reed-boar" }]] }]
```

- It works in every file whose records have an id, except for maps. The model comes from the open set, from a pack
  before yours or from further up in your own, where the files in `units` come in the order of their names. It can be
  like another one itself. The version of a troop that a race has, like `base:dwarf-light-infantry`, cannot be a model.
- What is in braces comes together field by field, like `melee` above. A list takes the place of the whole other list.
  If its first entry is `"..."`, it keeps the entries of the model and adds yours at the end.
- `null` takes a field away, so that it is as usual: `"needs": null` for somebody who needs nothing. Something that
  always has to be written, like `ranged`, is `null` then, as for all who do not shoot. In braces with ids, like
  `resistance` or [`land`](#the-land-around-a-home), it takes this one entry away.
- A new unit never takes over who can recruit it, which is `follows`, `building`, `district`, `mercenary`, `conventional`
  and `replaces`. Write all that you want of that, because `"..."` finds nothing there. It also needs a `glyph` of its
  own.
- `validate` prints what each new record keeps, so you can see if you have forgotten something, like a name.

### Somebody who throws at crowds

Nobody in the open set does that. These two throw hot water. The ogre has three large pots and then fights with his club,
and the others are skirmishers with small ones:

```json
[{
  "id": "marsh:kettle-ogre", "like": "base:ogre", "name": "Kettle Ogre", "glyph": "Ko", "price": 240,
  "ranged": {
    "attack": 400, "intervalMs": 3000, "range": 6000, "shots": 3, "projectileSpeed": 10000, "accuracy": 8000,
    "force": 2000, "element": "base:water", "burst": { "radius": 1000, "share": 5000 }
  },
  "look": { "shot": "javelin" }
}, {
  "id": "marsh:pot-thrower", "like": "base:skirmisher", "name": "Pot Thrower", "glyph": "Pt",
  "ranged": { "attack": 120, "element": "base:water", "burst": { "radius": 800, "share": 5000 } }
}]
```

| In `ranged` | What it means |
|---|---|
| `element` | Id of an element. Only resistance against it helps, and no armour or defence, so there cannot be an `offence` |
| `burst.radius` | How far around the place where a shot comes down others are hit, in thousandths of a tile, up to the edge of their body: 500 to 4,000 |
| `burst.share` | What those others get of the damage and of the force, in hundredths of a percent: 1,000 to 10,000 |

- Each of the two works without the other. Steel can burst, and hot water can hit only one.
- [Battles](../design/battles.md#shots-of-an-element-and-shots-that-burst) has the rules. `shots` is how many there are in
  one battle, and `intervalMs` the time between two of them.
- Better bows and arrows are nothing for whoever throws an element.
- What they are worth is a guess until you have measured it, because the estimate knows neither armour nor how close your
  enemies stand. `prices 400 marsh: content/base folder/of/your/pack` lets them fight and says what price would fit, and
  `giants 200 squads content/base folder/of/your/pack` says how many squads somebody large is a match for. See
  [Balance](../design/balance.md).
- They can have [pictures](#pictures-for-a-unit) of what they throw. Without them, the game draws what `look` names in
  the colour of the element.

### A creature with a breath

Nobody in the open set has one. This toad is like a giant, only heavier and with other blows, and it breathes hot steam:

```json
[{
  "id": "marsh:steam-toad", "like": "base:giant", "name": "Steam Toad", "glyph": "St", "price": 295,
  "mass": 1500, "worstStagger": "heavy",
  "melee": {
    "force": 1700, "sweep": { "arc": 100, "targets": 4 },
    "blows": [
      { "name": "right-foot", "attack": 8500 },
      { "name": "left-foot", "attack": 8500 },
      { "name": "bite", "attack": 13000, "force": 500, "sweeps": false }
    ]
  },
  "breath": {
    "name": "Hot steam", "element": "base:fire", "damage": 800, "range": 4500, "width": 1500,
    "windUpMs": 600, "lastsMs": 1200, "pauseMs": 40000, "enemies": 3
  }
}]
```

A `breath` needs all nine fields. Only a creature can have one, and nobody who charges.

| In `breath` | What it means | Limits |
|---|---|---|
| `name` | What the game calls it | 1 to 24 letters |
| `element` | Id of an element. Only resistance against it and a ward help, and no armour or defence | |
| `damage` | To everybody whom it touches, friends too, once in each breath at level 1 | 10 to 10,000 |
| `range` | How far it goes from the edge of the body, in thousandths of a tile | 1,000 to 8,000 |
| `width` | How wide it is from one side to the other, in thousandths of a tile | 500 to 4,000 |
| `windUpMs` | How long the creature draws breath, in thousandths of a second like the next two. Others can get away or stop it | 300 to 3,000 |
| `lastsMs` | How long the breath comes and hurts whoever steps into it | 100 to 3,000 |
| `pauseMs` | From the end of one breath to the next | 5,000 to 60,000 |
| `enemies` | How many it wants to hurt at least. With fewer enemies on the field, all of them are enough | 1 to 12 |

`blows` in `melee` is a list of two to six blows, which come in turn. A unit without it always strikes the same one.

| In `blows` | What it means | Without it |
|---|---|---|
| `name` | Small letters from a to z and hyphens, up to 24, and only once in a unit | It has to be there |
| `attack` | Share of `melee.attack` in hundredths of a percent, 1,000 to 30,000. All of them together have to be 10,000 for each blow, so that `melee.attack` is what they do on average | 10,000 |
| `force` | Share of the mass behind it in hundredths of a percent, 0 to 50,000 | `melee.force` |
| `sweeps` | `false` for a blow that hits only one. The others hit as many as `melee.sweep` says | `true` |

- [Battles](../design/battles.md#the-breath-of-a-creature) has the rules.
- `"worstStagger": "heavy"` says that nothing throws the creature back or down. It can still be stopped for a moment,
  which ends a breath.
- Keep `damage` below the health of light troops, with the highest roll of 120%. Otherwise one breath kills whole squads
  who have not a scratch.
- What it is worth is a guess until you have measured it.
  `giants 400 breath content/base folder/of/your/pack` plays battles with your creature and without its breath. It says
  what price would fit, and if the breath is too strong. See [Balance](../design/balance.md#a-breath).
- A pause of 40 seconds fits a creature that costs as much as a few squads. One that is meant to stand alone against a
  whole army costs far more, and may need a much shorter one before anybody notices its breath. Measure it with your own
  numbers.
- It needs no pictures. The game draws the breath like a spell of its element, wherever it hurts somebody who stands
  there, and for as long. The creature draws back as for a blow before it. With [pictures](#pictures-for-a-unit) it can
  have a motion of its own for that, and one for each of its blows.

### Names in any language

A name can have letters of any language:

```json
[{ "id": "marsh:oremarsh", "name": "Öremarsh", "races": ["base:human", "base:elf", "base:dwarf"] }]
```

- An id only has the letters from a to z, numbers and hyphens. Save the files as UTF-8.
- Write a letter and its accent as one sign: `Ö`, and not an `O` with a loose accent behind it. Both look the same, but
  `validate` refuses the second one, also on the maps of a pack.
- Lists of names stand in the order of the plain letters. Öremarsh comes where Oremarsh would, and Æblefen where
  Aeblefen would. This holds for the letters of Latin-1 and Latin Extended-A, like ł, ő or ū. Every other letter comes
  after Z.
- The lists before a game are as wide as the longest name of a race or a culture needs. With large text there is only
  room for about nine letters. The closed list cuts a longer name off, and its explanation has all of it.
- The two typefaces of the game do not have every letter there is. The self-test names each one in your pack that would
  show as an empty box.

### What champions can learn

`skills.json` holds the skills of champions. The numbers of a skill are those of one rank, and further ranks add the same
again. They are the numbers of an artifact: `army` and `bearer` change the squads of the army or the champion alone in
battle, and `march`, `sight`, `healing`, `mana` and `loot` help on the way. `loot` is how much more gold the army finds in
places that it takes, in hundredths of a percent, like `healing`. With `shoots`, `army` is only for squads that can shoot
or, if it is `false`, only for those that cannot. An artifact can have it too.

```json
[{ "id": "marsh:stalking", "name": "Stalking", "shoots": false, "army": { "speed": 1000 } }]
```

`skills` in `rules.json` says how often a champion can choose the same skill, and how many ranks the one has that is
their own: `{ "ranks": 2, "ownRanks": 3 }`. The computer finds out by itself what a skill is worth to an army, and
`skillMarch`, `skillHealing`, `skillSight` and `skillLoot` of `opponent` say how much it cares for each way to help
outside of battle. `skills` as a report shows how well all of them do. A pack cannot take a skill out of the open set, but
it can replace one, and a game that has no skills at all still works.

A building with `studies`, a list of skills, is a [school](../design/settlements.md#schools): champions of its district
can study them there. A later step only lists what it adds. With `"masters": true` it teaches all of them up to the last
rank (`ownRanks`). The district of a champion is that of the building that lets them join. Whoever joins without one can
name it as their `guild`, like the captain does. A skill with `"schoolOnly": true` can only be studied: nobody chooses
it at a new level or has it as their specialization. `studies` in `rules.json` has the price of a first rank and of the
`next` ones, what each rank that a champion has studied before adds to it (`more`), and the turns. `studyWorth` of
`opponent` says how much the computer pays for what a skill is worth to its army, in hundredths of a percent,
`studyAbsence` what each turn without the champion costs it, as a share of their own strength, and `schoolsAfter` how
many squads its leading army has before anybody studies or it builds a school.

```json
[{ "id": "marsh:reed-school", "name": "Reed school", "district": "base:thieves-guild", "tier": 1, "price": 75,
   "turns": 4, "asks": [{ "of": ["base:thieves-hall"], "steps": 2 }], "studies": ["marsh:stalking"] }]
```

### What champions can do in battle

`abilities.json` holds the [abilities](../design/battles.md#abilities) of champions, and each one names the units that
have it:

```json
[{
  "id": "marsh:war-song", "name": "War Song", "units": ["marsh:singer"], "kind": "order", "worth": 40,
  "radius": 5000, "durationMs": 10000, "change": { "attack": 2000 }
}]
```

- `kind` is `order` for what a champion does when told to, once in every battle, or `battle` for what works by itself
  all the time. There is room for two orders of each unit.
- `change` is for everybody within `radius`, like that of a spell. What works by itself changes only the others, never
  the champion. With `whileFightingMs` it only works while the champion fights hand to hand, and for so long afterwards.
- An order can also have `worst`, the worst that a blow can do to anybody whom it reaches (`none`, `light`, `heavy`,
  `thrownBack`, `knockedDown`), `sweep` and `force` for the blows of the champion, and `hide`. What works by itself can
  have `spared`, the share of shots and spells that everybody whom it reaches is spared, in hundredths of a percent.
- `worth` is what it is worth in gold at level 1. The strength of an army counts a part of that, and captains wait until
  an order is worth about as much. `abilities 400 marsh:war-song` measures it.

- `kind` can also be `march` for what works by itself on the map: `quiet` is the share of the usual distance from which
  others see the army, in basis points, and `tends` the health that each point of mana heals that is left when the next
  turn begins. Each ability has one of the two, and no `worth`, because that is only for battles.
- `kind` is `deed` for what a champion does at places of others when the player sends them, and `deed` says what it is,
  `steal` or `sabotage`. How close they have to be, how likely it works and what comes of it is in `deeds` of
  `rules.json`, see [Deeds of rogues](../design/world.md#deeds-of-rogues). Without that, a pack cannot have any.
- `raids` of `rules.json` says when marauders set out from their castles, how many, what they take and for how long a place
  suffers from it, see [Castles](../design/world.md#castles). Players who conquer a place can do the same. `plunder` of a
  place is gold that it brings then on top of what it makes. Without `raids`, nobody does any of this.
- `sieges` of `rules.json` is what siege equipment costs in gold, `price`, and how many `turns` it takes. Without it,
  everybody can attack a castle like any other place.
- `rewards` of `rules.json` is what the lord of a castle gives for a lair that somebody has cleared in their land: `least`
  to `most` gold, or with the chance `setOdds` in 10,000 weapons and armour from the `sets` of that tier. Without it, they
  give nothing.
- `grows` of a castle says what it becomes when its owner pays for that. It has to be a castle with more squads in `home`,
  and at least as many `riders`, `slots` and as much `land`. `followers` is 0, because nobody settles there. Random worlds
  only have castles of tier 3 at the start, so larger ones need another tier.

To give an ability of the open set to a unit of your own, copy its whole record, keep the id and add the unit.

### Who waits in a lair

`captives` in `rules.json` says for each tier of danger how often somebody is held captive in a lair, in basis points,
and who it can be. Chance picks one of the `units`. Conventional types come from any race. They have the level of the
strongest creature there. Without `captives`, or for a tier that is not in it, nobody ever is.

```json
"captives": [{ "tier": 4, "odds": 5000, "units": ["marsh:heron-knight"] }]
```

### Better weapons and armour

`equipment` in `rules.json` also says how much better weapons and armour can be, what they cost, and where they lie:

```json
"equipment": {
  "steps": {
    "weapon": { "change": { "blows": 1500 }, "price": 300 },
    "armour": { "change": { "armour": 10 }, "price": 200 },
    "bow": { "change": { "aim": 800, "range": 1000 }, "price": 150 },
    "arrows": { "change": { "shots": 1500, "supply": 2500 }, "price": 150 }
  },
  "best": 3,
  "blessing": {
    "weapon": { "change": { "blows": 600 }, "price": 100 },
    "armour": { "change": { "resistance": 1500 }, "price": 100 },
    "bow": { "change": { "shots": 300 }, "price": 50 },
    "arrows": { "change": { "shots": 300 }, "price": 50 },
    "odds": 2500
  },
  "sets": [{ "tier": 4, "odds": 5000, "least": 2, "most": 3 }]
}
```

`steps` is what +1 changes about a squad, with the [same numbers as for customs](#what-cultures-and-races-change), and
+2 is twice that. Each kind of things has its own: `weapon` is what somebody fights with hand to hand, `armour` what
protects them, `bow` whatever they shoot or throw with, and `arrows` what they shoot or throw. A kind that is left out
is never any better. `price` is what a workshop asks for one step, in basis points of what the squad is worth, and at
least 1. `best` is the highest step there is. A workshop is any building with `crafts` in its record in
`buildings.json`: how many steps better things of each kind are made with it than without. `"crafts": { "bow": 1 }` in a
building and in what extends it makes +1 and then +2 for bows. Before December 2026 that was one number for everything,
`craft`, and one price, `stepPrice`. Neither is read any more, and a pack that has one of them is refused. `sets` says
for each tier of danger how often a lair holds a set for a whole squad, in basis points, and how good it is. Without
`sets`, or for a tier that is not in it, there never is one. Only units with `arms` in their record take either. Those
of `"arms": {}` just get better, and those of `"arms": { "hands": true }` also change their weapons and their shields.

No creature of the open set takes better things, but yours can: give it `arms` like anybody else. With `"hands": true`
it fights with a shield or with both hands as its faction has chosen, and behind a shield where it guards a lair.
Whoever belongs to no race always keeps its kind of weapon. How it swings and breaks out, and how heavy it is, stays as
it is.

`blessing` is what magic does with every step, for each kind of things like `steps`, and `price` what an
[Enchanter](../design/equipment.md#enchanting) asks for one step of it, in the same way as a workshop. `change` has
three numbers, all in basis points, and any kind can have any of them: `blows` and `shots` are how much more damage of
each of the two elements of a faith blows do, or shots and throws, and `resistance` how much harm of any spell the squad
is spared. A kind that is left out can never be enchanted, and without `blessing` nothing can. How much the
[strength](../design/balance.md#strength) of a squad counts for it follows from these numbers. `odds` is how often a set
is enchanted, too. An Enchanter is any building with `"enchants": 1` in its record: it enchants one step more than what
it extends, but every kind only as often as the workshops for that kind have steps in the same town.

Before December 2026 that was one number for everything, and temples gave it: `attack`, `resistance`, `worth` and `price`
in `blessing`, and `blessing` in the record of a building. None of them is read any more, and a pack that has one of them
is refused. Whoever extends the open set only has to give up its own temples for that: write `enchants` into a building of
the mages' guild instead, or leave the Enchanter of the open set to do it.

`travellers` in `rules.json` says what merchants sell of it: `sets` is how many sets for a squad they bring to every
place, `setPrice` what each step of one costs in gold, `blessingPrice` what each step costs on top by which it is
enchanted, and `setTurns` after how many turns they are one step better.
Without `sets` they sell none.

### Healers

Healers work wherever a building has `healing` in its record in `buildings.json`: how much of its health they give an army
that stands there, once in a turn, in basis points. With several such buildings in one town it adds up. `healers` in
`rules.json` says what they ask:

```json
"healers": { "price": 1000, "perLevel": 100 }
```

`price` is what they ask for healing, in basis points of what the wounds are worth, and `perLevel` how much gold every
level above the first adds to the price of a champion whom a temple brings back. The rest of that price is the one of the
unit. Without `healers` the game takes the numbers above. In `opponent`, `healAt` is how much of the worth of an army has
to be lost to wounds before the computer has it healed, in basis points.

### Taverns, spies and scrying

Three more services belong to a building in `buildings.json`. They work for the town where it stands, in any district:

```json
"hosts": { "turns": 3, "squads": 1 }
"spies": { "armies": true, "strength": true, "places": true }
"scries": 3
```

- `hosts` makes it a [tavern](../design/settlements.md#the-tavern): travellers who visit the owner come there and tell
  what they saw on the way. `turns` is how many turns longer they stay, from 0 to 100, and `squads` how many more a band
  of mercenaries brings. Without both, `"hosts": {}` is a tavern that does nothing else. A building that extends a
  tavern has to say what it adds, and all of it adds up.
- `spies` says what [spies](../design/settlements.md#intelligence) find out around the town: `armies` warns of rivals who
  could get there soon, `strength` guesses how strong those are, so it needs `armies` in the same building or in one that
  it extends, and `places` shows what stands in places near by.
- `scries` lets the owner of the town [look at a spot](../design/settlements.md#scrying) through magic, once in so many
  turns, from 1 to 100. Of several such buildings in a town the quickest one counts, so a building that extends another
  one needs fewer turns than that.

`"spies": { "reach": 1400, "turns": 2, "guess": 100 }` in `rules.json` says how far that goes: `reach` in movement points
as the crow flies, where a tile is 50, in how many of its turns an army could arrive, and to what its strength is rounded.
Without it the game takes these numbers.

`"scrying": { "reach": 2000, "sight": 700 }` does the same for scrying: how far from the town the spot can be, and how
far one sees around it, both from 0 to 3000 movement points.

### Who dies, and what brings champions back

Champions who fall are dead until a temple brings them back. That is any building or place with `"bringsBack": true` in
its record in `buildings.json` or `places.json`. In the base pack it is the first temple of a town and the Great Temple.
What is built on such a building keeps it. The temple has the faith of the people of its town, and brings back champions
of the same faith. A pack that has healers but no such building is refused, because nobody could ever come back: before
there were temples for that, healers did it. Give `bringsBack` to the building of your pack that shall do it.

`injuries` in `rules.json` is the chance of whoever goes down in a battle that their side wins to be only injured, in
basis points:

```json
"injuries": {
  "champions": { "first": 2500, "perLevel": 100, "most": 7500 },
  "squads": { "first": 3000, "perLevel": 200, "most": 7500 }
}
```

`first` is the chance on level 1, `perLevel` what every further level adds, and `most` where it ends. `squads` counts for
a whole squad whose last figure falls. With 0 in all of them everybody is dead who goes down. Without `injuries` the game
takes the numbers above. In `opponent`, `templeAfter` is the least level of a fallen champion for whom the computer builds
a temple, and `heroPremium` how much it pays for one: at 10000 as much gold as their strength is worth, and at 15000 half
as much again.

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

### Who eats

Since there is food, a pack from before needs a few more numbers:

- `rules.json`: `food`, and `foodPrice` in both `trade` and `travellers.trade`, where it has to be the same. Without
  them the pack does not load.
- `places.json`: `food` in the `yields` of places, like 20 for a capital, and 10 for a town or a village.
- Units: `food` in `needs`, at least as much as `drink` for everyone who drinks.

Nothing warns you when you forget the last two. Then nobody makes food there, or nobody needs any.

### What raw goods sell for

A pack with a `rules.json` of its own needs `rawPrice` in both `trade` and `travellers.trade`, where it has to be the
same. It says which part of the price of finished goods raw goods bring that no building works up: 5000 is half of it, and
with 0 they bring nothing, as before. Without it the pack does not load. The hamlets of the open set make twice as much
as they did, so a hamlet with the old numbers brings less than its neighbours.

## Who works

Buildings no longer make anything by themselves: followers do who work in their district. A pack with buildings or towns
of its own needs these numbers:

- `buildings.json`: `incomePerWorker` in place of `income`, and `yieldsPerWorker` in place of `yields`. Every follower
  who works in the district makes that much each turn, and all buildings of a district add up. The open set has 2 for the
  first building of a district and 1 for each further one, and twice as much for food. With the old names the pack does
  not load.
- `places.json`: `workplaces` for every place with a `ceiling`, like 25. So many followers find work in each district. A
  village with a `ceiling` can only build what gives work. `grows` says what a settlement can become:
  `{ "into": "base:town", "followers": 100, "price": 1000 }`.

### What a building needs

All of it has to stand in the same town before the building can begin:

```json
{ "id": "marsh:riding-school", "name": "Riding school", "district": "base:warriors-guild", "tier": 3, "price": 150, "turns": 5,
  "training": 1, "asks": [{ "of": ["base:stables", "marsh:kennels"], "steps": 2 }, { "of": ["base:range"] }] }
```

- `after` is the building of a lower tier in the same district that it extends. A building, everything that extends it and
  whatever extends that are a branch, which is named by its first building.
- `asks` is for everything else, in any district. Each entry names one or more branches in `of`, and it is enough if one
  of them has as many buildings as `steps` says, or one without it. All entries have to be met. This riding school needs
  an archery range, and two steps of the stables or of the kennels.
- `main` in the record of a district in `districts.json` names the building for which all others there wait. What extends
  another building waits for that one only, so nothing changes in the records of the buildings. Without `main`, a district
  begins with whatever extends nothing. The hero of a guild, a unit with `district`, can join as soon as the first
  building stands there. In a district with the shape `barracks` or `range`, the main building is a plain house.
- `fame` is how much [fame](../design/economy.md#fame-and-followers) a building brings its owner, once however many
  towns have it. By itself it is no reason to build something, see below.
- `rebuilds` says that a building with `after` is the older one made larger, and no new house beside it. Both have the
  same plot in the picture of a town.
- `becomes` names buildings that a town with this one gets for nothing in a game from before December 2026, when smiths
  moved from an industry to the guilds, and the magic in weapons from the temples to an Enchanter. Only a pack that had
  `craft` or `blessing` in its buildings before needs it.
- `paths` says which champions could learn from another guild at the building. Each entry has the district of their own
  guild in `from` and that of the other one in `to`. The game reads and checks it, but nobody can learn that way yet.

The game does not load a pack in which a building waits for itself, asks for more steps than a branch has, or fits into a
place that has no room for what it needs. Two more things are refused:

- A building without workers in a district whose `main` has none either, which is a guild, if it needs a building in which
  followers work. That also counts if something else would be enough, or if only something that it needs asks for it.
- A building that does nothing, unless something that does something needs it. A building does something with
  `incomePerWorker`, `yieldsPerWorker`, `room`, `mana`, `healing`, `spies` or `bringsBack`, with `hosts` if the world has
  travellers, with `crafts` or `enchants` if somebody there could use what it works on, if a unit or a spell names it in
  `building`, or with `training` if the building of any unit is in its district. `paths` alone are not enough as long as
  nobody can learn that way.

The guilds of the open set have a `main` since December 2026: `base:warriors-hall`, `base:thieves-hall` and
`base:mages-tower`. Your pack does not have to change for that. A building that it adds to one of these guilds waits for
the hall by itself. If it replaces the record of one of these districts, copy `main` too or write it with
[`like`](#like-another-one), which keeps it. If it adds a kind of town that begins with buildings, name the halls there in
`buildings`, before everything that needs them.

Games that go on after such a change are not lost. In a game from before the halls, everything that has to stand before
something else in a town stands as soon as the game is opened. That only happens for the change that brought the halls
for the one that brought the workshops, and for the one that brought the Enchanter, so what your own pack needs in a
later version is missing in games that run already.

### Hamlets

A place with `"kind": "hamlet"` supplies a settlement of its owner. Nobody builds, recruits or lives there, so it has none
of the numbers for that.

```json
{
  "id": "marsh:reed-beds", "name": "Reed beds", "kind": "hamlet", "tier": 1, "slots": 6, "terrains": ["base:marsh"],
  "beside": ["base:sea", "base:shallows"], "income": 2, "raw": { "name": "reed", "yields": { "drink": 12 } },
  "healing": 1500, "sight": 500, "room": 1, "lootMinimum": 0, "lootMaximum": 0,
  "guards": [{ "unit": "base:bandit" }], "garrison": []
}
```

- `raw` is what becomes of its raw goods in the settlement that they go to: `income` for gold and `yields` for goods. Each
  of them needs a building there with `incomePerWorker` or `yieldsPerWorker` for the same. Until it stands, the raw goods
  are sold for `rawPrice` in `trade` of the rules, 5000 for half of what the goods would bring. What `yields` of the
  hamlet itself says comes at once.
- `beside` lists the terrains of which one has to be next to it, and `terrains` those that it can stand on. Random worlds
  keep every place away from water that names none in either of them.
- `ground` lists tiles around a place that belong to it, like the fields of a farm that can grow. Each row has three numbers
  from -6 to 6: how far down it lies, and its first and its last tile across, seen from the place. `[[0, -2, 1], [1, 0, 1]]`
  are six tiles. Random worlds keep other places, water, mountains and roads away from them, and whatever else is there
  becomes the first of the `terrains`. Nothing grows on them on any map. Armies cross them like any other land.
- `gate` belongs to the place where players start: the tile at which its roads begin in random worlds, `[0, 2]` for two
  tiles down. One of both numbers is 0, and the other goes from -4 to 4. Without it they can come from any side.
- `land` belongs to places of the kind `castle`: how far their land reaches, in movement points as the crow flies, 750 for 15
  tiles. A castle needs a `home` defence, and cannot have `income`, `yields`, `followers`, `recruits` or a `ceiling`. A pack
  without any castle gets random worlds without them. See [Castles](../design/world.md#castles).
- `riders` lists the types of those who ride out of a castle to protect its land, one squad each. Every people has to have
  them, as for `home`. Without it nobody rides out.
- `pull` belongs to settlements: how far they draw raw goods, 3 for towns and 1 for villages. Everything goes where the
  distance divided by that number is the lowest.
- A hamlet looks like fields. `shape` can also be `pasture`, `fishery`, `vineyard` or `mine`.
- Random worlds put up to five of them around every start. A pack without any works, too.

### Who guards a place

`guards` are those who usually hold a place at first. `otherGuards` is a list of other groups that can stand there
instead of them, and each is as likely as the others:

```json
"guards": [{ "unit": "base:wolf" }, { "unit": "base:wolf" }],
"otherGuards": [[{ "unit": "base:goblin" }, { "unit": "base:wolf" }], [{ "unit": "base:bandit", "level": 2 }]]
```

Chance picks one of them for every place of a random world, and for a lair whenever creatures move in again. The
editor puts the usual ones there. Groups of one place should be about equally strong, because its loot is the same for
all of them. They [grow stronger with time](../design/world.md#lairs-and-roaming-creatures): in a lair above tier 1 more
squads join them, each of them drawn from one of these groups. A pack with a `rules.json` from before that needs
`squadsPerTier` in `wild`, the room for such squads for each tier above the first. With 0 nobody joins, and without it the
pack does not load.

`lairs 30` prints what the guards of every place are worth on the first turn and after turn 40, with those who have joined
them, how many squads can live there in the end, and what the other groups are worth. Then it says how many of 100
starts have a unit close by on the first turn, in 30 random worlds. It fails and says where when

- a group is worth less than 70% or more than 130% of the usual one,
- the guards of a hamlet or lair of the first tier are worth more than two thirds of the first army after turn 40, or
  those of a temple more than all of it. Villages and towns are for those who grow,
- a lair never turns up in these worlds, or some group of any place. One that is only rare does in more of them, like
  `lairs 100`,
- a start has fewer than three weak places close by, or none that is worth half of its army, or no dangerous one. The
  people who defend their homes count there.

Behind the number it takes the folders of packs, as `campaigns`, `fights` and `starts` do:
`lairs 30 content/base content/marsh`.

### Who defends their homes

`home` lists the types of troops that the people of a village or a town defend it with, for nothing and from the first
turn on, see [Home defence](../design/settlements.md#home-defence):

```json
[{ "id": "base:village", "like": "base:village", "home": ["base:light-infantry", "base:archer", "base:light-infantry"] }]
```

- They stand up in this order, one squad for each entry, and an easy level leaves only the first ones at the places of
  rivals. So begin with some who fight and some who shoot.
- Name conventional types, like `base:archer`. Every people brings its own version of them, with the form, the size of its
  squads and the armour that it has elsewhere.
- A town whose people defend it needs no `guards`, so the list can be empty. A village needs some all the same: they
  are the bandits or creatures who hold it before anybody rules there.
- Together with all guards for whom its buildings make room they are 40 squads at most. More of them than
  [`slots`](#how-many-fight-at-a-place) come in when others have fallen.
- A place without `home` is only defended by guards and armies. That is so in a pack from before, too.

### A lair with little room

`most` says how many squads of creatures a kind of lair has room for. In this one a single squad of old boars lives, and
nobody ever joins them:

```json
[{
  "id": "marsh:wallow", "name": "Wallow", "kind": "lair", "shape": "thicket", "tier": 2, "slots": 4,
  "terrains": ["base:marsh"], "most": 1, "lootMinimum": 200, "lootMaximum": 280,
  "guards": [{ "unit": "marsh:reed-boar", "level": 8 }], "garrison": []
}]
```

- It counts squads, and a squad of these boars has three of them. For somebody who lives there all alone, the unit needs
  `"figures": 1`, like a giant.
- Others join until there are so many. `most` never makes more room than `squadsPerTier`, so in a lair of the first
  tier nobody joins, whatever it says. Without it a lair has all the room of its tier.
- With 1, no band sets out from there either. Whoever lives there still gains levels, and so do those who move in later.
- Levels alone bring little. After turn 40 these boars are worth a third more than on the first turn, and those in most
  lairs of the second tier about twice as much, with everybody who has joined them. A level adds a tenth of the price of a
  unit, whatever level it has already. So somebody who is strong at level 1 keeps up better than somebody weak at a high
  level. If nobody ever joined anybody, a large army would [find little to
  fight](../design/balance.md#how-dangerous-the-wilderness-stays) late in a game, so only some lairs should be like
  that.
- `guards` and every group in `otherGuards` have to fit, or the pack does not load. Only a lair can have it: nobody joins
  the guards of other places.
- Whoever makes a map can still put more creatures there. In a game that was saved before the pack had `most`, all who
  live there stay, too. In both cases nobody joins them.

### Words for whom one meets

`themes.json` says who those are who belong to nobody: what they are called together, and what one sees or hears where
they are. A lair and a band that sets out from it have the same theme, so somebody who meets the band can tell where it
comes from.

```json
[
  {
    "id": "marsh:lantern-thieves", "name": "Lantern thieves", "places": ["base:bandit-camp"], "units": ["base:bandit"],
    "lair": ["One blue lantern hangs over the gate. Every other lamp in the camp is dark."],
    "empty": ["The hook over the gate still swings. The blue lantern is gone."],
    "road": ["The last of them carries a blue lantern, and it is not lit."],
    "guards": ["A blue lantern stands on the doorstep. Nobody has lit it."]
  },
  {
    "id": "marsh:lantern-hall", "like": "marsh:lantern-thieves", "home": "Lantern Hall",
    "lair": ["Forty hooks for lanterns are in the wall of the hall. There is a name below each of them."]
  }
]
```

- `lair` is for those who live in a lair, `empty` for one that they have left, `road` for a band, and `guards` for those
  who hold any other place. Bands of nearly every lair can take a village, so the theme of a lair needs all four. Nobody
  sets out from a lair where `most` is 1, so there `lair` and `empty` are enough.
- Each is a list. Chance picks one of its lines, and the same place or band always has the same one.
- The first squad of a group says who all of them are. For a town that defends itself it is the first type in its
  [`home`](#who-defends-their-homes). A theme fits if every condition that it has is true: the place is
  in `places`, the first squad is in `units`, and the place has the name in `home`. A conventional type in `units`
  stands for the versions that all races have of it, and for their [forms](#a-form-for-some-factions). `home` counts 4,
  `places` 2 and `units` 1, and the highest sum wins. Between equals chance decides, once.
- If a theme has no line for a moment, the next one that fits speaks. `base:anybody` has no conditions, so it always fits.
- A random world gives the name in `home` to one lair that they can hold from the beginning, the farthest one, so there
  is never a second one. On a map of your own you write it yourself.
- A theme with another id that is `like` that of a lair keeps its `places`. For guards and bands elsewhere write
  `"places": null`, or it never fits there.
- To say something else about those of the open set, change their theme: `{ "id": "base:wolves", "like": "base:wolves",
  "name": "Marsh wolves", "road": ["..."] }`. A list that begins with `"..."` keeps the lines that are there.
- A name has at most 24 letters. It stands before a colon, a comma or a full stop, as in "Lantern thieves: strength
  230", or before "in sight", so it can be one or many. A line has at most 170, and no line break. Say what one sees or
  hears, and nothing that is only true at some times: the same line is there by day and by night, in every land and for
  every number of them. For the letters the same holds as for [names](#names-in-any-language).

`recruits.json` has the words about whoever joins a player:

```json
[
  {
    "id": "marsh:reed-archers", "units": ["base:archer"], "cultures": ["base:celtic"], "races": ["marsh:reedfolk"],
    "lines": ["They try every string on the reeds along the road."]
  }
]
```

- Here `cultures` counts 16, `races` 8, `elements` 4, `units` 2 and `roles` 1. Whoever sends them has the culture and
  the faith, which needs all `elements`. A hero is of their leading race. Nobody sends mercenaries, captives and troops
  from events, so nothing about a culture or a faith is true for them.
- `grip` is `shield` or `bothHands`, for a line that speaks of one. It counts nothing, and is never true for somebody
  who has no choice.
- `roles` stands alone: it is for plain lines where there are no others, like `{ "id": "base:any-archer", "roles":
  ["missile"], "lines": ["..."] }` in the open set. All other conditions need `units`, or they would speak for the
  bandits who can be hired there, too.

`words` names every group and every recruit of whom only a line speaks that fits anybody, and `validate` says how many
there are. That is no mistake.

### Titles and texts

What a squad is called by its people, and what there is to tell of it, stands in `lore.json`, or in as many `.json` files
as you like in the folder `lore`. The panel of a recruit shows both, and the title stands wherever the game speaks of
the squad. The rules are in [titles and texts](../design/titles-and-texts.md).

```json
[
  {
    "culture": "base:celtic", "faith": "base:earth-water", "unit": "base:archer",
    "title": "Rain Archer",
    "text": "They shoot when it rains, because then nobody looks up.\n\nThey keep the strings dry under their caps."
  },
  { "unit": "base:archer", "text": "Archers win a battle before it comes to them, or not at all." },
  { "race": "base:dwarf", "text": "Dwarves live under the hills and come out when there is a reason." }
]
```

- Every record needs a `unit` or a `race`, and a `title`, a `text` or both, unless it takes another one away. `culture`
  and `faith` can stand with either of them. Only a record with a `unit` can have a `title`.
- For a type of troops write the type, like `base:archer`, and it counts for the versions of all races. For the version
  of one race add its `race`.
- The closest record counts: the one that names the most of `faith`, `culture` and `race`. Of two that name as much, the
  faith comes first, then the culture, then the race. It looks for the title and for the text separately, so a record
  with only a title leaves the text to the next one.
- Beside the text about the unit stands the closest text about the race alone. So write what is true for a whole people
  only once.
- A record with the same `culture`, `faith`, `unit` and `race` as one of an earlier pack replaces all of that one. In one
  pack no two records can be about the same.
- With neither a `title` nor a `text` it takes that one away, like `{ "unit": "base:archer" }` for the text of the open
  set. Then the next closest record counts, and without any the panel only has the name and the numbers.
- A title has at most 24 letters, on one line. The plain name of the unit stands beside it where it matters, so the
  title need not say what somebody is. It stands in sentences too, as in "Your Rain Archer is dead", so write it for one
  of them.
- A text has at most 900 letters. An empty line, `\n\n`, begins a new paragraph, and there are no other line breaks. For
  the letters the same holds as for [names](#names-in-any-language). Up to about 95 words about a squad and 60 about its
  people are in sight at once on a usual screen. Players have to scroll for more.
- Titles and texts change no rule, so a pack with nothing else changes no game. Thousands of them are no problem.

### How many fight at a place

Every place in `places.json` needs `slots`, from 4 to 40. So many squads of each side fight there at once, and the size
of the field follows from it. The others wait, and come in when one has fallen or left. The open set has 4 for the
smallest lairs, 6 for hamlets, 10 for villages, 12 for temples, 20 for towns and 30 for capitals. Without it the pack
does not load.

### Who knows a spell

A spell names every faith that knows it, in `spells.json`:

```json
[{
  "id": "marsh:bog", "name": "Bog", "element": "base:water", "faiths": ["base:water", "base:earth-water"],
  "building": "base:library", "mana": 60, "castMs": 1000, "range": 8000, "target": "foe", "radius": 3000,
  "durationMs": 20000, "change": { "speed": -6000, "attack": -2500 }
}]
```

- `element` has to be an element of every faith in `faiths`. It decides who [resists](../design/battles.md#resistance)
  the spell. No faith knows a spell just because it has this element.
- `building` teaches it to [those who come from its town](../design/settlements.md#who-learns-in-a-library). Without one,
  everybody of these faiths knows it from the start. The `mana` of a building goes to the same people.
- `target` is `foe` or `friend`. With a `radius` it also reaches all others of that side who are this close to the
  target.
- `damage` and `healing` work at once, and `change` for `durationMs`. A spell can do several of them.
- A new faith knows nothing until spells name it. This lets it have a spell that exists:
  `{ "id": "base:frost", "like": "base:frost", "faiths": ["...", "marsh:mist"] }`.

`spells 800 marsh:bog` shows what a cast of it is worth, which should be its mana. With the id of a faith it shows what
all of its spells are worth together.

Until December 2026 a spell had one `faith` instead of `faiths`. With the old name a pack does not load: write
`"faiths": ["base:order"]` in place of `"faith": "base:order"`.

### A faith of your own

```json
[{ "id": "marsh:mist", "name": "Mist", "text": "What hides and waits.", "color": "8fb7a8", "elements": ["base:air", "base:water"] }]
```

- It joins two `elements`, or names the same one twice. No other faith may join the same two: a pack that wants to
  change a faith keeps its id.
- `text` says in a few words what it is about, for whoever chooses a faction.
- `color` is that of its factions as RRGGBB, and without it they wear one between those of the elements. Grey like
  `696969` means that a place belongs to nobody, so keep away from it.
- `startingArmy` is a list like the `guards` of a place. Without it, its people start like most others.

### Whom a unit follows

Every faction has the nine types and the elite squads, which are `"conventional": true`. Anybody else joins those whom
`follows` names:

```json
"building": "base:larger-circle", "takesFollower": false,
"follows": [{ "faith": "marsh:mist" }, { "faith": "base:water", "culture": "base:celtic" }]
```

- Each entry can have a `faith`, a `culture` or both, and then both have to fit. One entry that fits is enough, and `{}`
  fits everybody. Nobody recruits a unit without `follows`. It can still guard places and roam, and travel for hire with
  `"mercenary": true`.
- `building` is what has to stand before anybody can recruit it. With `"takesFollower": false` it comes by magic: it
  needs no follower, and joins at Great Temples too.
- In the open set each of the three circles has one creature for every faction. Those of the summoning circle and the
  great circle follow a culture, and those of the larger circle a faith. If your pack has a faith or a culture of its
  own, give it creatures, or it has none. A town leaves out what its owner has no use for, so that is no mistake.

### In the place of another one

A unit can take the place of another one for those whom it follows. This gives Norse people a giant of stone instead of
the two figures of the Elite Breaker, and nobody else notices anything:

```json
{
  "id": "marsh:stone-giant", "like": "base:elite-breaker", "name": "Stone Giant", "glyph": "Sg",
  "figures": 1, "health": 46000, "price": 550,
  "replaces": "base:elite-breaker", "follows": [{ "culture": "base:norse" }]
}
```

- `replaces` is the id of a type of troops, like `base:heavy-infantry`, and not of the version that one race has of it. It
  stands for all of these versions: a faction of three races recruits three kinds of Elite Breakers, but one Stone Giant.
- It works for recruits, computer players and all texts at once, because all of them ask who can be recruited. The first
  army of a faction and the guards and defenders of its places keep the ordinary troops.
- The new one can have another size, role, price and number of figures. It comes from the same building, so you can leave
  `building` out. If it takes the place of an elite squad it is one itself. `"elite": true` says so for others: they stand
  behind the ordinary troops in the list, and never become guards by themselves.
- It needs `follows` and cannot be `conventional`. For each faith and culture there can be one in the same place at most,
  it cannot take the place of somebody who does that already, and the other one has to be there for some of the same
  people. A hero has no such place. The game refuses content that says otherwise.
- A saved game with such a squad needs the pack, like one with any other unit of a pack.

### What cultures and races change
### What cultures and races change

A culture can have `customs` in `cultures.json`. Each of them changes the nine conventional types of everybody who has
the culture, or only those of one `role`: `infantry`, `cavalry` or `missile`.

```json
[{
  "id": "marsh:reed-folk", "name": "Reed Folk", "races": ["base:human"],
  "customs": [
    { "change": { "speed": -500 } },
    { "role": "missile", "change": { "attack": 700, "range": 300 } }
  ]
}]
```

A race can have `deeper` in `races.json`: what two picks of it change for its own versions of the nine types, and what
three picks change instead. So it always has two entries. One that is empty, `{}`, changes nothing.

```json
"deeper": [
  { "interval": -200, "range": 300 },
  { "interval": -400, "range": 600 }
]
```

| Number | What it adds to |
|---|---|
| `speed`, `attack` | how fast somebody is, and the damage of blows, shots and charges |
| `armour` | armour, in points |
| `interval` | the time between two blows and between two shots. Below 0 they strike and shoot faster |
| `range` | how far they shoot |
| `blows`, `shots` | the damage of blows alone and of shots alone, on top of `attack` |
| `aim` | how often shots hit: with 800 there are 8 more hits in 100 shots |
| `supply` | how many shots everybody has at the start of a battle. No spell and no ability can change it |

All but armour count in hundredths of a percent, so 500 is 5%. Artifacts and spells use the same numbers. Without
`customs` and `deeper` nothing changes. `balance` shows what your cultures and races are worth.

### Keep a culture for later

`"later": true` in the record of a culture takes it out of play without deleting anything. It is in no list, and luck never
gives it to a rival. A map or a ready-made faction that names it begins with the first culture that is open, by the order of
the ids, and keeps its faith. Its files are still checked, saved games with it go on, and `match` opens every culture, so you
can still try it. One culture at least has to stay open. This works for those of the open set, too:

```json
[{ "id": "base:norse", "like": "base:norse", "later": true }]
```

To keep only some families open in a culture, give it `"startingRaces": ["base:human"]` or another
nonempty subset of its `races` with no repeats. This also limits random rivals. A map or preset
pick outside that list falls back to its first family. Faith still determines the branches of
the families on the list. Saved games and the full roster reports keep every family.
Omit the field to open them all again.

The `traits` of a race say how its versions of the nine types differ from those in the unit files, in hundredths of a
percent of their numbers: 10000 is the same, and 9000 is 10% less. Every race but one has them, and all of these: an
`adjective` for the names of its troops, `health`, `blow` and `shot` for the damage, `interval` for the time between two
blows, `range` and `accuracy`. `mass`, `speed`, `radius` for the room that a figure takes and `reach` for its blows are as
usual unless you say otherwise. So are these four:

| Trait | What it is | From | To |
|---|---|---|---|
| `march` | how far a squad goes on the map in a turn. An army goes only as far as its slowest squad | 5000 | 20000 |
| `impact` | the damage of a charge, for those who charge | 5000 | 20000 |
| `armour` | what they wear. With 0 they wear nothing | 0 | 20000 |
| `naturalArmour` | points of armour that everybody has on top of it, also those who wear nothing. It is no share | 0 | 50 |

A pack does not load if share and points of a type come to more than 100 armour, because the rest would help nobody.
`prices` compares battles, so it says nothing about `march`: that comes on top of what it finds.

`resistance` stands beside the `traits` of a race. It says how much less spells of an element hurt its people, whatever
their faith is, in hundredths of a percent, from 0 to 5000 for each element:

```json
"resistance": { "base:water": 1500 }
```

It adds to what [their faith and enchanted armour give](../design/battles.md#resistance), and only the sum ends at
`most` under `resistance` in `rules.json`. Heroes belong to no race, so they have none of it.

Two more fields stand beside the `traits`, and most races have neither:

```json
"gift": { "attack": 400, "worth": 300 },
"learning": 8000
```

- **`gift`** is for people who carry the elements of their faith in them. `attack` is how much more damage their blows,
  throws and shots do of each element of that faith, in hundredths of a percent, from 0 to 2000. It is the faith of the
  faction that they fight for, and a pure faith has its element twice, so here that is 4% of each of two elements, or 8%
  of one. It takes the same road as [enchanted weapons](../design/equipment.md#enchanting), adds to them, and is
  resisted like them. A charge and spells gain nothing. `worth` is how much stronger it makes a squad on the map, in
  hundredths of a percent of what the squad is worth, from 0 to 5000. With 0, whoever compares strengths does not know
  of the gift. A gift needs both numbers. Guards and roaming bands that serve nobody have no faith, so they have nothing
  of it, and it does not count for them.
- **`learning`** is how much of the experience that others would keep the squads of a race keep, in hundredths of a
  percent, from 5000 to 10000. Without it they learn like everybody else. It comes on top of what a people of several
  races keeps, so with three races and 8000 it is 80% of 80%, which is 64%. What they miss goes to nobody. Lords and
  other champions learn as ever.

All of this belongs to races, so the record of a single unit cannot have `naturalArmour`, `resistance`, `gift` or
`learning`. A gift is in no price: `prices` and `balance` count it in full in their battles, where nobody resists it, so
make up for it in the `traits` if the race should be no stronger than others.

### A race that stands in for another

With a `branch` a race is not there for everybody. It stands in for another one, its family, under the faiths that have
one of its elements, in some cultures, or both. This `races.json` lets Reedlings stand in for Elves in faiths with Water:

```json
[{
  "id": "marsh:reedfolk", "name": "Reedling",
  "branch": { "of": "base:elf", "elements": ["base:water"], "beside": ["base:life"] },
  "traits": {
    "adjective": "Reed", "health": 9000, "blow": 9500, "interval": 8500, "shot": 10000, "range": 10500, "accuracy": 10500,
    "speed": 10400, "size": 9400, "girth": 9000, "skin": "8aa37a"
  },
  "resistance": { "base:water": 1500 },
  "types": [{
    "type": "base:heavy-infantry", "people": "Great Reedling", "adjective": "Great Reed", "figures": 3,
    "health": 13000, "blow": 13500, "mass": 13000, "speed": 10500, "size": 11500
  }],
  "kinds": [
    { "elements": ["base:water", "base:fire"], "word": "Steam", "text": "They live where the water boils.", "skin": "c9b08a", "hair": "3a5a3a" }
  ],
  "weapons": { "blows": [["spear"], ["sword"]], "shot": "bow", "throw": "javelin" },
  "deeper": [{ "speed": 200, "range": 200 }, { "speed": 400, "range": 400 }]
}]
```

- `of` is the family. It is a race of its own, and not a branch of another one.
- `elements` are those under which the branch takes the place of its family. Two branches of one family cannot name the
  same element for the same culture, and one without `elements` claims all of them. If two packs name different ones, a
  faith with both elements has both branches.
- `cultures` are those in which it does so. A branch needs `elements` or `cultures`. With both it is only there where an
  element and the culture fit.
- `except` can be left out. It has `elements`, `cultures` or both, and where one of them fits, the branch is not there. At
  least one faith has to be left in one culture.
- `beside` can be left out. Where the `elements` and the `cultures` fit, each of these lets both stand side by side: a
  faith of Water and Life offers Elves and Reedlings. This is asked before `except`.
- No culture lists a branch among its `races`. It fits the cultures of its family, and can only name those in `cultures`.
- A ready-made faction or a map can name the family or the branch. A new game takes the one that is there under its faith
  and in its culture. Two ready-made factions that would become the same people are refused.

So a culture can have a people of its own. This `cultures.json` adds two cultures:

```json
[
  { "id": "marsh:delta", "name": "Delta", "races": ["base:human", "base:elf", "base:dwarf"] },
  { "id": "marsh:belltowers", "name": "Belltowers", "races": ["base:human", "base:elf", "base:dwarf"] }
]
```

And these two in `races.json` live there. In the Delta there are Stilters and no Dwarves, but not under a faith with
Fire. In the Belltowers and the Norse culture there are Bellfounders and no Elves, but not under a faith with Water,
because that brings the Reedlings. The two entries with a `form` are [explained below](#a-form-for-some-factions):

```json
{
  "id": "marsh:stiltfolk", "name": "Stilter",
  "branch": { "of": "base:dwarf", "cultures": ["marsh:delta"], "except": { "elements": ["base:fire"] } },
  "traits": {
    "adjective": "Stilter", "health": 10500, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000,
    "accuracy": 10000, "march": 12000
  },
  "learning": 8000,
  "types": [
    { "type": "base:heavy-cavalry", "figures": 2, "health": 14500, "blow": 14500, "impact": 15000 },
    {
      "type": "base:heavy-infantry", "form": "tall", "follows": [{ "culture": "marsh:delta", "faith": "base:air" }],
      "people": "Tall Stilter", "adjective": "Tall Stilter", "figures": 2, "health": 19000, "blow": 19000, "mass": 15000
    },
    {
      "types": ["base:light-infantry", "base:heavy-infantry", "base:archer"], "form": "low",
      "follows": [{ "culture": "marsh:delta" }], "people": "Low Stilter", "adjective": "Low Stilter"
    }
  ]
},
{
  "id": "marsh:bellfolk", "name": "Bellfounder",
  "branch": {
    "of": "base:elf", "cultures": ["marsh:belltowers", "base:norse"], "except": { "elements": ["base:water"] }
  },
  "traits": {
    "adjective": "Bellfounder", "health": 9500, "blow": 10000, "interval": 9500, "shot": 10000, "range": 10000,
    "accuracy": 10000, "armour": 12000
  },
  "gift": { "attack": 400, "worth": 300 }
}
```

`offers` lists the result: a line for each unit that a faith and a culture can recruit, with tabs between the columns.
The first line names them.

[Factions](../design/factions.md#race) says what a player sees of it. The explanation of the list of cultures puts all
cultures with the same races on one line, so it stays short with many of them. In the open list each culture says what
its [customs](#what-cultures-and-races-change) do. Neither needs any text from you.

`types` and `kinds` are for every race, whether it stands in for another or not:

- **`types`** says what a single type has instead of the traits of its race. `figures` is their number in a squad, from
  1 to 8. Everything else counts in hundredths of a percent of the type, not of the traits: 13000 is 30% more than a
  figure of that type has in the unit files. `health`, `blow`, `shot` and `mass` can be from an eighth to eight times as
  much, so that one figure or two can stand in for six. `interval`, `range`, `accuracy`, `speed`, `radius`, `reach`,
  `size`, `girth`, `march` and `impact` can be from half to twice as much, `armour` from nothing to twice as much, and
  `naturalArmour` is in points here too. What you leave out is that of the traits. `adjective` begins the name of the
  troops, and `people` is what the figures are called. The price stays the same, so `covenant prices marsh:reedfolk`
  tells how close you are.
- **`kinds`** says what its people are like under one faith: `elements` are the two of the faith in any order, or the
  same one twice for a pure faith. `word` comes before the name of the people, and `text` tells more about them. Both
  stand in the explanation of a squad, here "Steam Reedling" and for heavy infantry "Steam Great Reedling". `skin` and
  `hair` are colours for all who have none of their own. No kind changes a number. The faith is that of the town where a
  squad comes from.

### What sets the bodies of a race apart

`features` in the traits of a race says what sets its bodies apart, for all of its troops at once. In an entry of `types`
it says that of one type or of one form, which comes first. All of it can be left out:

```json
"features": {
  "horn": true, "snout": "muzzle", "tail": true, "legs": "hooves", "wings": "none", "joined": false,
  "beard": true, "ears": true, "longHair": false, "skin": "8a6a4a", "hair": "3a2a1c"
}
```

They are the same words as in the [`look` of a unit](#what-a-unit-looks-like), and `beard` is its `mane`. `wings`, `snout`
and `legs` can be `none`, so that a form goes without what its race has. `joined` only shows on types with a horse, and
`legs` and `tail` only on those on foot, so one record is right for all nine types. A colour that a unit has itself comes
first, then that of its faith in `kinds`, that of the form and that of the race.

### A form for some factions

A race can have other troops for some faiths and cultures than for all others: other people, or a squad with other
numbers. Such a form is one more entry in its `types`, like the two of the Stilters above. Without a `form` an entry
describes the usual version, which every race has of each type:

- `form` is the end of a new id. The race keeps `marsh:stiltfolk-heavy-infantry`, and the pack also has
  `marsh:stiltfolk-heavy-infantry-tall` and `marsh:stiltfolk-heavy-infantry-low`. Small letters, digits and hyphens.
- `follows` says who has it, with a `faith`, a `culture` or both, as for [a creature](#whom-a-unit-follows). One entry
  that fits is enough. Everybody else has the usual version, and so has whoever serves nobody, like a captive or a
  mercenary. `offers` shows who has the form in the end. A form for a faith or a culture where its race never lives is no
  mistake, but nobody has it.
- The first form that fits wins, so the one for fewer factions stands first. Here the heavy infantry of the Stilters is
  tall under Air and low under all their other faiths. A form that nobody can ever have, because others stand before it,
  is refused.
- What a form leaves out is that of the usual version of its type. Without any number it is the same squad under another
  name, at the same strength. A new `size` or `girth` counts, but it has no weapons of its own.
- A form can have other `features`, see [above](#what-sets-the-bodies-of-a-race-apart).
- `"mountFalls": true` is for riders who are one with their mount, whatever they are drawn like: it never goes on alone
  when they die. Without it a form has what the usual version says, and that what the type says. It is refused for a type
  on foot, and riders who are `joined` need no word about it.
- Give each form an `adjective`. Without one its troops have the same name as the usual ones, and the text about a
  faction does not say who has the form. It stands in front of a colon and of the word "troops", as in "Low Stilter:
  light infantry and archers. All others are plain Stilter troops.", so it needs no plural.
- `types` instead of `type` names several types at once, also in an entry without a `form`.
- An entry can have its own `resistance`, `gift` and `learning`, as they [stand beside the `traits` of a
  race](#what-cultures-and-races-change). Each of the three takes the place of what the form would have without it: the
  usual version has that of the race unless its entry says something else, and a form has that of the usual version. So
  `"resistance": {}`, a `gift` with twice 0 or `"learning": 10000` takes away what the race has. Two entries of the same
  `form` for different types can differ.

Whoever leads such a faction has the form everywhere: in the first army, on guard, among the recruits, and in a town
that somebody else captures. A map gives it to whoever is named by the type, and leaves alone whoever is named by the id
of a race or a form.

A saved game knows its squads by their id. It opens when a form comes or changes, and old squads stay who they are. If
you want a form no longer, leave it there with `"follows": []`, which is for nobody. Without the entry nobody can open a
game in which such a squad lives. Only when a whole race goes, there is [another way](#a-race-that-joins-another).

`prices marsh:stiltfolk` measures forms like all others. Where one has the numbers of its usual version, both are
measured once, and a line says so. `balance` does the same, and leaves out the forms that are for nobody.

### A race that joins another

A race that has been in a pack cannot just go, because saved games have it. It can join another one instead. Say you want
one race with two forms where you had two races until now. The new one has the forms, and of the old ones only a short
record is left:

```json
[
  {
    "id": "marsh:shorefolk", "name": "Shoreling",
    "branch": { "of": "base:elf", "cultures": ["marsh:delta", "marsh:belltowers", "base:norse"] },
    "traits": {
      "adjective": "Shore", "health": 9200, "blow": 9800, "interval": 9000, "shot": 10000, "range": 10300,
      "accuracy": 10300
    },
    "types": [
      {
        "types": [
          "base:light-infantry", "base:skirmisher", "base:heavy-infantry", "base:light-cavalry", "base:mounted-archer",
          "base:heavy-cavalry", "base:archer", "base:armoured-archer", "base:ranger"
        ],
        "form": "bell", "follows": [{ "culture": "marsh:belltowers" }],
        "people": "Bellfounder, one of the Shorelings", "adjective": "Bellfounder",
        "gift": { "attack": 400, "worth": 300 }, "learning": 9000
      },
      {
        "types": ["base:light-infantry", "base:skirmisher", "base:archer", "base:ranger"],
        "form": "reed", "follows": [{ "culture": "marsh:delta" }],
        "people": "Reedling, one of the Shorelings", "adjective": "Reed", "resistance": { "base:water": 1500 }
      }
    ]
  },
  { "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:shorefolk" },
  { "id": "marsh:bellfolk", "name": "Bellfounder", "joined": "marsh:shorefolk" }
]
```

- `joined` is the id of a race that is still there, in this pack or in one that it builds on. The record has nothing else
  but its `id` and its `name`. Several races can join the same one, and none can join a race that has joined another.
- Nobody can pick the old race, no unit is made for it, and no report counts it.
- Saved games go on: factions, squads and guards belong to the new race, and so does what players remember of them. Each
  squad gets the version of its type for the faith and the culture of its people. It keeps the health of the whole squad
  as far as the new one has room for it. [Factions](../design/factions.md#race) has the rules.
- Maps and the choice that the game remembers go on, too, and so does a ready-made faction that names the old race. In
  a map this also holds for squads that are named by the id of the old race. Where nobody can pick the new race, a new
  game begins with whoever has its place, and only a game that runs already has the new race there.
- Everything else in your pack has to name the new race: the `races` of a culture, the `of` of a branch, lines in
  `recruits.json` and pictures. A pack that still names an old one there is refused, and the message says where.
- Never take the short record away again. Without it nobody can open the games from before.
- A later pack can bring the race back with a full record of the same id.

### Does everybody work

```
dotnet run --project src/Covenant.Cli -c Release -- match every content/base content/marsh
```

lets every faith play once in every culture: each of them against the next one, in random worlds, led by the computer.
After ten turns it saves the game and loads it again. Then both go on for ten more turns and have to stay the same. If
somebody wins before that, or recruits nobody, the two play again, in five worlds at most. It prints a line for each
people and ends with everything that went wrong. It fails when

- a game breaks off, goes another way after it was loaded, or never lasts long enough to be saved,
- somebody begins with troops who are not of the leading race, or cannot recruit all races there that they have picked,
- somebody recruits nobody in any of these worlds, or nobody ever recruits a race that ten peoples or more have picked.

A people picks different races as long as there are any, and those take turns in who leads. With `only=marsh:delta` it
plays only games with somebody who has this word in their line. All of this says nothing about who is stronger. For
that, let two peoples play as many games as you like:

```
dotnet run --project src/Covenant.Cli -c Release -- match 400
  "base:earth base:earth marsh:delta marsh:stiltfolk marsh:stiltfolk marsh:stiltfolk"
  "base:earth base:earth base:celtic base:dwarf base:dwarf base:dwarf" content/base content/marsh
```

All of it is one command. The lines are like those that `match every` prints: two elements, a culture, the races with
the leading one first, and `Shield` or `BothHands` if you like. Without that, both fight with shields in every second
world and with both hands in the others. They have to be there: whoever asks for Dwarves in the Delta is told that
Stilters live there. [Balance](../design/balance.md#any-two-peoples) says how to read what it prints.

### Shields or both hands

A unit with `"arms": { "hands": true }` fights as its faction has chosen: with a shield, or with both hands. The numbers
in its record are those of both hands. `equipment` in `rules.json` says what a shield changes about it, with the same
numbers as above:

```json
"equipment": { "shield": { "armour": 20, "blows": -1500 } }
```

A ready-made faction in `factions.json`, or one on a map, fights with both hands if it has `"grip": "bothHands"`, and
otherwise with shields. A pack without any of this plays as its units say. `balance` shows if shields are as good as both
hands.

### Who carries which weapons

`weapons` in `races.json` says what the people of a race can use. It changes only how they look and what the game calls
it, never how well they fight:

```json
"weapons": { "blows": [["axe"], ["hammer", "mace"]], "shot": "crossbow", "throw": "throwingAxe" }
```

- `blows` lists the families for fighting hand to hand, with the weapons of each: `sword`, `spear`, `axe`, `mace` and
  `hammer`. Whoever has one of these in the `look` of their type keeps it if the race has it here. Otherwise they take the
  first one of this list. Everybody can have other weapons, like a `dagger` or a `lance`.
- `shot` stands in for a bow and can be a `crossbow`, and `throw` stands in for a javelin and can be a `throwingAxe`.
- `"arms": { "hands": true, "never": ["spear"] }` in the record of a unit forbids a weapon for its type, whatever the race
  can use.
- `shield` in `cultures.json` is the shape of the shields of a culture, one of [these](#what-a-unit-looks-like). Without
  it they are those of the units.

Champions with one of these five weapons follow the race and the choice of their faction too. A race without `weapons`
uses what its units have.

### What a unit looks like

The game draws simple figures itself, unless a pack has [pictures](#pictures-for-a-unit) for them. `look` in the record
of a unit says how:

```json
"look": { "weapon": "axe", "shield": "round", "mount": "horse", "size": 10800, "helmet": true, "hide": "4b3a2c" }
```

| Part | What it can be |
|---|---|
| `body` | `person`, `horse`, `hound`, `cat`, `bird`, `dragon` or `serpent`. The last three carry nothing and ride on nobody. A dragon only has wings if you say so, and a serpent flies without any |
| `weapon` | `none`, `sword`, `spear`, `lance`, `axe`, `mace`, `hammer`, `club`, `dagger` or `staff` |
| `great` | `true` for a large one in both hands. Then there is no hand left for a shield |
| `shot` | `bow`, `crossbow`, `javelin` or `throwingAxe`, for units that shoot |
| `shield` | `none`, `round`, `tall`, `oval`, `pointed` (as `tall`, with one upright stripe), `kite` (round above, long and pointed below), `rimmed` (large, with a broad rim of metal), `small`, `square` (a tall one of wood) or `fringed` (round, with a fringe below) |
| `mount` | `horse`, `hound` or `cat` |
| `size`, `girth` | Height and width. 10000 is a grown human, or an ordinary animal. With a mount they are those of the rider |
| `skin`, `hair`, `hide`, `cloth` | Colours as RRGGBB. `skin` is also the coat of an animal, `hide` is that of the mount. Without `cloth` it wears the colour of its side |
| `helmet`, `armoured`, `cape`, `horn`, `mane` | `true` or `false`. The mane of a person is a beard |
| `ears`, `longHair` | `true` or `false`, for a person: long pointed ears, and hair that falls over the shoulders |
| `wings` | `none`, `feathers` or `skin`, for a person, a rider or an animal |
| `snout` | `none`, `muzzle` or `beak`, for the same |
| `tail` | `true` or `false`, for a person on foot. Animals have one anyway |
| `legs` | `none` for the usual ones, `hooves`, or `smoke` for somebody without legs who hangs a little above the ground. For a person on foot |
| `joined` | `true` for somebody whose upper body grows from the shoulders of the horse that is their `mount` |
| `plume` | `true` for a plume in the colour of its side that sweeps backwards from the head or helmet of a person, on top of whatever its culture wears |
| `shines` | `true` for weapons that always shine in the colour of the first element of the faith that they serve, like enchanted ones. Only a look: they strike like others |
| `mountFalls` | `true` for a `mount` that never goes on alone. All others can [outlive their riders](../design/battles.md), except those of riders who are `joined` to them |

Without a `look` the game picks something that fits the role of the unit. Inside of one it picks nothing: what you leave
out is as usual, which is a grown person on foot with empty hands. The `traits` of a race can have a `size`, a `girth`,
a `beard`, `ears`, `longHair` and colours for the `hair` and the `skin`, for all of its troops. Whoever has a colour of
their own keeps it.

### What the people of a culture wear

`dress` in the record of a culture in `cultures.json` is for its nine conventional types, its captains and the people in
the streets of its towns. Creatures, mercenaries and whoever serves nobody stay as they are.

```json
"dress": {
  "cap": { "top": "knot", "rim": "wide", "color": "8f9a55" },
  "helmet": { "top": "comb", "rim": "narrow" },
  "cut": "skirt", "second": "8f9a55", "metal": "9aa8b8"
}
```

| Part | What it is |
|---|---|
| `cap`, `helmet` | On the heads of those without a `helmet` in their `look`, and of those with one. Without them one sees hair and the usual helmet |
| `cut` | `tunic` (to the hips, as usual), `skirt` (to the knee, over bare legs), `coat` (below the knee, open in front), `robe` (to the ankles) or `wrap` (a cloth around the hips, and a bare upper body but for a sash if there is no armour) |
| `second` | The colour of trousers, skirts, hems and belts, and of a cap without a colour of its own. Without it they are a darker shade of the colour of their side |
| `metal` | The colour of helmets and armour. Weapons keep theirs |

A cap or a helmet has a `top`, a `rim` or both. A `height` from 0 to 12000 is for a point, a cylinder and a fan, and is
5000 without it. `color` is that of the top, and `rimColor` that of the rim, of a comb and of prongs.

| `top` | What stands on the head | `rim` | What goes around it |
|---|---|---|---|
| `none` | hair | `none` | nothing |
| `round` | something close to the head | `narrow` | a thick band |
| `point` | something that runs to a point | `wide` | a brim like a plate |
| `flat` | a cylinder | `neck` | a cover for neck and ears |
| `comb` | something round, with a comb from front to back | `face` | a mask with a slit, only for a `helmet` |
| `fan` | hair with a fan of feathers | | |
| `knot` | hair, tied to a knot | | |
| `horns` | something round, with two flat prongs in front | | |
| `beast` | the head of an animal | | |

Upper bodies, upper arms and shields always show the colour of the side, whatever a culture says, because that is how
one tells friend from foe. Whoever has long `ears` or `longHair` shows them under these caps and helmets as well: the
ears are longer there, and two strands fall over the chest. On the screen somebody is as high as four lines of this
text. So choose what makes another outline from afar, and one strong colour rather than three.

### Pictures for a place

Give each kind of place a folder under `scenery`. For example, `scenery/wheels/manifest.json` can give the villages
of the open set a turning wheel. Put the two PNG files beside it and follow [the camera for sprites](add-an-asset.md#the-camera-for-sprites).

```json
{
  "place": "base:village", "canvas": [320, 200], "pivot": [160, 120], "widthPixels": 256, "fps": 12,
  "atlas": { "file": "wheel.png", "cell": [48, 48], "columns": 4, "rows": 3, "frames": 12, "pivot": [24, 24] },
  "parts": [{ "fromTier": 1, "centre": [96, 80], "initialCell": 0, "cellsPerSecond": 6, "sizePixels": 40 }],
  "tiers": { "1": "village.png" }
}
```

- The still picture fills the `canvas`. Its `pivot` lies on the middle of the tile. The game fits `widthPixels` to
  the usual width of this kind of place. Leave it out to count the full canvas, including any transparent margins.
- `"pixelsPerMetre": 22.5` gives the picture the scale of the map instead: a tile looks 48 points wide, which stands for 25
  metres. So a hut beside a windmill is as much smaller as in life. For an orthographic camera it is the width of the
  canvas divided by the metres that the camera sees across.
- `"road": [90, 160]` is the point of the canvas where a road from outside meets the one in the picture, like a gate. The
  road of the map then ends there. Without it, or if the road comes from another side, it goes on under the picture.
- The sheet of the example is 192 by 144 pixels. Count cells from zero across each row, beginning at the upper left.
  Show at least two frames. After `frames` the sheet begins again, so the last row can end early. Use straight alpha.
  No PNG can exceed 4096 pixels in either direction. Leave out `atlas`, `parts` and `fps` if nothing moves.
- Each part puts the cell's `pivot` at its `centre` on the canvas and keeps its proportions at a width of `sizePixels`.
  The game samples the motion `fps` times a second, from 1 to 120. Each part has its own starting cell and speed.
  The tile adds up to seven eighths of the sheet to all its parts so that neighbouring places can move out of step.
  A speed that skips a whole number of loops every sample would stand still, so the checker refuses it.
- Include tier 1 and, with a sheet, at least one part that starts there. Up to 16 parts can share a sheet. The danger of a
  place has no bearing on its picture.
- `"grownBy": ["base:guardhouse", "base:guards-quarters"]` lets the picture grow with the place: every one of these
  buildings that stands there counts one tier more, and without a picture for it the one below stays. A player sees what
  stood there when they last looked. Without `grownBy` the game only shows tier 1, and checks the other files.
- `"culture": "base:norse"` keeps the picture for places that this culture has built, whoever rules there now. Others get
  the picture without a culture, or the usual drawing.
- `"terrains": ["base:forest"]` keeps the picture for places on one of these terrains or at most two tiles away from it,
  so a mine beside a forest can look different from one between bare hills. The closest terrain with a picture counts.
  Others get the picture without terrains. A picture of the culture comes first. Two manifests of a pack cannot claim
  the same place, culture and terrain.
- The last usable manifest for each place, culture and terrain wins. Run `validate` to check file names and sizes. With
  a map containing one of these places, `godot --headless --audio-driver Dummy --path game -- --smoke-test
  --scenery-only` checks that the first moving part shows different frames on the world map, and that pictures grow with
  the buildings. For a terrain without such a place it moves one there.

### Pictures for a unit

`sprites.json` gives a unit pictures of its own in battles, on cards and buttons, on guard in a town, and on the world
map while it leads an army. In the editor and until the pictures are loaded the game draws its figure, so it needs a
`look` too. This is the beginning of one:

```json
[{
  "unit": "marsh:frogman", "framesPerSecond": 24, "scale": 2,
  "motions": [
    { "action": "idle", "frames": 48, "views": [
      { "file": "frogman/idle-0.png", "width": 120, "height": 190, "columns": 10, "x": 55, "y": 178 }
    ] },
    { "action": "walk", "frames": 24, "stride": 970, "views": [] },
    { "action": "attack", "frames": 34, "contact": 16, "views": [] },
    { "action": "die", "frames": 48, "contact": 26, "views": [] }
  ]
}]
```

- **Sheets.** Every motion has eight views, and each of them is a `.png` file, or a `.dds` file made of one, with all
  frames in rows, `columns` in a row. Write its name exactly like the file, with the same capitals and with `/` after a
  folder. `width` and `height` are those of one frame, and `x` and `y` say where somebody stands in it. All frames of a
  sheet have the same size, and a sheet can be up to 8192 pixels wide and high.
- **Views.** The first one looks down to the right on the screen, and the others follow clockwise: down, down to the left,
  left, up to the left, up, up to the right, right.
- **Camera.** It looks from 30 degrees above the ground, turned by 45 degrees, without perspective. A tile of the
  battlefield is 96 points wide and 48 high, and a grown human 88 points high. `scale` is the number of pixels to a point.
  With 2 the picture stays sharp when the player zooms in.
- **Colours.** Clear blue takes the colour of the side, as light or dark as it is in the picture. What counts is
  how far the blue of a pixel is above both its red and its green, as a part of the brightest of the three: up to 20%
  nothing changes, and from 40% on all of it does. Steel and sky blue stay as they are, but navy does not, so paint dark
  cloth nearly grey. With `"dyed": false` nothing changes.
- **`contact`** is the frame in which a blow strikes, a shot leaves, a spell works, a breath begins to hurt or a body
  hits the ground. The game plays a motion so that this frame comes in time. The first frame is number 0, and without a
  `contact` nobody draws back their arm before a blow. A body without one is on the ground with the last frame of `die`,
  and that frame is the one that stays until the battle ends.
- **`stride`** is how far one round of walking or running goes, in thousandths of a tile. A tile is about 1.2 metres.

| `action` | When it is seen |
|---|---|
| `idle`, `walk`, `attack`, `die` | Every unit needs these. With several motions for `attack`, they take turns, or each shows a blow of its own |
| `run` | Whoever is fast enough. Without it they walk faster |
| `shoot`, `cast` | A shot, a spell. Without the first they strike, and without the second they stand |
| `breathe` | Draws breath and breathes at everybody in front. Without it they cast, and without `cast` they draw back as for a blow |
| `shot` | Not them but what flies when they shoot or throw. Without it the game draws an arrow, a javelin or an axe |
| `block`, `flinch`, `stagger` | Wards off a blow, is pushed a little, reels and can do nothing |
| `thrown`, `land`, `lie`, `rise` | Is thrown down, hits the ground, lies there, gets up. Without them `die` stands in |

**What flies.** `shot` has eight views as well, for the direction in which it flies over the ground, and `x` and `y` are
the point of the picture that follows the path. Its frames go round and round. It keeps its colours, has no `contact`, and
the game draws nothing else of it, not even a shadow. It leaves from where a view of `shoot` says with `from`, in
pixels of that sheet, counted from `x` and `y` to the right and down. So a hand above the ground is below zero. If a unit
has several records, as described below, it is enough that the usual one has both:

```json
{ "action": "shoot", "frames": 24, "contact": 13, "views": [
  { "file": "kettle/shoot-0.png", "width": 300, "height": 320, "columns": 6, "x": 150, "y": 290, "from": [[62, -214]] }
] },
{ "action": "shot", "frames": 1, "views": [
  { "file": "kettle/pot-0.png", "width": 60, "height": 48, "columns": 1, "x": 30, "y": 24 }
] }
```

**A breath, and blows in turn.** A [creature with a breath](#a-creature-with-a-breath) can have one motion `breathe`.
The frames up to `contact` show how it draws breath, and take as long as `windUpMs` says. Those from `contact` to
`until` show the breath itself, and take as long as `lastsMs` says, however many they are. The rest follows at the usual
speed. Without `until` it breathes up to the last frame.

With `from` a view says where the mouth is, counted as for `shoot`: one point for all of the breath, or one for each
frame from `contact` to `until`. Small signs of the element gather there while it draws breath and fly from there to the
ground in front of it. Do not paint the fire itself, because the game draws it where it hurts, and not behind a rock.
Without `from` it comes from about where the figure of the game has its mouth.

The game does not measure pictures. How high a banner hangs above somebody and where blows and shots meet them comes from
their `look`, so give a creature with pictures a `body` and a `size` as well that are about as high as it is painted.

A motion for `attack` with a `blow` shows only the blow with that name. The unit has to have it in its `blows`. All other
blows share the motions without a `blow`, so either there is one of those, or every blow has its own:

```json
{ "action": "breathe", "frames": 40, "contact": 14, "until": 32, "views": [
  { "file": "toad/breathe-0.png", "width": 420, "height": 360, "columns": 8, "x": 200, "y": 300, "from": [[96, -120]] }
] },
{ "action": "attack", "frames": 30, "contact": 13, "blow": "right-foot", "views": [] },
{ "action": "attack", "frames": 30, "contact": 13, "blow": "left-foot", "views": [] },
{ "action": "attack", "frames": 26, "contact": 11, "blow": "bite", "views": [] }
```

Sheets need much memory, more than five bytes for every pixel with their smaller copies. Leave three or four empty
pixels at every edge of a frame, or its neighbours shine through when the game shows it smaller, but no more than that.
Leave out frames that nobody would miss. When your pictures are done, press them into a quarter of the memory:

```sh
godot --headless --path game -- --press-sheets=/whole/path/of/your/pack
```

This needs the project and the editor of Godot, see [how to run the game from source](../../README.md#run-it). It writes
a `.dds` file beside every `.png` and changes the names in `sprites.json`, and takes about a second for a large sheet.
After that the game needs only the `.dds` files, so leave the others out of the pack that you give away. Keep them
yourself: change those, and press again. Only sheets that are newer than their `.dds` file take time then. If you have
pressed pictures already and give them another size, write the names with `.png` again before that.

`validate` opens every sheet of a pack and names all that do not fit their record, and pressing ends with the same
check. When the game starts, it opens only the `.png` files, and looks how long the `.dds` files are, because opening
ten thousand of them can take a minute. That finds nearly every mistake, but not one like other `columns` with as many
pixels as before. The game checks such a sheet when it shows it, writes what is wrong into its log, and does without:
one sees the figure that the game draws, or somebody stays as they were in the motion before. So use `validate` before
you give your pack to others.

Cards and buttons show the first frame of the second view of `idle`.

#### A portrait for the panel

The panel of a recruit shows a squad large and from the front. Without anything else it takes the second view of `idle`
and enlarges it. For a sharp picture give the record a `portrait` beside its `motions`:

```json
{
  "unit": "marsh:frogman", "framesPerSecond": 24, "scale": 2,
  "portrait": {
    "file": "frogman/portrait.png", "width": 512, "height": 640, "columns": 8, "x": 256, "y": 612,
    "frames": 32, "framesPerSecond": 12, "scale": 6
  },
  "motions": []
}
```

- It is one sheet with one view, like those above, and its frames go round and round. The last one goes on to the first,
  so let them breathe.
- It has its own `framesPerSecond` and its own `scale`, from 1 to 16. `x` and `y` are the point between the feet. The
  game places it only by that point and by its size, so the camera may stand lower than for a battle, at the height of
  the eyes.
- Clear blue takes the colour of the side here as well, unless the record says `"dyed": false`.
- The game reads the sheet when somebody looks at the squad, beside everything else, and lets go of it when they look at
  another one. Until it is there, the enlarged picture stands in. There is only one of them in memory at a time. A sheet
  can be up to 8192 pixels wide and high, but one of 4200 by 5200 already takes 90 megabytes, and a quarter of that once
  it is pressed. `--press-sheets` presses portraits too.
- A record with `figureOnly`, for a mount alone, cannot have one, because nobody ever looks at it in the panel.

**Races and cultures.** The version of a troop that a race has is a unit of its own, like `base:dwarf-light-infantry`.
Without pictures of its own it borrows those of `base:light-infantry` and is only drawn smaller or larger. A race that
stands in for another asks for those of that one first, and [a form](#a-form-for-some-factions) before that for those of
its usual version. A second record for the same unit with `"culture": "base:norse"` shows the people of that culture,
and the one without a culture shows everybody else.

A people that dresses in its own way may rather have a drawn figure than the pictures of others. With `"pictures": "own"`
in the record of a culture its conventional troops and its captains only show pictures that name this culture, or that
were made for just their version of a race. In the record of a race it means that its versions and forms never borrow
from others, and neither do the champions of a faction that this race leads. Without it both have `"any"`.

**Champions.** They all look like people of the leading race of their faction, whoever they are. There is no version of
them, because they are as strong in every race, but their pictures can be for one race all the same. Name them as if
there were one: `base:dwarf-captain` is every captain in a faction that dwarves lead. Without such a record they borrow
those of `base:captain` in the size of their race, or are drawn if their race has `"own"`. Whoever serves nobody has no
leading race, and shows the usual pictures. If a unit of yours really has such an id, its pictures show nobody else.

**Lords.** `"lord": true` makes a record only for the champion who leads a player. All other champions of the same unit
go on showing the usual record, so a lord stands out beside them:

```json
{ "unit": "base:captain", "lord": true, ... },
{ "unit": "base:captain", "lord": true, "culture": "base:norse", ... }
```

A lord shows the first of these that there is: a record for lords of the culture of the faction, one for lords of every
culture, and then what every other champion of this unit would show. A record for lords can also have a `grip`, a
`weapon` or an `armour`. Whatever these are, any record for lords that fits comes before all others. So a lord in better
armour goes on showing the usual record for lords, unless there is one for lords with this `armour`. Pictures of the
race's own version still come first: if there is a record for `base:dwarf-captain`, a dwarf who leads looks like that one
and not like the lord of `base:captain`. Write `"lord": true` for `base:dwarf-captain` as well if dwarves should have a
lord of their own.

The game shows it wherever it shows the lord: in the window before a game, on the map, on cards, in windows with an
offer for them, in battles and in the last picture of a game. Whoever is chosen as the new lord looks like one from then
on. Whoever only could be chosen, or lies dead until a temple brings them back, does not. It is a picture and nothing
else, and no rule asks for it. A record for lords needs the same motions as every other one, and only champions can have
one.

**Shields, both hands, weapons and armour.** A record can also say for which `grip` it is, `shield` or `bothHands`, and
for which `weapon`, one of those for hand to hand or for shots in the table above. What somebody shoots or throws comes
before what they fight with hand to hand. A record is only used for squads that have all that it names. If several fit,
a record with the right grip comes before one with the right weapon, and that one before one with the right culture.
Without any of them the usual record is shown. Pictures of the race's own version always come before those of the type:

```json
{ "unit": "base:heavy-infantry", "grip": "bothHands", "weapon": "axe", "culture": "base:norse", ... }
```

`armour` makes a record only for squads whose [armour is made at least so well](#better-weapons-and-armour). They change
their look as soon as they get it, and also in the window that offers it to them:

```json
{ "unit": "base:heavy-infantry", "armour": 2, ... }
```

Of several, the highest step that a squad reaches is shown. Better armour comes before the right grip, weapon and
culture, except that whoever fights with both hands gets a record for `bothHands` before any other, so that nobody
shows a shield who has none. If you have records for both ways to fight, give each of them one for better armour. A lord
looks among the records for lords in the same order, before any of the others.

| Records of a unit | A squad has | It is shown with |
|---|---|---|
| for all, `armour` 2 | armour +1 | for all |
| for all, `armour` 1, `armour` 3 | armour +2 | `armour` 1 |
| `shield`, `armour` 2 | shields, armour +2 | `armour` 2 |
| `bothHands`, `armour` 2 | both hands, armour +2 | `bothHands` |
| `bothHands`, `bothHands` with `armour` 1, `armour` 2 | both hands, armour +2 | `bothHands` with `armour` 1 |

Only a unit with `arms` can have an `armour`, from 1 to `best` in `rules.json`. Only one whose `arms` say
`"hands": true` can have a `grip`, and champions who fight with one of the
[weapons of the races](#who-carries-which-weapons). Mace and hammer are two weapons, and two records can name the same
files.

**Shots of somebody who has several records.** Each of them can have a `shot`, and a `from` in its `shoot`. One that lacks
either takes it from the next record of the same unit that fits the squad, in the order from above. So give `shot` and
`from` to the usual record, and whoever gets better armour or fights with both hands goes on throwing the same thing
from the same place. What somebody throws has nothing to do with their armour, and nobody should have to write it down
twice. It stays as large as in the record that it comes from, also if the other one has another `scale`. Only if no
record that fits has a `shot`, the game draws what flies, and without any `from` it leaves as high as the shoulder of a
human. A culture or a race with `"pictures": "own"` does not borrow them from a record for everybody either.

| Records of a unit | A squad has | What it throws, and from where |
|---|---|---|
| for all with `shot` and `from`, `armour` 2 without | armour +2 | both as the one for all says |
| for all with `shot` and `from`, `armour` 2 with a `from` | armour +2 | the same `shot`, from the hand of `armour` 2 |
| for all without, `armour` 2 with both | armour +1 | an arrow, a javelin or an axe that the game draws |

All other motions have to be in each record. Without `shoot` a squad in better armour strikes instead, whatever the usual
record has, or it would wear its old armour for as long as it throws.

**Riders and their mounts.** When a rider dies, the [mount often lives](../design/battles.md) and walks off the field.
The pictures of a rider show both together, so without another word they also fall together. `riderless` names who shows
them apart: a `mount` that walks, and as `rider` somebody on foot who falls. Of the mount you only need a `walk`. If it is
no unit of its own, say so with `"figureOnly": true`:

```json
[
  { "unit": "marsh:pony", "figureOnly": true, "framesPerSecond": 24, "scale": 2, "motions": [
    { "action": "walk", "frames": 24, "stride": 1900, "views": [] }
  ] },
  { "unit": "base:light-cavalry", "framesPerSecond": 24, "scale": 2, "motions": [],
    "riderless": { "mount": "marsh:pony", "rider": "base:light-infantry" } }
]
```

Both need a record without a `grip`, a `weapon`, an `armour` and `lord`. That of the culture of the squad comes first,
and then the one for everybody. If you have records of the riders for better `armour`, write `riderless` into each of
them, or those riders fall together with their mounts. If their `rider` has records for better armour or for lords too,
the body shows it. A race that borrows the pictures of a rider borrows these two as well, and draws them as much smaller
or larger as the rider. An animal that is a unit already, like `base:wolf`, can be a mount too. Take somebody on foot of
the same people as `rider`, because that is who lies there afterwards.

### What land, places and districts look like

The game draws them too. `shape` in the record of a terrain says what stands on it: `plain`, `meadow`, `trees`, `hills`,
`peaks`, `reeds`, `road` or `water`. Without it the ground is `plain`, also that of a sea. Its `color` is that of the
ground, and of the trees and rocks on it. A road becomes a line to the roads beside it, and water gets a shore.

`shape` in the record of a place is `castle`, `town`, `village`, `temple`, `cave`, `camp`, `mound`, `fort`, `ruins`,
`thicket` or `stones`. Without it a town is a `town`, a village a `village`, a temple a `temple` and a lair a `cave`.

`houses` in the record of a culture says how its people build their villages and towns: `gabled`, `longhouse` or
`roundhouse`. Without it their houses are `gabled`. `build` says more about it:

```json
"build": {
  "roof": "hipped", "slope": 9000, "roofs": ["8f9a55", "7d8748"], "walls": ["c9b48a"], "finish": "plain", "stands": "posts",
  "keep": { "top": "dome", "steps": 1, "walls": "b9c2b0", "roof": "5f8a6a" },
  "temple": { "top": "tiers", "steps": 2, "walls": "c9b48a", "roof": "7d8748" }
}
```

| Part | What it can be |
|---|---|
| `roof` | `gabled`, `hipped` (four slopes), `raised` (four slopes with corners turned up), `flat` (with a low wall around it), `barrel` (round from side to side) or `tent` (a round house under cloth) |
| `slope` | How steep it is, from 3000 to 20000. 10000 is usual |
| `roofs`, `walls` | From 1 to 4 colours. Every house takes one of each |
| `finish` | `plain`, `beams` (dark ones on the wall), `logs` (that lie on each other) or `columns` (in front of the wall) |
| `stands` | `ground`, `step` (a low base of stone) or `posts` |
| `fence`, `fenceColor` | `stone` or `stakes`: what goes around a town, and its colour |
| `keep`, `temple` | The largest building of a capital, and the temple of a town and on the map |

Longhouses and round houses have their own roof and walls, so with them only the colours, the fence, the keep and the
temple count. A `keep` or a `temple` has its own colours for `walls` and `roof`, and is put together from these:

| Part | What it can be |
|---|---|
| `top` | `roof` (a large house), `teeth` (a block with battlements and four towers), `dome` (from a `slope` of 12000 on a high one with a slender tower), `tiers` (three roofs above each other), `tower` (with sides that bend inward), `spire` (a house in front of a tower with a pointed roof) or `tree` (a large one in a ring of stones). Without it you see the usual building in your colours |
| `steps` | From 0 to 5. From 4 on they are of the colour of the walls, with a stair in front in that of the roof |
| `slope` | That of its roof or dome. Without it a `roof` has that of the houses |

#### Ground sheets

Place an optional `ground.json` and `ground.png` next to `pack.json`. The last pack with a manifest supplies the
whole sheet. A faith omitted from it keeps the usual flat colours. For example, a horizontal strip of three paintings
can be described like this.

```json
{
  "columns": 3,
  "rows": 1,
  "padding": 4,
  "materials": ["heath", "peat", "chalk"],
  "climates": { "base:order": ["heath", "peat", "chalk"] }
}
```

Name the cells once each, left to right and then down. The PNG can be up to 4096 pixels each way, with up to 32 cells.
Leave at least eight pixels each way after trimming the padding from every edge of every cell. Paint the ground from
above without objects or shadows. One painting covers about nine steps along each axis. Copies reflect at their edges.

The three names of a climate give the main surface around the home, the secondary surface and smaller patches.
Repeat a name to use fewer surfaces. The map ID determines their pattern. The campaign view blends neighbouring
surfaces and lays the coast, water and roads over them. The passability of water determines the kind of shore.
Movement, map files, battles and the rules of sight keep using the original terrain.

#### The land around a home

The land can fit those who live there. `land` in the record of a culture names other colours for some kinds of it, by the
id of the terrain:

```json
"land": { "base:grass": "4f9a7a", "base:forest": "1f5f56", "base:hills": "748794" }
```

Around the start of such a people everything has these colours for 24 tiles, and from there it slowly goes back to the
usual ones, which it has again after 48 tiles. Where two homes are close to each other, their land is mixed over twelve
tiles, so nobody sees a line. The small map, the ground of towns and battlefields go with it, and so do single trees and
the grass on hills. It is only a look: nothing of it changes what the land costs or what is there, and it stays when a
home falls. Land that nobody has seen does not show it. Where the open ground is darker than 87, land that nobody sees
at the moment lies in more mist than usual, so that one still sees where one's sight ends.

You have to see everything on it as well as on the usual land, so `validate` refuses colours that break a rule. What you
leave out counts with its usual colour. Brightness goes from 0 to 255 and is 30% red, 59% green and 11% blue:

| Rule | Why |
|---|---|
| Land has a brightness from 40 to 180, and a road one up to 210 | Names, ways, flags and figures show on it |
| A road is at least 20 brighter than all dry land | So whoever has pale grass needs a paler road, too |
| Woods are at least 24 darker than meadows and plains | A wood is a wood at first sight |
| Water that one can wade through is at least 40 brighter than water that nobody can enter | Everybody sees where they can cross. The deep water itself belongs to nobody and cannot be changed |
| The red, green and blue of two kinds of land are at least 30 apart in all | It is the root of the sum of their squares |

**Sides.** One culture can look different under some faiths. Each entry of `sides` names `elements`, `faiths` or both, and
fits every faith that has one of these elements or is one of these faiths. The first one that fits counts. It only says
what is different in `houses`, `build`, `dress`, `shield` and `land`, everything else is that of the culture, and `null`
takes something back to the usual, in `land` also a single colour:

```json
"sides": [{
  "elements": ["base:fire"],
  "build": { "roof": "flat", "roofs": ["6b5a4a"], "stands": "ground" }, "dress": { "cut": "wrap", "cap": null },
  "land": { "base:grass": "96748a", "base:hills": null }
}]
```

A culture that is [like another one](#like-another-one) has its sides too. A place keeps the look of the culture and the
faith that began closest to it, whoever rules it later. No rule reads any of this.

`look` in the record of an element says how its spells look in battle: `light`, `flashes`, `storm`, `flames`, `stones`,
`ice`, `shadows` or `thorns`. Without it they are `light`. They have the `color` of the element, only brighter, so that
they can be seen in the sun.

`shape` in the record of a district says what is built there: `barracks`, `range`, `tower`, `vault`, `brewery`,
`smithy`, `temple`, `guardhouse` or `market`. Without it, or with `houses`, they are plain houses. In the first three a
building shows what it is for: riders come from a barn, `training` happens in a yard, and spells are taught under a
dome.

### The name of your game

A `title.png` in the folder of your pack stands on the first screen in place of the name of the game. It takes as much height
there as the plain letters would, at most half of the width of the screen, and keeps its shape. So draw it wide, with
nothing behind the letters, and about 500 pixels high for large screens. It can have up to 4096 each way. Of several
packs with one, the last shows. The window keeps the name of the game.

### What it sounds like

`sounds.json` says which files belong to what. This one has two sounds for a shot, and chance picks one of them each time:

```json
[{ "cue": "shot", "volume": 40, "files": ["files/bow-1.ogg", "files/bow-2.ogg"] }]
```

The files are Ogg Vorbis (`.ogg`) and lie in the folder of the pack. Write their names exactly like the files, with the
same capitals and with `/` after a folder. `volume` goes from 1 to 100, and is 100 without it.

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
where the packs are that they were made with. When a later version has no longer all of its races, the old ones
[join others](#a-race-that-joins-another). If a squad has more figures in a saved game than your pack gives it now, the
healthiest stay, and what the others had heals them. Nobody keeps more health than a rested one has in your pack now.

Your pack is yours, under any licence you like. What you copied from the open set stays under MIT. See
[what is open and what is not](../licensing.md).
