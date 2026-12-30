# Economy

Gold is saved up. Food, drink, armaments and crystal flow every turn. What is left over is sold, and what is missing is
bought.

## Gold and goods

**Decided**

- Gold is the only thing that can be kept. It pays for recruits, buildings and everything else that is bought.
- Food, drink, armaments and crystal flow every turn. Food and drink are for the troops and everyone else in the realm.
  Armaments are weapons and armour. Crystal is for magic, spells and magical creatures.
- Ale, wine, mead and cider are the same good. Which of them people drink depends on the land or the culture.
- Every good has a balance of its own: what is made, less what is needed. Once per turn each balance turns into gold.
  Goods never make up for each other.
- Small balances trade one for one, up to 10 units left over and 5 missing. Beyond that, every further unit left over
  brings less, and every further one missing costs more. The price of what is missing climbs about twice as fast.
- The top line shows every balance, like "Drink +20", and behind the gold how it changes every turn with all of them in
  it, like "Gold 1,250 (+31)". What a balance is worth in gold stands in its explanation.
- The player only ever sees whole numbers, of goods, gold and followers alike, even where the game counts more exactly.

These points guide the balancing:

| Left over | 5 | 10 | 15 | 20 | 30 | 40 | 50 |
|---|---|---|---|---|---|---|---|
| Brings | 5 | 10 | 14 | 18 | 24 | 28 | 30 |

| Missing | 5 | 6 | 10 | 15 | 20 | 30 |
|---|---|---|---|---|---|---|
| Costs | 5 | 7 | 12 | 21 | 32 | 60 |

**Provisional**

- These brackets meet all of the points. What is left over brings a whole gold piece per unit up to 10, then 80% of one
  up to 20, 60% up to 30, 40% up to 40, 20% up to 50, and nothing after that. What is missing costs a gold piece per
  unit up to 5, and 40% more for every further five, without an end.
