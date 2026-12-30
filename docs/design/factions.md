# Factions

A faction is a faith, a culture and three picks of a race. It stays the same for a whole campaign. Diplomacy never
changes who somebody is, and never takes troops away.

**Decided**: before a game one chooses the first and the second element of a faith, the primary, the secondary and the
tertiary race, which can all be the same, and the culture. Every faith goes with every culture, and each of them has its
picks of races.

A culture can reserve some families for later. Its optional `startingRaces` list limits all three picks
in new campaigns for players and rivals alike. Faith determines which branches appear for each
available family. If a map or preset calls for a family that is unavailable, the first available family
takes its place. Saved factions keep their original picks. The complete roster remains available for
content checks and balance reports.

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
- Every faith can be played, and has [spells](#spells) and a [creature](#creatures) of its own. Those without a starting
  army of their own start like most others.

## Culture

**Decided**

- Celtic, Norse and medieval European to begin with. More can be added as data.
- A culture is mostly looks, mythology and flavour. It also changes unit stats a little and has a say in diplomacy.
- It is more than looks: it changes many little things. One of them is the mythology from which the special creatures of a
  faction come.
- Two factions can share a faith and differ in culture, as rivals or as allies.
- Whoever sees a village or a soldier can tell the culture: by the shape of roofs, by headgear, clothes and shields, and
  by a few strong colours. A pack can also give a culture sides, so that its people look different under some faiths. No
  rule ever asks for any of it.
- History guides the flavour. It is never meant literally.
- A pack can keep a culture for later. Then nobody can choose it and no rival has it. A map or a ready-made faction that
  names it begins with the first culture that is open, and with the same faith. Games that already run with it go on.

**Provisional**

- A culture changes a few stats of the nine conventional types by 10% at most. All cultures are worth about the same,
  see [Balance](balance.md#cultures-and-races), so prices stay as they are.

| Culture | Its customs |
|---|---|
| Celtic | All troops are 8% faster and do 5% more damage, but have 4 less armour |
| Norse | Infantry does 10% more damage |
| Medieval European | Riders have 4 more armour |

- A point of armour counts as 1% here, because it changes the damage that somebody takes by about that or less. So 4
  more spare a rider about 3% of it. With more, their heavy cavalry would have more armour than heavy infantry that
  fights with [both hands](equipment.md#shields-or-both-hands), and heavy infantry shall have the most.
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

- Humans, Elves and Dwarves. A faction picks three times and may repeat itself. Each race fits every faith and every
  starting culture.
- The first pick leads. It sets the theme of the faction, even when both others are the same other race. Saves keep the
  order.
- One pick gives a race's traits and the standard versions of its troops. Two give improved versions and special
  abilities, three the deepest specialization.
- Ordinary squads keep 100% of their experience with one race, 90% with two and 80% with three, in played and automatic
  battles alike. Heroes keep all of it. Mixing races costs nothing else.
  A pack can have races of its own that learn more slowly.
- At equal price and level all races are about equally strong. Elves strike faster and lighter, shoot farthest and most
  accurately, and have the least health. Dwarves strike slower and harder, shoot the shortest distance and least
  accurately, and have the most health. Humans are in between. Armour is the same for all.
  A pack can give its own races more or less armour.

**Provisional**

- Each race has its own version of the nine types, at the same price. Those of humans are the numbers in the unit files.

| Compared with humans | Elves | Dwarves |
|---|---|---|
| Health | 10% less | 6% more |
| Blows | 10% lighter, in three quarters of the time | 10% harder, in five quarters of the time |
| Shots | 4% lighter, 20% farther, 10% more accurate | 10% harder, 12% shorter, 10% less accurate |
| Riders who charge | 15% harder | the same |

- A second pick of a race improves its own versions of the nine types in what the race is good at, and a third one
  improves them more. It holds for the same squads as the customs of a culture, and comes on top of them.

| Picks | Elves | Dwarves | Humans |
|---|---|---|---|
| two | strike and shoot 2% faster, shoot 3% farther | 2% more damage | 1% better at all of it: move, strike and shoot faster, shoot farther, more damage |
| three | strike and shoot 4% faster, shoot 6% farther | 4% more damage | 2% better at all of it |

- These numbers stand in for the improved versions and the special abilities, until those are decided. They are small,
  so that one race is no better choice than a mixed people that picks the best from each. None of them is armour, which
  is the same for all races of the open set.
- A faction recruits the versions of all its races. Its starting army and its garrisons are those of the leading race.
- Its lord and its heroes look like the leading race, too, but they are equally strong in every race.
- Each race has weapons of its own, see [Equipment](equipment.md#who-carries-what). One tells them apart by their
  bodies too: elves are slender, with pointed ears and long fair hair, and dwarves short and broad, with large heads and
  red beards. All of these looks stand in until the art of the finished game replaces them.
- The numbers are in `content/base/races.json`. Simulated battles make sure that no race is stronger, see
  [Balance](balance.md#cultures-and-races).

**Built**: a pack can let a race stand in for another under certain elements, in certain cultures, or only where both
come together. No race of the open set does. In this example a pack brings Reedlings, a branch of the Elves, who take
their place under every faith with Water but one:

| Elements of the faith | Races to choose from |
|---|---|
| without Water | Humans, Elves, Dwarves |
| Water and any other but Life, or Water alone | Humans, Reedlings, Dwarves |
| Water and Life, in either order | Humans, Elves, Dwarves and Reedlings |

- The last line is an exception that a pack can make: a second element that lets both stand side by side. It is asked
  first. A faction still picks three times there, one to three different races, and any of them can lead.
- Before a game the lists show exactly the races that are there. Whoever has picked Elves and then chooses Water has
  Reedlings, and gets the Elves back with another element. A rival whose faith is left to luck has whoever is there under
  the faith that luck brings.
- A culture can have a people of its own. The same pack brings two cultures: the Delta, where Stilters stand in for
  Dwarves, and the Belltowers, where Bellfounders stand in for Elves, as they do in the Norse culture. Both races have an
  exception: there are no Stilters with Fire, and no Bellfounders with Water, which brings the Reedlings.

  | Culture | Faith | Races to choose from |
  |---|---|---|
  | Delta | Earth | Humans, Elves, Stilters |
  | Delta | Fire, alone or with Earth | Humans, Elves, Dwarves |
  | Delta | Water and Life | Humans, Elves, Stilters and Reedlings |
  | Belltowers or Norse | Earth | Humans, Bellfounders, Dwarves |
  | Belltowers or Norse | Water | Humans, Reedlings, Dwarves |
  | Belltowers or Norse | Water and Life | Humans, Elves, Dwarves and Reedlings |
  | Celtic or Medieval European | Earth | Humans, Elves, Dwarves |

- As long as somebody has not chosen a culture, nobody is in the lists who needs a certain one. A wish for Dwarves also
  holds for Stilters, if luck brings the Delta. The explanation of the list of cultures names the races of each of them,
  under the elements that are chosen. Cultures with the same races share a line, and races that a culture only has with
  other elements stand below.
- At most one race takes the place of another in each culture under each pure faith. A pack in which two do it is
  refused, and the message names both.
- Ready-made factions and maps that name the other race of the two get the right one when a new game begins. A game that
  runs already keeps its people as they are, even if its pack changes later where somebody stands in.
- Captives and what merchants sell never come from a race that stands in for another. So a pack with such a race changes
  no dice for all others. Only a faith with both side by side has more peoples than before, and there the same seed can
  bring other ones.
- A race can also have other numbers for single types: a squad of two large figures instead of six, for example, with
  their own weight, room and reach. Defence, offence and price stay those of the type.
- What a race wears can be better or worse than that of the type, and its charge harder or softer. In the example the
  armour of Bellfounders is a fifth better, and the heavy cavalry of the Stilters charges half as hard again, because
  only two of them do the work of three.
- A race can also have armour by nature: up to 50 points for everybody, or for single types, on top of what they wear.
  With 12 points heavy infantry has 72 instead of 60, and archers, who wear nothing, have 12. In battle it is one
  armour: a shield or better work adds to it, a spell takes from it, and it ends at 100 like all armour. The card says
  how much of it is by nature. When it says what a unit is good at, "heavy armour" is only what they wear.
- A race can march farther or less far on the map than others, from half as far to twice as far. All Stilters go 20%
  farther. An army still goes only as far as its slowest squad, so heavy infantry of another race slows them down as
  before. Logistics adds the same distance as for everybody.
- A race can resist spells of single elements by nature, whatever its faith is, up to 50% of each. The Reedlings resist
  Water with 15%. That adds to what their faith and enchanted armour give them: under the pure faith of Water they
  resist it with 35%, and Fire hurts them 20% more, like all of that faith. Reedlings who serve nobody have the 15% too,
  because it comes from their bodies. See [Resistance](battles.md#resistance).
- A race can carry the elements of its faith. Its blows, throws and shots then do a small share of extra damage of each
  of them, as if its weapons were a little [enchanted](equipment.md#enchanting), and whoever resists an element is
  spared as much of it. The Bellfounders of the example do 4% more damage of each element of their faith, so 4% of Air
  and 4% of Earth under a faith of both, and 8% of Air under the pure one. What an Enchanter adds comes on top. It is
  the faith of whoever they fight for: recruits of a captured town strike with that of their new ruler, and whoever
  serves nobody has nothing of it. The [strength](balance.md#strength) on the map counts it.
- A race can learn at a pace of its own, from half as fast to as fast as others. The Stilters of the example keep 80% of
  what others would. That comes on top of what a people of several races keeps, so among three races it is 64%. What
  they miss goes to nobody, and lords and heroes learn as ever.
- A race can have a form of a type that is only there for some faiths and cultures, with a name, numbers and a size of
  the squad of its own. In the example some troops of the Stilters are Low Stilters in the Delta, who only have another
  name, and under Air two Tall Stilters make a squad of heavy infantry there:

  | Heavy infantry of the Stilters | Who they are | Figures in a squad |
  |---|---|---|
  | Delta, Air | Tall Stilter | 2 |
  | Delta, any other faith without Fire | Low Stilter | 4 |
  | none, because they serve nobody | Stilter | 4 |

  (**Provisional**) A faction always has exactly one version of each of the nine types of a race. It is the same one in
  its first army, on guard, among its recruits and in a town that somebody else captures, because there the faith and
  the culture of the town count. Whoever serves nobody, like captives and mercenaries, has the usual version. Price,
  needs, offence and defence stay those of the type, and weapons those of the race. A game that runs already keeps its
  squads as they are, unless their whole race has joined another one, as below.
- A pack can give a type other numbers while somebody plays, and its squads have them from then on. If they have less
  health than before, nobody keeps more than a rested one has today. If fewer of them make a squad, the healthiest stay,
  and what the others had heals them.
- (**Provisional**) A form can also resist elements, carry its faith and learn at a pace of its own. What it says about
  one of the three takes the place of what its race has.
- (**Provisional**) A race can join another one. In a later version of the example the Reedlings and the Bellfounders
  have become one race, the Shorelings, who stand in for Elves in three cultures. What each of the two had by nature lives
  on in a form:

  | Culture | The troops of the Shorelings |
  |---|---|
  | Belltowers | all are Bellfounders, do 4% more damage of each element of their faith, and learn 10% less than others |
  | Delta | four of the nine types are Reedlings and resist Water with 15%, the others are Shorelings |
  | Norse | all are Shorelings |

  Nobody can pick the old races any more, and nobody meets them. Saved games, maps and the choice that the game remembers
  go on with the new race. Every pick stays in its place, so whoever led still leads, and two picks that have become the
  same race count as two of it. A game that runs has the new race also where nobody else could pick it. In a new one
  whoever has its place comes instead: Reedlings of the Celtic culture become Elves.
- When a saved game has squads of an old race, each of them becomes the same type of the new one, in the form for the
  faith and the culture of its people. For guards, and for those who defend their homes, that is the people of their
  town. Those who serve nobody get the usual version. Level, experience and equipment stay. The health of the whole
  squad stays, too, as far as the new one has room for it: two unhurt giants become six unhurt soldiers, and nobody is
  healed for nothing. Only recruits of a captured town that has the faith of its new ruler get the form of that ruler,
  because nothing in a save tells where they came from.
- Before a game the text about a faction says which troops come in which form: "Low Stilter: light infantry and archers.
  Tall Stilter (2 in a squad): heavy infantry. All others are plain Stilter troops." If most of the nine types have one
  form, it names the rest of them instead, like "Low Stilter: all Stilter troops except heavy infantry." If all have the
  same one, that is the whole sentence: "All Shore troops here are Bellfounder troops." The explanations of the lists of
  races say the same, as soon as faith and culture are chosen.
- It also names the distance, the speed in battle, the natural armour, the resistance and the elements of its races, and
  how much experience they keep, like "Bellfounder troops do 4% more damage of Air and 4% of Earth by nature." Each of
  these sentences names only those of whom it is true: all of a race, those of one form, all plain ones, or single types,
  as in "Mud light infantry have 12 armour by nature, on top of what they wear."
- Its people can have another word before their name and other colours under each faith. That shows in the explanation of
  a squad, and no rule asks for it.

The [page about packs](../procedures/make-a-pack.md#a-race-that-stands-in-for-another) says how.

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
- Nine elite squads come on top of the nine types, the same for every faction and in the version of each of its races.
  They are few, strong and dear, and stand behind the others in the list of recruits. [What two guilds build
  together](settlements.md#what-two-guilds-build-together) unlocks them. Their names are plain working titles:

  | Squad | Figures | Gold | What it is good for |
  |---|---|---|---|
  | Elite Guard | 3 | 400 | holds a place: tough, and never thrown down |
  | Elite Axeman | 3 | 450 | each blow of a great axe hits up to three |
  | Elite Breaker | 2 | 550 | large and heavy, runs into those who hem it in and breaks out |
  | Light Magic Rider | 3 | 450 | the fastest of all, strikes the hardest of the three and can take the least |
  | Medium Magic Rider | 3 | 500 | between the two others in everything |
  | Heavy Magic Rider | 3 | 550 | slower, takes the most of the three |
  | Elite Archer | 3 | 380 | shoots farther and hits more often than all others, but is weak hand to hand |
  | Elite Hunter | 3 | 440 | hard to see like rangers, and can defend itself with a weapon for both hands |
  | Elite Marksman | 2 | 520 | large, in heavy armour, with heavy shots that also go through the tough hide of large creatures |

  Heavy infantry still has the most armour of its faction, as has been decided. So whoever takes more than it does has
  more health and not more armour. Elves have no axes and hammers, and carry great swords instead. The weapons of the
  riders and the shooters shine in the colour of the first element of their faith, which only shows whom they serve.
  From the helmet of the Elite Archer a plume in the colour of its side sweeps backwards, so that one can tell it from
  an ordinary archer from afar. No elite shooter walks so fast that infantry gives up on it, as it does on rangers.
- A pack can give some factions a squad of their own in the place of another one, see [Whom a unit
  follows](../procedures/make-a-pack.md#in-the-place-of-another-one).
- Light infantry stops a charge. It carries spears where its race uses them, see
  [Equipment](equipment.md#who-carries-what). If it stops a charge at all is open, see [Battles](battles.md).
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
- [Large creatures](battles.md#large-creatures) on foot strike several enemies at once and break out of a crowd.

| Culture | Summoning circle | Great circle |
|---|---|---|
| Celtic | Boars, who charge and then hold their own | Giants, whose rare swings are the widest and throw whole groups through the air |
| Norse | Wolves, many and quick | Cave Trolls, slow and tough, who strike several at once |
| Medieval European | Lions, few and strong | Unicorns, fast, with a hard charge |

| Larger circle | Faiths of every culture | Faiths of some cultures | Why them | In a fight |
|---|---|---|---|---|
| Valkyries | | Norse: Death and Order, Order and Air | They bring the fallen to their hall with honour | hold a line and stop a charge |
| Sun Riders | Life and Fire, Life and Order, Life and Air | Celtic and medieval European: Order and Air | The sun, its warmth, its light in the sky and its steady course | throw a few hard spears, and charge when those are gone |
| Walking Trees | Life, Life and Earth, Life and Chaos, Earth and Water | | What grows, and what nobody keeps from growing | the slowest and the toughest, whose branches sweep wide |
| Ghosts | Death, Life and Death, Death and Water | | Neither alive nor gone, and those whom the sea has kept | half of all blows go through them, and nothing throws them |
| Skeletons | Death and Chaos, Death and Earth | | The dead called up out of the ground | eight of them, weak one by one |
| Demons | Chaos and Fire, Order and Chaos | | Fire without a law, or bound by a contract | strong and quick, and no blow stops them |
| Ogres | Chaos, Chaos and Earth | | Raw force | slow, and throw several people around at once |
| Wild Hunters | Air, Chaos and Air, Death and Air, Air and Earth | | The hunt that rides with the storm, over hills and with the dead | riders who shoot |
| Fire Hounds | | Celtic and medieval European: Fire, Air and Fire, Death and Fire | Flames that run, with the wind or over a pyre | fast, fierce, and soon dead |
| Fire Giants | | Norse: Fire, Air and Fire, Death and Fire, Earth and Fire | They come from a land of fire | two of them, who swing hard and fall sooner than a troll |
| Living Armour | Order, Earth, Order and Earth, Order and Fire, Fire and Water | Celts and medieval Europeans with Death and Order or Earth and Fire | What a forge makes out of ore, fire and water. The armour keeps its orders long after its wearer dies | slow, with the hardest armour, but archers can keep away from it |
| Water Horses | | Celtic and Norse: Water, Chaos and Water, Air and Water | Rivers and waves that nobody tames | fast, ride through everybody, but bite weakly |
| Water Spirits | Life and Water, Order and Water | Medieval European: Water, Chaos and Water, Air and Water | The soul of a spring, a river or the sea | hurt little, but throw people back or off their feet |

- Goblins and Wolf Riders are outsiders and no creatures of a circle. They stay at home with Chaos, and come with the
  barracks and the stables. Both also join Life and Chaos, the wilderness. Goblins join Chaos and Earth, because they
  live in caves, and Wolf Riders join Chaos and Air. The other blends of Chaos have none.

**Open**: the legendary creature that each faction will have at its Great Temple, and what else the temple will do.
Nothing stands in for either, see [Settlements](settlements.md).

## Spells

**Provisional**

- Every faith has six spells, as many as the others from each library. Faiths differ in what their spells do. How
  [casters](battles.md#spells) use them is the same for all.
- One spell needs no library at all. Each library of the mages' guild teaches more to
  [the casters who come from its town](settlements.md#who-learns-in-a-library), wherever they are: two, two more, and the
  last one.
- A spell names every faith that knows it. Nobody knows one just because it belongs to an element of their faith.
- A pure faith has six spells of its own element. A blend takes three from each of its two, chosen for what both of them
  mean together, so no two faiths know the same six.
- What a faith knows is worth about as much as what the others know, see [Balance](balance.md#spells).

**Open**: the spells of each faith, their names and what they do. Until the designer has decided them, these stand in.
All names are working titles, and all numbers are in `content/base/spells.json`.

| Element | Library | Spell | What it does |
|---|---|---|---|
| **Life** heals, shelters, and holds enemies in roots | none | Soothe | heals, and gives a little armour |
| | library | Roots | an enemy hardly moves and has less armour |
| | library | Shelter | armour for everyone nearby |
| | larger | Thorns | a little damage to all enemies nearby, and they are slow |
| | larger | Vigour | heals, and gives more damage |
| | great | Renewal | heals everyone nearby, and gives them much armour for a short time |
| **Death** withers and frightens | none | Wither | damage, and the enemy hits less hard |
| | library | Fear | an enemy hits far less hard and has less armour |
| | library | Rot | a little damage, and far less armour for long |
| | larger | Grave Hands | damage, and the enemy is slow and weak |
| | larger | Last Stand | more damage and more armour |
| | great | Plague | a little damage to all enemies nearby, who are weaker in every way |
| **Order** protects and judges | none | Smite | damage |
| | library | Mend | heals |
| | library | Shield | much armour |
| | larger | Bind | an enemy is slow and weak |
| | larger | Rally | more damage and a little speed for everyone nearby |
| | great | Judgement | damage to all enemies nearby |
| **Chaos** rages and breaks | none | Wild Bolt | damage |
| | library | Frenzy | far more damage, but less armour |
| | library | Rust | an enemy has far less armour |
| | larger | Panic | all enemies nearby are slower and weak |
| | larger | Rush | much speed and more damage for everyone nearby |
| | great | Ruin | damage to all enemies nearby |
| **Air** is fast and reaches far | none | Sky Bolt | heavy damage at once, from very far, for more mana than others of its kind |
| | library | Swift Wind | much speed and more damage |
| | library | Gust | all enemies nearby are much weaker for a moment |
| | larger | Fair Wind | speed and a little armour for everyone in a very wide circle |
| | larger | Squall | a little damage to all enemies nearby, who are slow and weak for a moment |
| | great | Storm | damage in a very wide circle, from very far |
| **Earth** is slow, hard and heavy | none | Boulder | damage, and the enemy is dazed for a moment. Only from not so far, and slow to cast |
| | library | Harden | very much armour for long, but slow |
| | library | Mud | all enemies nearby are very slow and have less armour |
| | larger | Stand Firm | much armour for everyone nearby, who are slower |
| | larger | Tremor | a little damage to all enemies nearby, who are weaker for a moment |
| | great | Quake | damage in a very wide circle, and less armour. Very slow to cast |
| **Fire** hurts most, and drives its own on | none | Flame | the most damage of its kind for its mana, only from close by |
| | library | Kindle | far more damage for a short time |
| | library | Fire Burst | damage to all enemies close together |
| | larger | White Heat | very much damage to one squad |
| | larger | Blaze | much more damage for everyone nearby, for a short time |
| | great | Fire Rain | the most damage of all to enemies close together, for the most mana |
| **Water** heals, slows and chills | none | Frost | damage, and the enemy is slow |
| | library | Fresh Water | heals, and gives speed |
| | library | Chill | all enemies nearby are slow and weaker |
| | larger | Spring Rain | heals everyone nearby |
| | larger | Freeze | all enemies close together can do hardly anything for a moment |
| | great | Flood | damage in a wide circle, and all there are very slow |

These are the blends:

| Faith | None | Library | Larger library | Great library | What it is about |
|---|---|---|---|---|---|
| Life and Death | Wither | Roots, Rot | Vigour, Last Stand | Renewal | the balance of both: what withers feeds what grows |
| Life and Order | Soothe | Shelter, Mend | Vigour, Rally | Judgement | the healers of a gentle law, who judge last |
| Life and Chaos | Wild Bolt | Roots, Frenzy | Thorns, Rush | Renewal | the wild that nobody tames, where all grows over |
| Life and Air | Soothe | Shelter, Swift Wind | Vigour, Fair Wind | Storm | the breath of life and the winds of spring |
| Life and Earth | Boulder | Roots, Harden | Thorns, Stand Firm | Renewal | the fertile land, slow and patient |
| Life and Fire | Flame | Shelter, Kindle | Vigour, Blaze | Renewal | the holy sun, which warms its own and burns the others |
| Life and Water | Soothe | Roots, Fresh Water | Vigour, Spring Rain | Flood | the river that all life drinks from |
| Death and Order | Wither | Fear, Shield | Last Stand, Bind | Judgement | honours the dead and guards their rest, and leaves necromancy alone |
| Death and Chaos | Wild Bolt | Rot, Frenzy | Grave Hands, Panic | Plague | violates the dead, and lets them rise against the living |
| Death and Air | Sky Bolt | Fear, Gust | Grave Hands, Squall | Plague | the sick wind that carries fear and plague |
| Death and Earth | Wither | Rot, Mud | Grave Hands, Tremor | Quake | the grave, which takes everybody back |
| Death and Fire | Flame | Fear, Fire Burst | Last Stand, White Heat | Plague | the pyre, and those who fear no death |
| Death and Water | Frost | Rot, Chill | Grave Hands, Freeze | Plague | the drowned, and the cold of the deep |
| Order and Chaos | Smite | Shield, Rust | Rally, Panic | Ruin | raises its own and breaks the others, by the same measure |
| Order and Air | Sky Bolt | Shield, Swift Wind | Rally, Fair Wind | Judgement | justice from the sky, fast and far |
| Order and Earth | Smite | Shield, Mud | Bind, Stand Firm | Quake | the fortress, and a law carved in stone |
| Order and Fire | Flame | Mend, Kindle | Rally, White Heat | Judgement | zeal, and the fire that cleans |
| Order and Water | Smite | Shield, Chill | Bind, Freeze | Flood | the calm that ends every fight |
| Chaos and Air | Wild Bolt | Frenzy, Gust | Rush, Squall | Storm | the tempest |
| Chaos and Earth | Boulder | Rust, Mud | Panic, Tremor | Ruin | the landslide, which breaks what stands |
| Chaos and Fire | Wild Bolt | Frenzy, Fire Burst | Panic, Blaze | Fire Rain | the natural home of demons: terror and flames |
| Chaos and Water | Wild Bolt | Rust, Chill | Rush, Freeze | Flood | the raging sea, with salt that eats iron |
| Air and Earth | Boulder | Gust, Harden | Fair Wind, Tremor | Storm | the high mountains, where both meet |
| Air and Fire | Sky Bolt | Swift Wind, Fire Burst | White Heat, Blaze | Storm | the wildfire, which lightning starts and the wind drives on |
| Air and Water | Frost | Gust, Fresh Water | Squall, Spring Rain | Storm | the weather: rain, squalls and storm |
| Earth and Fire | Boulder | Harden, Kindle | Tremor, White Heat | Fire Rain | the forge, and the mountain that spits fire |
| Earth and Water | Boulder | Mud, Fresh Water | Stand Firm, Spring Rain | Flood | the marsh and the river, which wear everybody down |
| Fire and Water | Flame | Fire Burst, Chill | Blaze, Freeze | Flood | burns and freezes by turns |

## In the prototype

- Order and Chaos are ready-made: pure faiths, medieval European and Norse, with humans only. Both learn at full speed.
  Order carries shields, and Chaos fights with both hands.
- One window before a game asks for everything: who you are, who each of your rivals is, how many there are in a random
  world, and how hard it shall be. Every faction has seven lists: Faith 1, Faith 2, primary, secondary and tertiary
  race, culture, and whether its infantry fights with [shields or both hands](equipment.md). For a rival each of them
  can say "Any", which is different in every game. The lists for the rivals open with a button, and until then one line
  says whom you meet.
- The open list of cultures says of each what it is good at, in the words that a player reads later about their own
  people: "Norse infantry do 10% more damage."
- On a map the same window begins with the factions of the map. Others can take their places, for you and for rivals,
  except where the map keeps a start for its own people.
- Every faith has its [spells](#spells), and every faith and every culture its [creatures](#creatures). All of them stand
  in for those of the designer.
- The same window shows your lord and your first army in front of a castle of your culture, the creatures that can join
  you, and your spells. Each of them says what it does while the mouse points at it.
- During a game a click on the name of your people in the top line opens the same page, and a button at a place of a rival
  shows it for that rival. The first army there is the one that everybody of these people starts with, not the one that
  they have now.
- Any other faction is named after its faith and wears the colour of it. Each faith has a colour of its own and a line
  that says what it is about, both stand-ins. If that name or that colour is taken, the faction gets the culture or the
  race before its name, and another colour. The window before a game shows that already.
- Everyone starts with a champion and four squads, at the same total price.
- Nobody meets their own people: the same faith, culture and races cannot be in a game twice.
