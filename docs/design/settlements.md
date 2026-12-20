# Settlements, followers and travellers

Towns stand in the world already. What they, temples and villages pay and do is told under
[World](world.md#towns-temples-villages-and-gold). Followers and travellers come next, and **nothing of them is built
yet**.

## Towns

**Decided**

- Every player has a capital, which can grow farther than any other town. Other towns can be conquered, but do not grow
  as far.
- You build in towns, and it takes time. Each town has a picture of its own, in which you build and see what stands
  there. Every [district](#districts) has its place in the picture and fills with houses once it is built. Whatever is
  bought there can be seen. Culture, faith and what the land yields change how a town looks.
- One visit gives access to all that is finished.
- Great Temples are the only such buildings outside of a town. Towns, villages, lairs and the places where raw goods
  come from are places of their own on the map.
- Villages work up the goods of their land, too.

**Provisional**

- Everyone starts in their capital. It is theirs from the beginning, with its whole garrison. Whoever loses it can go on,
  and can take it back.
- Every building can reach its third level in a capital, and its second one in a smaller town.
- In random worlds everyone finds one smaller town about as far away as the others do. Its guards are too strong for the
  first army.
- Capital and Great Temple together pay what the temple alone paid when everything was built there: crystal comes from
  the temple, drink and armaments from the capital, and each of them pays half of the gold.

**Not built yet**: the picture of each town. Until then a list shows what can be built.

**Open**

- If the game still begins with freeing a temple. Until that is decided, it does.
- If you can build and recruit from afar, as you can today, or only during a visit.
- How far smaller towns grow in the end, and what can be built in a village.
- What else a Great Temple is good for, now that the buildings have moved to the town.

## Districts

**Decided**

| District | What stands there | What it is good for |
|---|---|---|
| Temple | the temple of the town, shrines, workshops for magic | crystal, and healing armies with it. It is neither the Great Temple nor the mages' guild |
| Smithing | smiths who make weapons and armour | armaments |
| Architects | sawmill, carpenters, stonemasons and their guild | wood and stone |
| Provisions | market, baker, butcher, fishmonger, granary | food |
| Brewing | brewery, winery or meadery, depending on the land | drink |
| Treasury | mint, vaults, counting houses | gold |
| Garrison | quarters of the guards | more guards |
| Castle | walls, gates and towers, which grow in the picture | troops can stand on walls and towers, and parts of them can be destroyed |
| Guilds of the warriors, thieves and mages | see [Guilds](#guilds) | heroes and troops |

- There are five tiers of development, above all in the three guilds.
- What you buy first is up to you. Something may ask for what it extends, like better horses for the stables that house
  them. Nothing asks for what it has nothing to do with.

**Open**: how a tier is reached, and which of them a smaller town can reach. How sieges work, with walls to fight on.

## Guilds

**Decided**

- Guilds unlock the troops that a town can recruit. This replaces the earlier rule that all nine types are open to
  everyone from the start.
- The warriors' guild unlocks a hero, the warrior of the faction that the town belongs to. Barracks and stables are two
  branches that do not need each other, so it is fine to begin with cavalry:

  | Bought | Asks for | Unlocks |
  |---|---|---|
  | Barracks | | light infantry |
  | Light armoury | barracks | skirmishers |
  | Heavy armoury | barracks | heavy infantry |
  | Stables | | light cavalry |
  | Coursers, which are fast horses | stables | mounted archers |
  | Destriers, which are war horses | stables | heavy cavalry |

- The thieves' guild is for rogues, with a range for archers and everyone else who shoots. The mages' guild is for mages,
  with a tower that suits the faction, a library, and magical troops. Both branch in the same way.
- Each guild can be improved twice to train its troops better. If a hero of its kind stays in the town, its troops learn
  more and start at a higher level.

**Open**: what else can be bought in the guilds of the thieves and the mages. How much training and heroes help, and up
to what level. What a place without guilds can recruit.

## Captured towns

**Decided**

- A town stays what it is, whoever rules it: its troops are those of the faction that it belonged to first.
- What they ask for depends on the elements in the faith of their ruler and in that of the town. The order does not
  matter, and an element that is there twice counts only once.

  | The elements of both faiths | Recruits and their upkeep |
  |---|---|
  | one in common, none opposed | cost as much as at home |
  | one in common, one opposed | cost more |
  | none in common, none opposed | cost even more |
  | none in common and one opposed, or both opposed | nobody joins |

- This is only about recruits. Whatever else a town has to offer can be used.

**Provisional**

- A quarter more, or half as much more. The same share goes on top of the price and of everything that the squad needs
  every turn, as long as it serves.
- Everyone who can be recruited in a town follows this rule, creatures too. Whoever has joined already never changes.
- A faith that joins opposites, like Life and Death, is still at home in a town of the same faith.
- A town belongs to the people of the closest start. So everyone finds a smaller town of their own people, and one for
  every rival that is not.
- Guards come from the people of the ruler, also where nobody else joins. So do the troops of villages and temples.
- The numbers are in `surcharges` of `content/base/rules.json`.

A few examples:

| Ruler | As at home | More | Even more | Nobody joins |
|---|---|---|---|---|
| Life | Life and Earth, Life and Order | Life and Death | Earth and Order, Chaos and Fire | Death and Earth, Death and Chaos, Death |
| Life and Fire | Life and Earth | Death and Fire, Life and Water | | Death and Water |

**Open**

- How much more they cost in the end.
- What holds for a faith that joins opposites, like Life and Death, in a town of the same faith.
- If the rule is also meant for heroes and for magical creatures.
- If there are towns whose people do not belong to any player.

## Followers

**Decided**

- Villages are places in the world around a town. Fame attracts followers there, who travel to the town on foot. They do
  not simply appear in it.
- They can be seen on their way by the same rules as everyone else.
- Followers can work in the districts of a town.

**Open**

- Who can stop them on their way, if troops can protect them, and which way they take.
- What raises and lowers fame, and how many followers it attracts. See [Economy](economy.md#fame-and-followers).

## Travellers

**Decided**

- Mercenaries roam the world. Sometimes they stay in a settlement of a player, who can hire them for that time.
- Merchants sometimes offer artifacts, or better trade.
- Patrols that belong to nobody guard their own land.
- Wild and legendary creatures roam, or keep to the land that suits them.
- All of them are spread over the world, and only so many travel at the same time. More kinds can be added later.

**Open**: how often they come, what they cost, and what they offer.
