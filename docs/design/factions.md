# Factions

A faction is a faith, a culture and three picks of a race. It stays the same for a whole campaign. Diplomacy never
changes who somebody is, and never takes troops away.

**Decided**: before a game one chooses the first and the second element of a faith, the primary, the secondary and the
tertiary race, which can all be the same, and the culture. 36 faiths and three cultures make 108 factions, each with its
picks of races.

## Faith

**Decided**

- Eight elements in opposed pairs: Life and Death, Order and Chaos, Earth and Air, Fire and Water. More may follow,
  always as a pair.
- A faith joins two elements. The same one twice is a pure faith. Two different ones are a faith of their own, with its
  own view of both. Their order does not matter, and there are never more than two.
- Every pair is allowed, opposites too. Eight elements give 36 faiths: room to grow, not a promise to build them all.
- Sharing an element gives neither friendship nor troops. Uniting opposites makes nobody neutral or stronger.
- A faith follows one divine force, and each culture has its own god for that force.
- Both elements of a faith change how well its people [resist](battles.md#resistance) spells: 10% better against the
  same element, 10% worse against its opposite.

**Provisional**

- Heroes serve the god of their own faction. Spells come from the faith.
- Every faith can be played, and has a [creature](#creatures) of its own. Those without spells or a starting army of
  their own do without spells and start like most others.

## Culture

**Decided**

- Celtic, Norse and medieval European to begin with. More can be added as data.
- A culture is mostly looks, mythology and flavour. It also changes unit stats a little and has a say in diplomacy.
- It is more than looks: it changes many little things. One of them is the mythology from which the special creatures of a
  faction come.
- Two factions can share a faith and differ in culture, as rivals or as allies.
- History guides the flavour. It is never meant literally.

**Provisional**

- A culture changes a few stats of the nine conventional types by 10% at most. All cultures are worth about the same, see
  [Balance](balance.md#cultures-and-races), so prices stay as they are.

| Culture | Its customs |
|---|---|
| Celtic | All troops are 8% faster and do 6% more damage, but have 4 less armour |
| Norse | Infantry does 10% more damage |
| Medieval European | Riders have 6 more armour |

- A point of armour counts as 1% here, because it changes the damage that somebody takes by about that or less. So 6 more
  spare a rider 4 to 5% of it.
- Customs hold in every battle, for all squads of the faction: those of its armies, its guards, and the recruits from
  [captured towns](settlements.md#captured-towns), who fight like the people of their ruler. That is the simplest rule,
  because a squad does not remember its people yet. It has to change when recruits keep their culture, as it is decided
  under [Equipment](equipment.md).
- Creatures, outsiders, heroes and mercenaries have no customs, and neither has anybody who belongs to no faction, like
  the guards of a lair and roaming bands.
- Sharing a culture never forces peace or war.

**Open**: more of it. A culture will change many more little things, and which of them has not been decided. The numbers
above are a beginning. They are in `customs` in `content/base/cultures.json`, where every culture can have as many as it
needs.

## Race

**Decided**

- Humans, Elves and Dwarves. A faction picks three times and may repeat itself. Each race fits every faith and all three
  starting cultures.
- The first pick leads. It sets the theme of the faction, even when both others are the same other race. Saves keep the
  order.
- One pick gives a race's traits and the standard versions of its troops. Two give improved versions and special
  abilities, three the deepest specialization.
- Ordinary squads keep 100% of their experience with one race, 90% with two and 80% with three, in played and automatic
  battles alike. Heroes keep all of it. Mixing races costs nothing else.
- At equal price and level all races are about equally strong. Elves strike faster and lighter, shoot farthest and most
  accurately, and have the least health. Dwarves strike slower and harder, shoot the shortest distance and least
  accurately, and have the most health. Humans are in between. Armour is the same for all.

**Provisional**

- Each race has its own version of the nine types, at the same price. Those of humans are the numbers in the unit files.

| Compared with humans | Elves | Dwarves |
|---|---|---|
| Health | 10% less | 6% more |
| Blows | 10% lighter, in three quarters of the time | 10% harder, in five quarters of the time |
| Shots | 4% lighter, 20% farther, 10% more accurate | 10% harder, 12% shorter, 10% less accurate |

- A second pick of a race improves its own versions of the nine types in what the race is good at, and a third one
  improves them more. It holds for the same squads as the customs of a culture, and comes on top of them.

| Picks | Elves | Dwarves | Humans |
|---|---|---|---|
| two | strike and shoot 2% faster, shoot 3% farther | 2% more damage | 1% better at all of it: move, strike and shoot faster, shoot farther, more damage |
| three | strike and shoot 4% faster, shoot 6% farther | 4% more damage | 2% better at all of it |

- These numbers stand in for the improved versions and the special abilities, until those are decided. They are small,
  so that one race is no better choice than a mixed people that picks the best from each. None of them is armour, which is
  the same for all races.

- A faction recruits the versions of all its races. Its starting army and its garrisons are those of the leading race.
- The numbers are in `content/base/races.json`. Simulated battles make sure that no race is stronger, see
  [Balance](balance.md#cultures-and-races).

**Open**: the improved versions and special abilities that a second and a third pick bring.

## Troops

**Decided**

- There are nine conventional types for every faction. [Guilds](settlements.md#guilds) in its towns unlock them one by
  one. What they cost and need decides between a few strong squads and many cheap ones that cover more ground.
  - Infantry: fast, cheap light infantry; skirmishers with a few weapons to throw, who also last in melee; very strong
    and very expensive heavy infantry.
  - Cavalry: fast light riders, fast mounted archers, and fast heavy shock cavalry. Generally stronger and more
    expensive than infantry.
  - Ranged: cheap archers; stronger archers in armour who hold their own in melee; stealthy rangers, the best shots and
    the most expensive, decent in melee, with less armour than the ones before.
- Races improve these nine types. They never lock one. Weapons alone do not make troops stronger, and the race of a
  squad decides which weapons it can carry, see [Equipment](equipment.md).
- Faith and culture together decide which mythological creatures a faction can recruit. Outsiders such as goblins, orcs
  and centaurs can join too. They use up no race pick and do not slow down learning.
- The mages' guild unlocks magical creatures.
- A captured town still recruits the troops of the faction that it belonged to first. See
  [Captured towns](settlements.md#captured-towns).

**Provisional**

- Prices come from simulated battles, see [Balance](balance.md).
- All light infantry carries spears, which stop a charge. **Decided, not built yet**: it starts with a spear only where
  its race may use one, see [Equipment](equipment.md). If spears stop a charge at all is open, see
  [Battles](battles.md).
- A creature can name a faith, a culture or both. It follows every faction that has all that it names. Outsiders come
  with the guild of the troops that they are most like.

**Open**: which creatures join whom, and what outsiders ask for. Until that is decided, those below stand in, under
working titles.

## Creatures

**Provisional**

- Each of the three circles of the mages' guild calls one creature for every faction. The first and the last come from
  the mythology of its culture, and the one of the larger circle from its faith.
- Every faith is named by itself, because a blend is more than its two elements. Several faiths can share a creature.
- Some creatures belong to the tales of one culture or two. Then they only come to a faith there, and the same faith has
  somebody else in the others.
- Creatures differ in what they do in a fight, and cost what they are worth there, see [Balance](balance.md). The one of
  the faith should do something that the two of the culture do not. So the medieval Europeans, who have unicorns, have
  no water horses, and the Norse, who have wolves, no fire hounds.

| Culture | Summoning circle | Great circle |
|---|---|---|
| Celtic | Boars, who charge and then hold their own | Giants, whose rare blows throw people through the air |
| Norse | Wolves, many and quick | Cave Trolls, slow and tough |
| Medieval European | Lions, few and strong | Unicorns, fast, with a hard charge |

| Larger circle | Faiths of every culture | Faiths of some cultures | Why them | In a fight |
|---|---|---|---|---|
| Marble Guardians | Order | Celtic and medieval European: Earth, Order and Earth, Death and Order | Stone that was given a shape and a duty. With Death and Order it watches over graves | slow, heavy, hard to hurt |
| Valkyries | | Norse: Death and Order, Order and Air | They bring the fallen to their hall with honour | hold a line and stop a charge |
| Sun Riders | Life and Fire, Life and Order, Life and Air | Celtic and medieval European: Order and Air | The sun, its warmth, its light in the sky and its steady course | throw a few hard spears, and charge when those are gone |
| Walking Trees | Life, Life and Earth, Life and Chaos, Earth and Water | | What grows, and what nobody keeps from growing | the slowest and the toughest |
| Ghosts | Death, Life and Death, Death and Water | | Neither alive nor gone, and those whom the sea has kept | half of all blows go through them, and nothing throws them |
| Skeletons | Death and Chaos, Death and Earth | | The dead called up out of the ground | eight of them, weak one by one |
| Demons | Chaos and Fire, Order and Chaos | | Fire without a law, or bound by a contract | strong and quick, and no blow stops them |
| Ogres | Chaos, Chaos and Earth | | Raw force | slow, and throw people around |
| Wild Hunters | Air, Chaos and Air, Death and Air, Air and Earth | | The hunt that rides with the storm, over hills and with the dead | riders who shoot |
| Fire Hounds | | Celtic and medieval European: Fire, Air and Fire, Death and Fire | Flames that run, with the wind or over a pyre | fast, fierce, and soon dead |
| Fire Giants | | Norse: Fire, Air and Fire, Death and Fire, Earth and Fire | They come from a land of fire | two of them, who hit hard and fall sooner than a troll |
| Living Armour | Order and Fire, Fire and Water | Celtic and medieval European: Earth and Fire. Norse: Earth, Order and Earth | What a forge makes out of ore, fire and water. In the north the best smiths live under the hills | slow, with the hardest armour, but archers can keep away from it |
| Water Horses | | Celtic and Norse: Water, Chaos and Water, Air and Water | Rivers and waves that nobody tames | fast, ride through everybody, but bite weakly |
| Water Spirits | Life and Water, Order and Water | Medieval European: Water, Chaos and Water, Air and Water | The soul of a spring, a river or the sea | hurt little, but throw people back or off their feet |

- Goblins and Wolf Riders are outsiders and no creatures of a circle. They stay at home with Chaos, and come with the
  barracks and the stables. Both also join Life and Chaos, the wilderness. Goblins join Chaos and Earth, because they
  live in caves, and Wolf Riders join Chaos and Air. The other blends of Chaos have none.

**Open**: the legendary creature that each faction will have at its Great Temple, and what else the temple will do.
Nothing stands in for either, see [Settlements](settlements.md).

## Spells

**Provisional**

- Every faith has spells of its own, as many as the others from each library. Faiths differ in what their spells do.
  How [casters](battles.md#spells) use them is the same for all.
- One spell needs no library at all. Each library of the mages' guild teaches more to every caster of the realm, wherever
  it stands.

**Open**: the spells of each faith. Until they are decided, these stand in:

| Library | Order protects and judges | Chaos rages and breaks |
|---|---|---|
| none | Smite: damage | Wild Bolt: damage |
| library | Mend: healing. Shield: more armour | Frenzy: more damage, less armour. Rust: less armour for an enemy |
| larger library | Bind: an enemy is slow and weak. Rally: damage and speed for everyone nearby | Panic: all enemies nearby are slow and weak. Rush: speed for everyone nearby |
| great library | Judgement: damage to all enemies nearby | Ruin: damage to all enemies nearby |

## In the prototype

- Order and Chaos are ready-made: pure faiths, medieval European and Norse, with humans only. Both learn at full speed.
- One window before a game asks for everything: who you are, who each of your rivals is, how many there are in a random
  world, and how hard it shall be. Every faction has six lists: Faith 1, Faith 2, primary, secondary and tertiary race,
  and culture. For a rival each of them can say "Any", which is different in every game. The window says what your choice
  brings, and what is still missing.
- On a map the same window begins with the factions of the map. Others can take their places, for you and for rivals,
  except where the map keeps a start for its own people.
- Only Order and Chaos have spells of their own so far. Nothing is made up for the others. Every faith and every culture
  has its [creatures](#creatures).
- Any other faction is named after its faith and wears the mixed colours of its elements. If that name or that colour is
  taken, it gets the culture or the race before its name, and another colour.
- Everyone starts with a champion and four squads, at the same total price.
- Nobody meets their own people: the same faith, culture and races cannot be in a game twice.
