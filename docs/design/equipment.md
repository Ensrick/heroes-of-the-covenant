# Equipment

What the squads of the nine [troop types](factions.md#troops) carry, how it gets better, and what the Enchanter adds to
it. The choice between a shield and both hands is built, and everybody can see it. Better weapons come from
[workshops](#workshops), [lie in lairs](#sets-from-lairs) and are [sold by merchants](#sets-from-merchants), and an
[Enchanter](#enchanting) enchants them. How weapons and armour look is left to the art of the finished game, and until
then the game draws them itself.

## Shields or both hands

**Decided**

- A kit for defence adds a shield: better defence and a little less damage. A kit for attack uses both hands for more
  damage. The same trade holds for light troops, skirmishers and heavy troops alike.

**Provisional**

- Whoever puts a faction together chooses how its infantry fights: with shields or with both hands. It is a choice of
  its own and follows from nothing else, and it never changes during a campaign.
- A shield gives 20 more armour, and blows do 15% less damage. Throws stay as they are. That holds for light infantry,
  skirmishers and heavy infantry, of every race. Riders and archers keep what they have.

| At level 1 | Both hands: blow and armour | Shield: blow and armour |
|---|---|---|
| Light infantry | 66 and 5 | 56 and 25 |
| Skirmishers, whose throws do 190 either way | 111 and 15 | 94 and 35 |
| Heavy infantry | 273 and 60 | 232 and 80 |

- Prices are the same, because both are worth about the same, see [Balance](balance.md#shields-and-both-hands).
  Shields are better under arrows, against a charge and for holding a place. Both hands are better against casters,
  because armour does not help against spells, and when an enemy has to fall fast.
- Order has shields, and Chaos fights with both hands. Rivals who are left to luck get either with the same chance.
  People who belong to nobody carry shields.
- The numbers in the unit files are those of both hands. What a shield changes stands under `equipment` in
  `content/base/rules.json`.

## Who carries what

**Decided**

- All figures of a squad start with the same kit. The race, the faction and the culture of the squad fix it. The
  culture gives the weapons their shapes, and the faction decides between a kit for defence and one for attack.
- The race of a squad decides which families of weapons it can use: what it starts with, what is made for it and what
  it takes from loot, also in an army of several races. Each race has its families for melee, for shooting and for
  throwing. Which ones belongs to the content of a game.
- The family of a weapon mostly changes its look. Races make troops better and give them abilities, weapons alone do
  not. After every upgrade it still shows which role a squad has.
- Roles limit weapons too:
  - Light infantry starts with a spear where its race may use one, and with another weapon of its race where not.
  - Skirmishers carry a few weapons to throw, a weapon at their side with a shield, or a great weapon instead. They
    never fight with a spear.
  - Heavy infantry fights with one hand and a shield, or with a great weapon. It has the most armour of its faction.
  - Great weapons belong to the same families as the others.

**Provisional**

- These are the families of the open set, stand-ins until a game brings its own:

| Race | Hand to hand | Shoots with | Throws |
|---|---|---|---|
| Human | swords, spears, axes, blunt weapons (maces and hammers) | bows | javelins |
| Elf | swords, spears | bows | javelins |
| Dwarf | axes, blunt weapons (hammers and maces) | crossbows | throwing axes |

- A squad starts with the weapon of its type if its race can use that. Otherwise it takes the first one of its race that
  its type may use. So light infantry has spears, and skirmishers and heavy infantry have swords, but all three of the
  dwarves have axes. The same goes for riders and archers with swords. Daggers and lances belong to no family, and every
  race has them.
- A family changes nothing but the look and the name. Dwarven light infantry stops a charge with its axes too, because
  that belongs to the type, and crossbows shoot as the bows of the same race would.
- Shields have the shape of the culture: medieval Europeans have pointed ones, Norse round ones, and Celts long ovals.
  There are six more shapes for packs, and a culture can also have caps, helmets and clothes of its own, see [Make a
  content pack](../procedures/make-a-pack.md#what-the-people-of-a-culture-wear). The colour of the side stays the largest
  patch on everybody.
  Later the culture can shape the weapons as well.
- Lords and heroes with a sword, an axe or a spear carry what their infantry carries: a shield, or a great weapon. That
  can only be seen, and they are as strong as before.
- Whoever throws and fights with both hands has the great weapon on the back until the last javelin is gone.
- A pack can bring pictures for shields, for both hands and for each weapon, see
  [Make a pack](../procedures/make-a-pack.md#pictures-for-a-unit).
- The game draws weapons and shields larger than in life, and turns the broad side of every blade to whoever looks on. So
  one tells people with shields from those with both hands in a crowd as well. Great weapons rise above the heads.

## Better weapons

**Decided.** All of this is built, except that recruits of another people keep their culture: a squad does not remember
its people yet.

- **Craftsmanship** makes weapons better, and armour, bows and arrows, each in a [workshop](#workshops) of its own. For
  better weapons the squad first chooses between a shield and both hands, then one family that
  its race may use is drawn for it. The look of its weapons may change, but its role, its throwing and what the
  Enchanter gave it stay.
- **Loot** can hold a set for a whole squad, now and then an enchanted one, even in an early lair. A set that the race
  of a squad cannot use becomes the nearest one that it can, as well made and as enchanted as before. A set of swords
  and shields becomes one of axes and shields for a race without swords.
- Only squads of people take better weapons and gear, whatever their race: humans, elves, dwarves, orcs, goblins,
  minotaurs, centaurs, satyrs and others like them. Creatures do not, as a rule. A pack can make an exception for one of
  them with [`arms`](../procedures/make-a-pack.md#better-weapons-and-armour).
- Merchants sell such sets too, only a few at a time.
- Recruits of another people, such as those of a captured town, keep their culture and take the faith of the faction
  that they serve.
- **Enchanting** adds magic, apart from craftsmanship. One [Enchanter](#enchanting) in the guild of the mages does it
  for all four kinds: weapons, armour, bows and arrows. A plain weapon does no damage of a faith. The bonus counts once
  for each of the two elements of the faith: a set with +2 gives +2 of each element, or +4 of an element that the faith
  has twice. Damage of an element meets the usual protection and the resistance against that element. Enchanted armour
  gives [resistances](battles.md#resistance). The game shows whole numbers and counts more exactly. A pack can have a
  [race](factions.md#race) that carries its faith in it, so that plain weapons in its hands do damage of it. In the open
  set none does.

**Provisional**

- Every family that a squad may use has the same chance to be drawn. Mace and hammer count as one family, blunt
  weapons. A race with only one family gets other looks of it.

**Open**

- All numbers.
- If a squad should wait between two upgrades. It does not now, and what limits them is the place, the rest of the march
  and the gold.
- If a squad whose weapons are better made than a set of loot can take over the enchantment alone. It does so now, see
  [Enchanting](#enchanting).
- What armour does against the magic in a weapon. Now it helps against it as it does against the rest of the blow.

### Workshops

**Decided**

- Four workshops make things better for whole squads, and each makes only one kind:
  - The Armourer makes better armour for every kind of troops.
  - The Weaponsmith makes better weapons to fight with hand to hand, also those that archers carry at their side.
  - The Bowyer gives whoever shoots a better aim and more range.
  - The Fletcher gives them more arrows, which hit harder.
- Bowyer and Fletcher cost less than the other two, because they help fewer troops.
- Each has three steps. The first needs the second [rank of its guildhall](settlements.md#guilds), the second extends the
  first, and the third needs the third rank as well. None of them ever needs a building of an industry.

**Provisional**

- Everything that a squad carries is plain, or +1, +2 or +3: well made, finely made and masterly made. It has a number
  for its weapons, one for its armour, and one each for its bows and for its arrows if it shoots or throws. Crossbows,
  javelins and throwing axes count like bows and arrows. Whoever throws
  [an element](battles.md#shots-of-an-element-and-shots-that-burst) has neither of the two, because no fletcher makes hot
  water. That is a stand-in.
- The first step of a workshop makes +1, the second +2 and the third +3:

| Workshop | Every step gives | For one step a squad pays |
|---|---|---|
| Weaponsmith | 15% more damage of blows | 3% of what it is worth |
| Armourer | 10 more armour, up to 100 | 2% |
| Bowyer | 8 more of 100 shots hit, and 10% more range | 1.5% |
| Fletcher | 15% more damage of shots, and 25% more of them | 1.5% |

- A better weapon does nothing for a charge, because the weight of the horses does that.
- While their place is [damaged](world.md#deeds-of-rogues), workshops equip nobody and the Enchanter enchants nothing
  there. The button is locked and says so, and nobody is told to build others because of it.
- Workshops belong to the guilds of [warriors and thieves](settlements.md#guilds), not to an industry, and use up some
  armaments every turn. Only what stands at the very place counts. So one town with good workshops is worth going back to,
  and it is worth taking.
- They equip the army of their owner that stands there. A squad gets the best of everything that the place makes in one
  visit, and wears it at once. For that it needs something left of its march, and it stays for the rest of the turn. An
  army that has just come from far away has to wait for the next turn. All workshops together take no longer than one.
- What a squad is worth is the price of its troops, and 10% more for every level above the first. Every step costs at
  least 1 gold:

| For one step at level 1 | Weapons | Armour | Bows | Arrows |
|---|---|---|---|---|
| Archer | 3 | 2 | 1 | 1 |
| Light infantry | 3 | 2 | | |
| Skirmisher | 5 | 3 | 2 | 2 |
| Mounted archer | 5 | 3 | 2 | 2 |
| Armoured archer | 5 | 3 | 3 | 3 |
| Light cavalry | 7 | 4 | | |
| Ranger | 7 | 4 | 3 | 3 |
| Heavy infantry | 9 | 6 | | |
| Heavy cavalry | 12 | 8 | | |

- So the workshop itself is the dear part of it, and pays for whoever has many squads that can use it. How much better a
  squad gets is told under [Balance](balance.md#better-weapons).
- Nobody pays for what would not help. Bows and arrows are only for those who shoot, and who has 100 armour with what they
  carry already gets no more of it. Heavy infantry with shields is there with two steps.
- Infantry can go on fighting as it does, or change to shields or to both hands, where there is a Weaponsmith. After that,
  and whenever its weapons get better, its weapon is drawn by lot, from the families that its race and its type can use.
  Whoever only wants to change that pays for one step of weapons. Armour, bows and arrows change nothing about the weapon.
  Apart from a set out of a lair or of a merchant, nothing else changes how a squad fights.
- The draw depends on the squad and on the turn, so loading a saved game changes nothing. All families are equally good.
- What the workshops make stays with the squad until it falls. Nothing breaks, wears out or has to be put on.
- Whoever has a new set to put on at the end of the turn gets nothing from the workshops that is only as good. If what
  they make is better than such a set, somebody else in the army takes it.
- Champions, creatures and the dead get nothing.
- A place with an [Enchanter](#enchanting) as well can have all of them work for the same squad on the same day.
- One window equips the whole army with one click: whoever comes first in the army gets something first, for as long as
  the gold lasts. It shows what everybody gets and for how much. A squad that gets nothing says why. The list at the
  left leads to it when an army stands at a place where a workshop could make something for it that the player can pay.
- Whoever does not want to pay for all of it leaves out some of those who work there. The window has a button for each
  workshop that could do something for somebody, and for the Enchanter. All of them work at first. If the gold is not
  enough for anybody that way, the window begins with the first of them alone who would do something for it.
- A town without a workshop says nothing about the things that nobody makes there. What could be built for them stands on
  the cards of its buildings, and the list at the left names the one that would help the army the most.
- The end of a turn never asks about it, because nobody has to do it.
- In games from before the workshops, smiths of the smithing district did all of this at once. Whoever has them gets a
  Weaponsmith and an Armourer of the same step for nothing, with the halls that they need, and is told so once. Those of a
  village move to the largest town of the same player. The smithing district only makes armaments now.
- The numbers are `steps` under `equipment` in `content/base/rules.json`, and `crafts` in `content/base/buildings.json`.

### Enchanting

**Decided**

- There is one Enchanter, and it belongs to the guild of the mages. It works on all four kinds of things. How well
  something is made and how much magic is in it are two different things, and neither changes the other.
- The first step needs the second [rank](settlements.md#guilds) of the mages' guild, the second rank of the guild that
  makes that kind of things, and both workshops: the Enchanter and the one for that kind. How far it goes from there
  depends on the workshop for that kind.
- No building of a guild ever needs a building of an industry.
- What it costs, what it uses up every turn and how long it takes stay part of it, as with the other workshops.
- Merchants and lairs go on having enchanted sets.

**Provisional**

- The Enchanter has three steps. In a town it enchants each kind of things as often as it has steps itself, but never
  more often than the workshop for that kind has there: with Enchanter II, Weaponsmith III and Armourer it is weapons
  +2, armour +1, and no bows or arrows at all. It does not matter how well the things of the squad itself are made. So
  plain ones can be enchanted as well, and whatever the workshops change later, the magic stays.
- The buildings stand in the [guild of the mages](settlements.md#guilds). Enchanter II extends the first and asks for
  nothing else, and Enchanter III asks for the third rank of that guild as well.
- As with [workshops](#workshops), only what stands at the very place counts, it works for the army that stands there, the
  squad needs something left of its march, and it stays for the rest of the turn. Whoever stays for the workshops has
  time for the Enchanter on the same day, and the other way round.
- What a step gives, and to what, depends on the kind:

| Enchanted | With every step | For one step a squad pays |
|---|---|---|
| Weapons | blows do 6% more damage of each element of the faith | 1% of what it is worth |
| Armour | 15% less harm from all spells | 1% |
| Bows | shots and throws do 3% more damage of each element | 0.5% |
| Arrows | shots and throws do 3% more damage of each element | 0.5% |

- So whoever has everything enchanted once does 6% more damage of each element with blows, throws and shots alike, and 12%
  of an element that the faith has twice. That is a share of the damage that they do anyway. The
  [armour](battles.md#blows-and-shots) of whoever is hit lowers it like the rest of the blow, and then their
  [resistance](battles.md#resistance) to that element takes its share, or adds to it. So weapons of Order do 12% more to
  people who do not care, and 14.4% to those of Chaos.
- The horses of a charge gain nothing. A spear that stops a charge does.
- A critical hit multiplies all of its damage, that of the magic as well.
- What a [race](factions.md#race) of a pack does of an element by nature is the same thing, and both add up. The card of a
  squad has a line for each of them.
- What armour spares a squad adds up with what its faith gives it, and in a pack its race, and 80% is still the most.
- The elements are those of the faith that a squad fights for, whoever has enchanted its things. So a set from anywhere
  becomes one of the own faith.
- A squad only pays for what it uses. All of it is one piece of work, so its price is rounded once:

| For one step of everything at level 1 | Gold |
|---|---|
| Light infantry | 2 |
| Archer | 3 |
| Light cavalry | 4 |
| Skirmisher, mounted archer, armoured archer | 5 |
| Heavy infantry | 6 |
| Ranger | 7 |
| Heavy cavalry | 8 |

- Of all sets out of lairs and from merchants, one in four is also enchanted, everything in it as many steps as it is
  well made. This is the last that chance decides about a set, so nothing else about them has changed.
- Of a set and of what a squad has already, the better counts for each kind, for craft and for magic alike. Whoever is
  armed better than a set takes over the magic alone and keeps its own weapons.
- The window of the workshops is that of the Enchanter, too: one card for each squad says what all of them do for it, and
  one click has everybody equipped and enchanted. Its button stands beside those of the workshops, and like each of them
  it can be left out. It works on everything that the squad uses and that it can enchant there.
- Where one kind goes less far than another, the window and the card of the building say why, like "Armour only up to +1:
  the Armourer has one step".
- Everybody sees it, like the work of the workshops: a second number on the card of a squad, below that of the craft. It
  is that of whatever is enchanted most often. The edges of its weapons take the colour of the first element of its
  faith, unless only its armour is enchanted. That is a stand-in.
- Champions, creatures and the dead get nothing, as from workshops. Troops who belong to nobody have no faith, so no magic
  would work for them.
- In games from before the Enchanter, temples consecrated weapons and armour. Whoever has such a temple gets the Enchanter
  of the same step for nothing, with the ranks of the mages' guild and the workshop that it needs, and is told so once.
  All squads keep what they have, and each step of it does three times as much as it did then. Temples have nothing to do
  with weapons any more. [Why it is three times as much](balance.md#enchanted-weapons-and-armour) was measured.
- The numbers are `blessing` under `equipment` in `content/base/rules.json`, and `enchants` in
  `content/base/buildings.json`.

**Open**

- If the third step should need the third rank of all three guilds.

### Sets from lairs

**Provisional**

- A set of +2 is +2 of everything that its squad carries: weapons, armour, and bows and arrows if it shoots.
- Whoever beats the creatures of a lair can find such a set. The more dangerous the lair, the better it is:

| Tier of the lair | How often there is a set | How good it is |
|---|---|---|
| 1 | in one of three | +1 |
| 2 | in one of three | +1 or +2 |
| 3 | in one of two | +2 |
| 4 | always | +3 |

- None lies where there is an artifact or a [captive](world.md#captives). Nobody knows of it before, neither the player
  nor the computer. What it is depends on the lair and on the creatures that moved in, so waiting or loading a saved
  game changes nothing.
- One squad of the army that has won takes the set, by itself: whoever gains the most by it. Those who would have to
  change between a shield and both hands for it come last, because their faction has chosen how they fight. The player
  can give the set to another squad of the same army with one click, in the window after the battle or later from the
  list at the left. If two squads have found something in the same turn, they swap.
- They put the set on when the turn ends, and it stays with them until they fall. Of what they wore before they keep what
  was better: with weapons +3 and plain armour, a set of +2 only changes their armour. The rest is gone, and no part of an
  army has to be managed. If nobody would be better off with a set, nobody hears of it.
- If a squad falls before it has put on its new set, somebody else in the army takes it. The same happens when it finds
  an even better one first.
- Infantry gets the weapons of the set, or the nearest ones that its race and its type can use, and the shields or the
  great weapons that belong to them. Everybody else with a set keeps the look of what they had.
- Goblins, bandits, outlaw archers and wolf riders are people and take sets like the nine types. Champions do not, and
  neither do creatures or the dead.
- One set in four is also [enchanted](#enchanting).
- Everybody who sees an army sees what its squads wear: "+2" on their cards, gilt edges on weapons and shields from +2
  on, and with +3 a gilt helmet as well. Only its owner knows of a set that nobody has put on yet.
- A pack can bring [other pictures](../procedures/make-a-pack.md#pictures-for-a-unit) for a squad with better armour.
- The [strength](balance.md#strength) of an army counts what it wears. The experience that others get for beating it does
  not.
- The numbers are `steps`, `best` and `sets` under `equipment` in `content/base/rules.json`.

### Sets from merchants

**Provisional**

- A [merchant](settlements.md#travellers) has two sets for a whole squad with them: one with shields and one with great
  weapons, so that one of them always fits how a faction fights. They have them on the road as well. When a stay ends,
  what nobody has bought is gone, and they set out with two others.
- Those who set out before turn 12 have +1, before turn 24 +2, and from then on +3. So for the first towns a merchant is
  a way to better weapons without a workshop, and later one to better things than most workshops make.
- A set costs 25 gold for every step: 25, 50 or 75. That is more than workshops ask of anybody, but nobody has to build
  them first, and the army does not have to stay. One set in four is also [enchanted](#enchanting), and costs 10 gold
  more for every step: 35, 70 or 105. Magic adds a good third as much to the
  [strength](balance.md#enchanted-weapons-and-armour) as such a step.
- Only an army that stands at the place, or with the merchant on the road, can buy one, because somebody has to take it
  along. The window says who that is before anybody pays: whoever gains the most, as with a [set out of a
  lair](#sets-from-lairs). It also names the weapons that infantry would get, because riders and archers keep the kind
  that they have. Once bought, it is such a set. They put it on when the turn ends, and until then the player can give
  it to others. Nobody has to stay for it.
- Without an army there, or when nobody in it would be better off, the window says so and nobody can buy.
- Only the owner of the place knows what a merchant sells, and on the road whoever stands with them.
- The numbers are `sets`, `setPrice`, `blessingPrice` and `setTurns` under `travellers` in `content/base/rules.json`.
