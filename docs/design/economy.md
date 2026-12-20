# Economy

Gold is saved up. Drink, armaments and crystal flow every turn. What is left over is sold, and what is missing is
bought.

## Gold and goods

**Decided**

- Gold is the only thing that can be kept. It pays for recruits, buildings and everything else that is bought.
- Drink, armaments and crystal flow every turn. Drink is for the troops and everyone else in the realm. Armaments are
  weapons and armour. Crystal is for magic, spells and magical creatures.
- Ale, wine, mead and cider are the same good. Which of them people drink depends on the land or the culture.
- Every good has a balance of its own: what is made, less what is needed. Once per turn each balance turns into gold.
  Goods never make up for each other.
- Small balances trade one for one, up to 10 units left over and 5 missing. Beyond that, every further unit left over
  brings less, and every further one missing costs more. The price of what is missing climbs about twice as fast.
- The top line shows every balance with its worth in gold, like "Drink +20 (+18)", and behind the gold how it changes
  every turn with all of that in it, like "Gold 1,250 (+31)".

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
- If the gold does not cover what is missing, it is spent and nobody heals that turn. Nobody runs away.

The numbers are in `trade` of `content/base/rules.json`.

## What makes goods

**Provisional**

| Place | Gold | Drink | Armaments | Crystal |
|---|---|---|---|---|
| Capital | 15 | 15 | 15 | |
| Smaller town | 10 | 5 | 5 | |
| Great Temple | 15 | | | 5 |
| Brewing village | 5 | 15 | | |
| Smithing village | 5 | | 15 | |
| Crystal village | 5 | | | 15 |

- A brewery, a smithy or a crystal mine in a town makes 10, 15 and 20 more with its three levels. A market does the
  same for gold. See [Buildings](world.md#buildings). They pay for themselves within 8 to 12 turns, so that villages stay
  worth fighting for.
- In random worlds every player finds one village of each kind.

The numbers are in `content/base/places.json` and `content/base/buildings.json`.

## What needs goods

**Provisional**

- What a squad needs every turn adds up to about a twentieth of its price. Many figures need more drink, and heavy
  armour needs more armaments. Creatures that only come with magic live on crystal, and most of them drink as well.
- Levels change nothing, so veterans pay off. Garrisons need nothing.
- A champion needs 5 crystal for their spells, which is as much as a temple makes. Every level of a mages' tower needs 5
  more.

| | Drink | Armaments |
|---|---|---|
| Light infantry | 4 | 2 |
| Skirmishers | 4 | 4 |
| Heavy infantry | 4 | 10 |
| Light cavalry | 5 | 4 |
| Mounted archers | 5 | 4 |
| Heavy cavalry | 6 | 14 |
| Archers | 3 | 2 |
| Armoured archers | 3 | 6 |
| Rangers | 4 | 8 |

So an army with nothing but heavy cavalry costs more and more to keep, until the realm has the smithies for it. The
numbers are in the files of the units.

## Local trade

**Decided, for later.** Every place has a treasury and balances of its own. Caravans and ships carry goods and gold
between them, all by themselves, and cross the world map on their way. Others can see them there and rob them. Goods
remain a flow: they are on the road for a while, but nobody can store them.

Today there is one treasury and one balance of each good for a whole realm.

**Open**

- If a longer way means fewer goods, and if each delivery is split among several traders. Then a single loss hurts
  little, but raids without an end or a blockade can cut off a region.
- If robbers live on captured goods for a turn and sell the rest.
- What roads, ships and trading towns add, when traders set out, and who can see them.

## Fame and followers

**Decided, not built yet.** Fame, which was called renown before, is a rating that attracts followers. Followers are the
people of a realm, who can work or be recruited. They drink too.

**Open**

- What raises and lowers fame, and how many followers it attracts. How they get to the town is told under
  [Settlements](settlements.md#followers).
- What followers do at work, and if a place makes less without them.
- What happens to whoever runs out of gold, and stays in debt.