- Fractions are always rounded against the player.
- Gold buys food first. If it does not cover what else is missing, it is spent and nobody heals that turn, but nobody runs
  away. Only [hunger](#food-and-hunger) is worse.
- A [merchant](settlements.md#travellers) sells better trade for a while, at a place or on the road: all brackets twice
  as wide, so a whole gold piece per unit up to 20 left over and per unit up to 10 missing. Those numbers are in
  `travellers.trade`.

The numbers are in `trade` of `content/base/rules.json`.

## What makes goods

**Provisional**

| Place | Gold | Food | Drink | Armaments | Crystal |
|---|---|---|---|---|---|
| Capital | 15 | 20 | 15 | 15 | |
| Smaller town | 10 | 10 | 5 | 5 | |
| Great Temple | 15 | | | | 5 |
| Brewing village | 5 | 10 | 10 | | |
| Smithing village | 5 | 10 | | 10 | |
| Crystal village | 5 | 10 | | | 10 |

- Everything else comes from followers who [work](settlements.md#work) in the districts of a town. With the first
  building of the brewing, smithing or temple district each of them makes 2 units per turn, and 1 more with each of the
  two others. The treasury does the same for gold. In provisions it is twice as much food, because food is worth half as
  much. So a counting house pays for itself in 8 turns with 5 followers who had nothing to do before, and in 2 turns
  with 25, once the 3 turns until it stands are over. Goods take longer once there is more of them than the realm needs.
- A place makes what the table says without anybody working there. That lasts until all raw goods come from
  [hamlets](#hamlets). The villages already make less of their own good than before there were any.
- In random worlds every player finds one village of each kind.
- A place that a rogue has [damaged](world.md#deeds-of-rogues) makes nothing but food for two turns, neither by itself nor
  by those who work there.

The numbers are in `content/base/places.json` and `content/base/buildings.json`.

**Open**: what the buildings of a district do in the end. For now each of them raises what a worker makes, 2, 3 and then
4. The designer leans towards buildings that turn one more raw good into goods instead, like a row of bakers for flour,
see [Local economies](#local-economies).

## What needs goods

**Provisional**

- What a squad needs every turn, not counting food, adds up to about a twentieth of its price. Many figures need more
  drink, and heavy armour needs more armaments. Creatures that only come with magic live on crystal, and most of them
  drink as well.
- Levels change nothing, so veterans pay off. [Guards](settlements.md#garrisons) need a tenth of what they would need
  in an army.
- A [lord](world.md#lords) needs nothing either, and the other squads in their army need 15% less.
- An army that stays at a [place of its own](settlements.md#garrisons) needs half as much. With a lord, both
  savings multiply. The explanations of gold and of every good in the top line say what that comes to: what the player
  gets or needs now, with all armies at places of theirs, and with all of them away.
- Squads from a [captured town](settlements.md#captured-towns) can need more than others.
- A champion needs 5 crystal, which is as much as a temple makes. The mages' tower and the two larger libraries need 5
  more each, and every step of an [Enchanter](equipment.md#enchanting) 3. **Open**: if warriors and rogues should still
  need crystal, now that they cast nothing.

| | Food | Drink | Armaments |
|---|---|---|---|
| Light infantry | 4 | 4 | 2 |
| Skirmishers | 4 | 4 | 4 |
| Heavy infantry | 4 | 4 | 11 |
| Light cavalry | 8 | 5 | 6 |
| Mounted archers | 8 | 5 | 4 |
| Heavy cavalry | 9 | 6 | 14 |
| Archers | 3 | 3 | 2 |
| Armoured archers | 3 | 3 | 6 |
| Rangers | 4 | 4 | 8 |

So an army with nothing but heavy cavalry costs more and more to keep, until the realm has the smithies for it. The
numbers are in the files of the units.

## Food and hunger

**Decided and built**

- Followers and armies eat. Food is the cheapest good to buy and to sell: what is left over brings less gold than the
  other goods, and what is missing costs less. So too much or too little of it matters less than with the others.
- What is missing is bought with gold, as for every good. As long as there is gold, nobody goes hungry: it only costs
  income.
- Only when the gold is gone too do the hungry suffer, and the more food is missing, the worse. Chance decides how many
  followers leave and how many starve, and armies lose health. That goes on until there is enough food again.
- Before a turn ends, the game warns that this is about to happen. When it happens, the news says how many have left and
  how many have starved.

**Provisional**

- Food trades at half the price of the other goods, both ways: two units of it are worth as much as one of drink, however
  many there are. So 20 left over bring 10 gold, and 20 missing cost 12.
- Ten followers eat one food per turn, at home and on their way, rounded up for the whole realm. A squad eats at least
  as much as it drinks: 3 to 5 on foot, 8 or 9 for riders, and 4 to 10 for beasts and giants. Champions, the dead,
  demons, walking trees, water spirits, valkyries and creatures of stone or steel eat nothing. Guards and armies at a
  place of their side need less food, as they need less of everything.
- Hunger strikes in proportion to the part of all food that is missing. If there is none at all, each follower, at home or
  on their way, leaves with a chance of 20% and starves with a chance of 10%, and every soldier who eats loses 20% of
  their full health. If half of it is missing, all of that is half as much. Guards suffer like armies, and do not heal
  before there is enough again. No soldier dies of hunger: they keep the last bit of their health, and are easy to beat.
- Whoever leaves for hunger is gone. They do not turn up in the settlements of others yet.
- The warning comes whenever a turn is about to end without enough food and gold for the next one, after all armies with a
  goal have marched on, and also for those who have turned off the other question.
- The computer buys no building that would leave too little gold for food. Whoever is short of gold looks for places
  that pay first, see [the computer player](world.md#the-computer-player).

The numbers are `foodPrice` in `trade` and `food` in `content/base/rules.json`, and `food` in `needs` of units and
buildings, in `yields` of places and in `yieldsPerWorker` of buildings.

## Local economies

Today there is one treasury and one balance of each good for a whole realm, and towns, temples and villages make food,
drink, armaments and crystal out of nothing. **Of what follows, only this is built**: followers
[work](settlements.md#work) in the districts of towns and villages, and [hamlets](#hamlets) add raw goods.

**Decided**

- Every settlement has an economy and gold of its own.
- Raw goods come from places that everyone can see on the map. Climate and land decide what there is. Now and then,
  workers bring it to a friendly settlement, which turns it into goods:

| From | Raw goods | District | Goods |
|---|---|---|---|
| Mines, in most regions | ore | treasury, smithing and temple, which share it | gold, armaments and crystal |
| Logging camps in forests | timber | architects | wood |
| Quarries | raw stone | architects | stone |
| Fields with a mill, herds, orchards, fishing grounds | flour, meat, milk, fruit, fish | provisions | food |
| Vineyards, hop gardens, beehives | grapes, hops, honey | brewing | drink |

- Every settlement draws goods from the land around it: a city the most, a town less, and a village the least. These
  regions overlap. Whatever is made between a village and a city usually goes to the city, unless it comes from very
  close to the village. This is only about trade. Nothing changes its owner by it.
- There is only one kind of mine. Nobody needs a mine of their own for gold, armaments or crystal.
- Wood and stone are for building.
- Food is one good, and drink is one good. You see what a region grows, but you never have to count it apart.
- Raw goods exist, but the player never gets them or deals with them. They are how the system works: a settlement only
  has goods for its troops and everything else when places around it make raw goods.
- Those places are hamlets. A hamlet never grows into a village, and one hamlet can have several producers. Wheat always
  comes with its mill: fields beside windmills, or fields on both banks of a river with a water mill and a small
  footbridge between them. Such a hamlet makes flour.
- Some food needs no work before it is eaten, and some does: flour needs bakers. A hamlet brings a little gold as soon
  as it makes anything, because raw goods sell at a low price. Once the settlement that its goods go to has the building
  that works them up, like a row of bakers, they become food or another good, which is always worth more. Raw goods meet
  the same diminishing returns as the goods made of them, so the building pays for itself in the long run.
- [Followers](settlements.md#followers) work in the districts. Those in the temple make crystal, and the temple uses
  crystal to heal armies.
- Caravans and ships bring what is left over to settlements that need it, and gold too, all by themselves. Others can see
  them on the map by the same rules as everyone else, and rob them. Every delivery is spread over several journeys, so
  that one loss does not ruin a region.
- Settlements whose regions touch, directly or through land of their side or of an ally, form a network. Only a network
  trades and shares its upkeep: a settlement that is cut off from the others has only itself, until settlements on the
  way join them up.
- In the lands of its side, an army is supplied by the network that it stands in, so what it needs is spread over all of
  it. Far from home, it pays for everything from [its own gold](#gold-of-armies), which is its supply. A network carries
  an army only as far as it can, and the gold of the army pays the rest. So a large realm carries a large army easily,
  and a village that is cut off carries little.

**Provisional**: goods go where the cost of the way, divided by the pull of the settlement, is the lowest.

**Open**

- How strongly villages, towns and cities pull.
- How much everything makes, and how you share out the ore. Where the followers work could decide that.
- How far a network carries an army. Proposal: as far as its goods and gold go without its own people going hungry.
- What an army pays far from home. Proposal: the price of what is missing, as at home.
- If ore, timber, wood and stone can be stored. Food, drink, armaments and crystal cannot: what is left over is sold.
- If a longer way means fewer goods. Raids without an end or a blockade could still cut off a region.
- If robbers live on captured goods for a turn and sell the rest.
- What roads, ships and trading towns add, when traders set out, and who can see them.

### Hamlets

**Provisional**: a first step towards local economies, on top of what the towns and villages make.

| Hamlet | Stands | Gold | Right away | Raw | With its building |
|---|---|---|---|---|---|
| Fields and mill | on grass | 2 | | 5 gold for flour | 24 food |
| Pasture | on grass or hills | 2 | 12 food | | |
| Fishing huts | beside the sea | 2 | 12 food | | |
| Vineyard | in hills | 2 | | 7 gold for grapes | 16 drink |
| Mine | beside mountains | 2 | | 12 gold for ore | 8 gold, 8 armaments and 8 crystal |

- Raw goods go to the settlement of their owner that pulls the strongest: the distance divided by the pull is the lowest
  there. A village pulls with 1, and a town or a capital with 3. So a village gets only what is made in the quarter of
  the way that lies closest to it.
- What a building of that settlement can work up becomes goods: flour needs the first building of the provisions, and
  grapes that of the brewing district. A mine shares its ore between treasury, smithing and temple, and each of the three
  gets its part once the first building of its district stands.
- Whatever no building works up yet is sold raw, for half of what the goods made of it would bring. It is sold after
  everything that the realm has left over, in the same steps, so it brings less the more there is. The column "Raw" is for
  a realm with nothing left over. Raw goods never make up for what is missing, because nobody can eat flour.
- Hamlets sell their raw goods one after another. So a second vineyard brings less than the first, and takes nothing away
  from it. What each of them brings is a whole number, rounded down, and all of them together bring the sum.
- An example: a realm holds fields, and has no food left over or missing. The fields pay 2 gold, and their flour sells for
  5. A market makes 24 food of the flour, which sells for 11 gold. So it brings 6 gold more every turn, even if nobody
  works there. If the realm lacks 24 food, that costs 16 gold every turn. The flour still sells for 5 and ends no
  shortage, and a market would save those 16.
- So goods are always worth more than what they are made of, whatever is left over or missing. Only when there is so much
  of a good that nobody pays for more, both bring nothing.
- To a realm with nothing left over or missing, fields are worth 7 gold per turn, a pasture or fishing huts 8, a vineyard
  9 and a mine 14. That is worth the way, and less than a village, which is worth 20.
- It does not matter how many followers work in that settlement. They make their own goods on top of it.
- The balance of the realm counts all of that, so what is left over brings less and less, as with any other good.
- Weak guards hold a hamlet, and it has room for one squad of guards. Nobody lives there, recruits there or builds there,
  and no traveller stays. Whoever has only hamlets left, and no army, is out of the game.
- The panel of a hamlet tells what it brings, what its raw goods sell for, and what a building would make of them instead,
  like "+5 gold for raw flour. With a Market in Capital: 24 food instead." For a hamlet of somebody else it tells what it
  would bring the player. The names of raw goods show only there.
- In random worlds, all starts find the same hamlets at the same distances, on land that suits them: up to five each.
  Where one start has no such land, the others do not get that hamlet either.

**Not built yet**: that whoever flees can go to a hamlet, razing them, several producers in one hamlet, logging camps and
quarries, and everything else that the list above says about regions, networks and caravans.

The numbers are in `content/base/places.json`: `raw`, `beside` and `pull`. What raw goods sell for is `rawPrice` in
`trade` of `content/base/rules.json`.

## Plunder

What is built so far is simpler, and the same for raiders and conquerors: see [Castles](world.md#castles).

**Decided, not built yet**

- Whoever takes a town can plunder it. You choose what to take from the trades that are there, even from one that uses
  up more than it makes. The town loses workers for that, and makes less for a while. Larger towns have more to take,
  and all of it is gold.
- Gold is the only resource that can be looted, from towns and from lairs alike. The army carries it as
  [its own gold](#gold-of-armies). Spoils no longer bring more gold or goods for a while: such bonuses run out, and
  nobody could rely on them.
- An army can tear down single buildings or a whole settlement. How long that takes depends on its troops, on what
  stands there and on how many people live there. Dragons and giants are faster.
- Villages and hamlets can be sacked too, and razed afterwards, to hurt the economy around them.
- An army that sacks a place or clears a lair lives off what it took for a while, and needs less in that time.

**Open**

- How much an army can carry, and if others can carry it for them.
- How long an army lives off what it took. Proposal: it takes the stores of the place and eats them before it buys
  anything. A larger place feeds it longer, a larger army eats them faster, and what is left spoils after a few turns.
- What is left of a razed place, if it can be built again, and where its people go. Proposal: they flee as from a
  conquered place. Until that is decided, [raiders](world.md#castles) leave a razed place to its owner, who gets nothing from
  it for 20 turns.

## Gold of armies

**Decided, not built yet**

- Every army has gold of its own, and shows it. What it loots goes there.
- At the hall of a village, town or city of its own, an army can put its gold into the treasury of that settlement.
- The gold of a settlement is for what is bought there while the armies are away, like recruits, buildings and trade.
  Armies pay their troops and mercenaries from their own gold, not from a treasury far away.

**Open**

- Who carries it. Proposal: the army has one purse, which counts as spread over its squads by their worth, so nobody has
  to keep track of the gold of every squad. The share of the squads that fall goes to whoever holds the field: the
  winner keeps its own and takes that of the loser. An army that escapes loses only the share of its fallen, and an army
  that is wiped out loses all of it.
- How an army gets gold for a march. Proposal: at the hall of a settlement of its own it can also take gold from the
  treasury.
- What the price of a squad pays for, and what it needs every turn. Proposal: the price pays once for its kit and
  training, and every turn it needs provisions and repairs. Who supplies them is told under
  [Local economies](#local-economies).
- What happens when an army has no gold left. Proposal: far from home it goes hungry, and mercenaries leave first.

## Fame and followers

**Decided.** Fame, or renown, is a rating that attracts followers. They work, join armies and guard places, and all of
them eat and drink. What else holds for them is told under [Settlements](settlements.md#followers).

**Built**: fame, the followers that it brings, the follower that every recruit takes, their work in the districts of
towns, and the food that they eat. Drink for followers is **not built yet**.

**Provisional**

- Fame is the sum of what the places of a player bring: 4 for a capital, 2 for a smaller town or a Great Temple, 1 for a
  village, nothing for a lair. The numbers are `fame` in `content/base/places.json`.
- Every 3 points of fame bring a new follower at the beginning of the player's turn, to one of their villages. What is
  left over counts in the next turn. So a capital, a Great Temple and three villages, 9 points, bring 3 followers every
  turn. The number is `followers.fame` in `content/base/rules.json`.
- The second and the third rank of a [guild](settlements.md#guilds) bring 1 more each, once for the whole realm, and
  only as long as a town with them belongs to the player. The number is `fame` in `content/base/buildings.json`.
- Nothing else changes fame. It rises with every place that somebody takes and falls with every place that they lose.

**Open**

- Which of the two names stays.
- What raises and lowers fame in the end, and how many followers it attracts.
- What happens to whoever runs out of gold, and stays in debt.
