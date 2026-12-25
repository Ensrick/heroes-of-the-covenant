# Equipment

What the squads of the nine [troop types](factions.md#troops) carry, how it gets better, and what the temple adds to it.
The choice between a shield and both hands is built, and everybody can see it. Better weapons come from
[smiths](#smiths), [lie in lairs](#sets-from-lairs) and are [sold by merchants](#sets-from-merchants), and a
[temple](#consecration) consecrates them. How weapons and armour look is left to the art of the finished game, and until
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

- **Craftsmanship** makes weapons better. First the squad chooses between a shield and both hands, then one family that
  its race may use is drawn for it. The look of its weapons may change, but its role, its throwing and what the temple
  gave it stay. Armour gets better the same way and protects more.
- **Loot** can hold a set for a whole squad, now and then an enchanted one, even in an early lair. A set that the race
  of a squad cannot use becomes the nearest one that it can, as well made and as enchanted as before. A set of swords
  and shields becomes one of axes and shields for a race without swords.
- Only squads of people take better weapons and gear, whatever their race: humans, elves, dwarves, orcs, goblins,
  minotaurs, centaurs, satyrs and others like them. Creatures do not.
- Merchants sell such sets too, only a few at a time.
- Recruits of another people, such as those of a captured town, keep their culture and take the faith of the faction
  that they serve.
- **Consecration** in the temple district adds magic, apart from craftsmanship. A plain weapon does no damage of a
  faith. The bonus counts once for each of the two elements of the faith: a set with +2 gives +2 of each element, or +4
  of an element that the faith has twice. Damage of an element meets the usual protection and the resistance against
  that element. Consecrated armour gives [resistances](battles.md#resistance). The game shows whole numbers and counts
  more exactly. A pack can have a [race](factions.md#race) that carries its faith in it, so that plain weapons in its
  hands do damage of it. In the open set none does.

**Provisional**

- Every family that a squad may use has the same chance to be drawn. Mace and hammer count as one family, blunt
  weapons. A race with only one family gets other looks of it.

**Open**

- All numbers.
- If a squad should wait between two upgrades. It does not now, and what limits them is the place, the rest of the march
  and the gold.
- If a squad whose weapons are better made than a set of loot can take over the enchantment alone. It does so now, see
  [Consecration](#consecration).
- If both throws and blows get the bonus of consecration, and what armour does against its magic. Now blows, throws and
  shots all get it, and armour helps against it as it does against the rest of the blow.

### Smiths

**Provisional**

- Weapons and armour are plain, or +1, +2 or +3 for a whole squad: well made, finely made and masterly made. Each step
  gives 5% more damage and 5 more armour. So heavy infantry still has more armour than anybody else with the same step.
- Smiths work in the [smithing district](settlements.md#districts). A smithy makes +1, with weaponsmiths it
  is +2, and with armourers +3. Only what stands at the very place counts. So one town with a good smithing district is
  worth going back to, and it is worth taking.
- They equip the army of their owner that stands there. A squad gets the best that the place can make in one visit, and
  wears it at once. For that it needs something left of its march, and it stays for the rest of the turn. An army that
  has just come from far away has to wait for the next turn.
- Each step costs a tenth of what the squad is worth: the price of its troops, and 10% more for every level above the
  first. In new squads the same gold adds about twice as much to the [strength](balance.md#better-weapons) of an army. But
  those need a follower and goods every turn. So better weapons are for whoever has gold and nobody to recruit:

| For one step at level 1 | Gold |
|---|---|
| Archer | 9 |
| Light infantry | 11 |
| Skirmisher | 15 |
| Mounted archer | 16 |
| Armoured archer | 17 |
| Light cavalry | 21 |
| Ranger | 22 |
| Heavy infantry | 31 |
| Heavy cavalry | 40 |

- Infantry can go on fighting as it does, or change to shields or to both hands. After that its weapon is drawn by lot,
  from the families that its race and its type can use. Whoever only wants to change that pays for one step. Apart
  from a set out of a lair or of a merchant, nothing else changes how a squad fights.
- The draw depends on the squad and on the turn, so loading a saved game changes nothing. All weapons are equally good.
- What the smiths make stays with the squad until it falls. Nothing breaks, wears out or has to be put on.
- Whoever has a new set to put on at the end of the turn that is as good as what the smiths make gets nothing from them.
  If what they make is better than such a set, somebody else in the army takes it.
- Champions, creatures and the dead get nothing.
- A place with a [temple](#consecration) as well can have both of them work for the same squad on the same day.
- One window equips the whole army with one click: whoever comes first in the army gets something first, for as long as
  the gold lasts. It shows what everybody gets and for how much. A squad that gets nothing says why. The list at the
  left leads to it when an army stands at a place where smiths could make something for it that the player can pay.
- The end of a turn never asks about it, because nobody has to do it.
- The numbers are `stepPrice` under `equipment` in `content/base/rules.json`, and `craft` in
  `content/base/buildings.json`.

### Consecration

**Provisional**

- A temple consecrates weapons and armour up to +1, +2 or +3. How well they are made does not matter: plain ones can be
  consecrated as well, and whatever the smiths change later, the consecration stays.
- That happens in the [temple district](settlements.md#districts). A town temple makes +1, with shrines it is +2, and with
  magic workshops +3. As with [smiths](#smiths), only what stands at the very place counts, it works for the army that
  stands there, the squad needs something left of its march, and it stays for the rest of the turn. Whoever stays for the
  smiths has time for the temple on the same day, and the other way round.
- With each step, blows, throws and shots do 2% more damage of each element of the faith, so 4% of an element that the
  faith has twice. That is a share of the damage that they do anyway. The [armour](battles.md#blows-and-shots) of
  whoever is hit lowers it like the rest of the blow, and then their [resistance](battles.md#resistance) to that element
  takes its share, or adds to it. So weapons of Order do 4% more to people who do not care, and 4.8% to those of Chaos.
- The horses of a charge gain nothing. A spear that stops a charge does.
- A critical hit multiplies all of its damage, the part of the consecration as well.
- What a [race](factions.md#race) of a pack does of an element by nature is the same thing, and both add up. The card of a
  squad has a line for each of them.
- Each step spares the squad 5% of all harm from spells, whatever their element. That adds up with what its faith gives
  it, and in a pack its race, and 80% is still the most.
- The elements are those of the faith that a squad fights for, whoever has consecrated its things. So a set from
  anywhere becomes one of the own faith.
- Each step costs 3% of what the squad is worth. That is less than a third of what smiths ask, because it is also
  [worth less than a third](balance.md#consecrated-weapons). So for the same gold both do about as much:

| For one step at level 1 | Gold |
|---|---|
| Archer, light infantry | 3 |
| Skirmisher, mounted archer, armoured archer | 5 |
| Light cavalry | 6 |
| Ranger | 7 |
| Heavy infantry | 9 |
| Heavy cavalry | 12 |

- Of all sets out of lairs and from merchants, one in four is also consecrated, as many steps as it is well made. This
  is the last that chance decides about a set, so nothing else about them has changed.
- Of a set and of what a squad has already, the better counts, for craft and for consecration alike. Whoever is armed
  better than a set takes over the consecration alone and keeps its own weapons.
- The window of the smiths is that of the temple, too: one card for each squad says what both of them do for it, and one
  click has everybody equipped and consecrated. Whoever wants to spend less can ask only one of them. If the gold is not
  enough for both together, the window begins with one alone.
- Everybody sees it, like the work of the smiths: a second number on the card of a squad, below that of the craft. The
  edges of its weapons take the colour of the first element of its faith. That is a stand-in.
- Champions, creatures and the dead get nothing, as from smiths. Troops who belong to nobody have no faith, so nothing
  consecrated would work for them.
- The numbers are `blessing` under `equipment` in `content/base/rules.json`, and `blessing` in
  `content/base/buildings.json`.

### Sets from lairs

**Provisional**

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
- They put the set on when the turn ends, and it stays with them until they fall. What they wore before is gone, and no
  part of an army has to be managed. If nobody would be better off with a set, nobody hears of it.
- If a squad falls before it has put on its new set, somebody else in the army takes it. The same happens when it finds
  an even better one first.
- Infantry gets the weapons of the set, or the nearest ones that its race and its type can use, and the shields or the
  great weapons that belong to them. Everybody else with a set keeps the look of what they had.
- Goblins, bandits, outlaw archers and wolf riders are people and take sets like the nine types. Champions do not, and
  neither do creatures or the dead.
- One set in four is also [consecrated](#consecration).
- Everybody who sees an army sees what its squads wear: "+2" on their cards, gilt edges on weapons and shields from +2
  on, and with +3 a gilt helmet as well. Only its owner knows of a set that nobody has put on yet.
- The [strength](balance.md#strength) of an army counts what it wears. The experience that others get for beating it does
  not.
- The numbers are `step`, `best` and `sets` under `equipment` in `content/base/rules.json`.

### Sets from merchants

**Provisional**

- A [merchant](settlements.md#travellers) has two sets for a whole squad with them: one with shields and one with great
  weapons, so that one of them always fits how a faction fights. They have them on the road as well. When a stay ends,
  what nobody has bought is gone, and they set out with two others.
- Those who set out before turn 12 have +1, before turn 24 +2, and from then on +3. So for the first towns a merchant is
  a way to better weapons without a smithy, and later one to better weapons than most smiths make.
- A set costs 25 gold for every step: 25, 50 or 75. For heavy cavalry and heavy infantry that is less than smiths would
  ask, for rangers and light cavalry it is about the same, and for everybody else it is dearer. One set in four is also
  [consecrated](#consecration), and costs 5 gold more for every step: 30, 60 or 90.
- Only an army that stands at the place, or with the merchant on the road, can buy one, because somebody has to take it
  along. The window says who that is before anybody pays: whoever gains the most, as with a [set out of a
  lair](#sets-from-lairs). It also names the weapons that infantry would get, because riders and archers keep the kind
  that they have. Once bought, it is such a set. They put it on when the turn ends, and until then the player can give
  it to others. Nobody has to stay for it.
- Without an army there, or when nobody in it would be better off, the window says so and nobody can buy.
- Only the owner of the place knows what a merchant sells, and on the road whoever stands with them.
- The numbers are `sets`, `setPrice`, `blessingPrice` and `setTurns` under `travellers` in `content/base/rules.json`.
