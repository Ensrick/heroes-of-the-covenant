# Balance

Balance should be calculated first, then measured, then judged by people. This page covers the first two.

## First estimate

For a figure with damage per second `d` and effective health `E = health x (100 + armour) / 100 x (100 + defence) / 100`,
a squad of `N` figures is worth

```
value = sqrt(d x E x N x (M x N + 1) / (M + 1))        with M = 4 squads per side
```

This is Lanchester's square law for small numbers: a squad loses attackers as figures fall, so strength grows with the
square of its size. The root turns strength into a price, so that twice the gold buys about twice the army.
`M` is the battle size we price for, because a swarm is worth more in a large battle than in a duel.

`d` is the average over a battle in which the figure fights for a while: 20 seconds in the examples below, 30 in the open
set. Blows alone give the usual damage per second of those that land. On top of that come

- two collisions at full momentum for a rider,
- two people hit at full force by a [large creature](battles.md#large-creatures) that crashes through a crowd, and for
  each of its swings a fifth of the others whom it could hit, with their share of the damage. They seldom all stand
  there. A giant hits six at most, five of them for half, so a swing counts as 1.5 blows,
- for a shooter, all shots that hit while an enemy comes closer at 2 tiles per second. After that it goes on shooting
  as long as it has shots, if that hurts more than its blows. A shot that
  [bursts](battles.md#shots-of-an-element-and-shots-that-burst) counts for two others within one tile, with their share of
  the damage, and for more or fewer with a wider or a narrower burst. That is `burst` in the rules about prices. Nobody in
  the open set has one, so it is a guess until somebody measures it with `covenant prices` for a pack that does,
- for a creature with a [breath](battles.md#the-breath-of-a-creature), everybody whom it meets. That is six enemies for
  ten square tiles of its strip, which is `burnt` in the rules about prices. The first breath comes at once and the
  others after their pause, and while it breathes it strikes no blows.

Of [blows in turn](battles.md#blows-in-turn) only those that sweep count as swings.

The estimate takes the enemies to have no defence, so offence adds nothing to it. Most enemies have none.

Worked examples, which are also unit tests:

| | Goblins | Troopers | Ogre | Archers | Riders |
|---|---|---|---|---|---|
| Figures, health, armour | 6, 600, 0 | 4, 1100, 25 | 1, 6000, 50 | 4, 700, 0 | 3, 2000, 25 |
| Blows | 120, 1.0 s | 200, 1.25 s | 900, 2.0 s | 60, 1.25 s | 150, 1.25 s |
| Shots or charge | | | | 5 shots of 150 at 80%, 2.0 s, 8 tiles | impact 400 |
| `d`, `E` | 120, 600 | 160, 1375 | 450, 9000 | 63, 700 | 160, 2500 |
| Value | 1469 | 1729 | 2012 | 774 | 1766 |

## How long battles last

The designer played the first builds and found battles over too quickly: units died off before one could do anything.
Since then a battle runs at 1x instead of 2x unless the player changes it, and everybody has half as much health again.
What works only once, for a time or while an enemy comes closer was raised with it, or it would have lost a part of its
worth: spells that hurt or heal by half, spells that last by a tenth to a half, the collisions of riders by a fifth to a
half, arrows by a fifth, and the spears that stop riders by a tenth. Prices stayed as they were, but for Frenzy: it
costs 60 mana instead of 55 and adds 80% damage instead of 100%.

Seconds from the first blow to the end, on average of 24 battles that the computer plays on both sides:

| Battle | Before, at 2x | Now, at 1x |
|---|---|---|
| The starting army against the guards that its temple had then | 6 | 17 |
| Two starting armies | 31 | 83 |
| Eight squads against eight, all types of troops | 25 | 64 |
| Twelve against twelve | 31 | 74 |

Half of all figures have fallen after a third of an even battle. More health makes a battle longer, but whoever loses it
still loses nearly everybody, unless they [flee in time](#what-a-retreat-saves).

## How long large battles take the computer

An army has [no largest size](world.md). This report shows what that costs the computer on which the game runs:

```
dotnet run --project src/Covenant.Cli -c Release -- armies 12 30 60 100
```

Two armies of any troops, with a champion for every ten squads, fight four times for each row, on one thread of a
desktop computer that also had other things to do. Before, everybody looked at everybody else on the field to find out
who is close. Now they only look at the tiles around them. Not a single battle ends in another way because of that: the
report prints a fingerprint of all of them, and it stayed the same.

| Squads on each side | people on the field | a battle, before | now | one step, before | now | longest step, now | a forecast, before | now |
|---|---|---|---|---|---|---|---|---|
| 12 | 89 | 0.10 s | 0.07 s | 0.08 ms | 0.06 ms | 2 ms | 0.7 s | 0.7 s |
| 30 | 248 | 0.27 s | 0.12 s | 0.20 ms | 0.09 ms | 2 ms | 2.2 s | 1.0 s |
| 60 | 485 | 0.70 s | 0.20 s | 0.75 ms | 0.21 ms | 4 ms | 6.0 s | 0.9 s |
| 100 | 800 | 2.3 s | 0.55 s | 1.36 ms | 0.32 ms | 9 ms | 20 s | 1.5 s |

- A battle makes 20 steps in a second, so even a hundred squads on each side take less than a hundredth of the time that
  a computer has for them. Even the longest step fits between two pictures at 60 pictures in a second.
- Forecasts for more than 60 squads [play fewer battles](battles.md#what-captains-expect). They run in the background,
  and nobody waits for them.
- Captains who [ride around the wall](#when-the-ride-around-pays) hardly think longer. `armies 40 100 riders=0` compares
  them with those of before, and tells the fastest of five times. Where nobody rides, the battles are the same ones, a
  step costs less than 1% more and the captains 1 to 3%. Where somebody does, most battles take longer to win, and so do
  forecasts:

  | on a computer of GitHub | a battle lasts, before | now | a step, before | now | captains in it, before | now | a forecast, before | now |
  |---|---|---|---|---|---|---|---|---|
  | any troops, 40 squads | 77 s | 77 s | 0.109 ms | 0.109 ms | 0.034 ms | 0.035 ms | 0.75 s | 0.75 s |
  | any troops, 100 squads | 67 s | 67 s | 0.561 ms | 0.564 ms | 0.214 ms | 0.216 ms | 2.47 s | 2.50 s |
  | [I against A](#which-army-beats-which), 40 squads | 85 s | 114 s | 0.109 ms | 0.117 ms | 0.027 ms | 0.032 ms | 0.98 s | 1.27 s |
  | I against A, 100 squads | 78 s | 94 s | 0.453 ms | 0.489 ms | 0.154 ms | 0.166 ms | 2.12 s | 2.78 s |
  | H against C, 40 squads | 91 s | 108 s | 0.132 ms | 0.130 ms | 0.039 ms | 0.038 ms | 1.18 s | 1.37 s |
  | H against C, 100 squads | 125 s | 124 s | 0.444 ms | 0.482 ms | 0.159 ms | 0.167 ms | 3.28 s | 3.28 s |

  Whatever belongs to the ride and the answer takes 2 to 6% of what captains think in those battles. Turns of the computer
  do not take longer: in ten random worlds with 3 to 12 players, played to turn 40 with `scale`, a round takes 1.9 seconds
  on average instead of 2.0. The worlds become other games by it, so single ones take up to 21% less or 47% more.

- The game also has to paint everybody. The self-test tells how long it needs to work out one picture in the thick of a
  fight, without a graphics card. On the Windows computers of GitHub, in two runs, that is 7 and 8 ms with 30 squads on
  each side and 19 and 30 ms with 100, so no more than about 120 and 33 to 50 pictures in a second. About two thirds of
  that work are the people themselves, so several threads paint them. How long a graphics card needs for them has not
  been measured.
- Computer players wanted no more than twelve squads in their leading army then, but squads who are hired where it stands
  joined it beyond that. With 400 games for each world and the same seeds as before, half of the games between equals
  end by turn 26 on First Steps and by turn 29 in random worlds, as they did, and Order wins 404 and Chaos 354, against
  404 and 356 before.
- A computer that wants 20 squads there instead of 12 wins 232 and loses 137 of 400 games against the usual one in
  random worlds. On First Steps it is 190 and 171, which can be chance. Since people
  [defend towns](#villages-and-towns), it wants 14 there. [Battlefields with few places](battles.md#battlefields) may
  change it again.

## How battles begin

```
dotnet run --project src/Covenant.Cli -c Release -- fields 400
```

lets equal armies drawn by lot fight on [battlefields](battles.md#battlefields) of both kinds, from side to side and from
corner to corner. `gap=16` behind it sets how many tiles are between the first lines, and other numbers say how many
squads there are. The first shot, the first blow or collision, in the middle of 400 battles and in nine of ten, and the
end, in seconds:

| Squads a side | shot before | now | blow before | now | nine of ten before | now | end before | now |
|---|---|---|---|---|---|---|---|---|
| 1 | 10.3 | 3.7 | 18.4 | 12.5 | never | never | 43 | 39 |
| 2 | 7.0 | 2.9 | 9.7 | 4.5 | never | never | 53 | 50 |
| 5 | 7.2 | 2.9 | 9.0 | 3.9 | 13.2 | 5.6 | 65 | 63 |
| 8 | 8.2 | 3.0 | 9.2 | 4.0 | 12.5 | 5.2 | 72 | 70 |
| 12 | 11.2 | 3.8 | 11.9 | 4.5 | 12.6 | 5.1 | 78 | 73 |
| 20 | 7.2 | 3.9 | 8.0 | 4.5 | 10.5 | 5.0 | 86 | 80 |
| 40 | 0.1 | 4.3 | 0.3 | 5.3 | 0.5 | 7.3 | 94 | 90 |

Before, the armies stood about 27 tiles apart on a field of one size, whoever they were, and forty squads did not fit on
it. In a battle of one squad against one, both of them often shoot, and then nobody comes to blows for long or at all.
With a hundred squads, in 200 battles, it takes 8 or 9 seconds: everybody keeps in step with the slowest, and those may
stand in the last of six lines.

A shorter way should help those who have to come close and hurt those who shoot. The average margin of armies of one
kind, about eight squads, against others drawn by lot at the same price, in percent of health:

| Army | before | now, sides | now, corners |
|---|---|---|---|
| infantry | -12.4 | -11.6 | -10.9 |
| archers | 5.1 | 3.7 | 3.7 |
| archers behind infantry | -2.3 | -3.4 | -1.0 |
| riders | 19.0 | 20.2 | 18.7 |
| riders and archers | -7.9 | -2.0 | -2.6 |
| riders and infantry | -5.8 | -5.7 | -6.1 |

Half of all battles are fought as the attacker. The first column comes from 400 of them for each number and is wrong by
about 2, the others from 1,600 and are wrong by about 1. An army that is better by 10% leads by 38, so what the archers
lost is less than one hundredth of their price. No conventional unit is worth more than 7% more or less than it costs.
Before, that was 6%. At 14 tiles archers no longer lead at all, and at 18 it takes five seconds until somebody is hit.

Up to twenty squads whoever attacks wins as often as whoever defends. With forty the attacker wins 53% of 1,600 battles
from side to side and 55% from corner to corner. With a hundred it is 58% and 64% of 200, on both kinds of fields for a
reason that nobody has looked for yet. All of these are small edges, since one of 5% of an army already wins nine
battles in ten, and more of them the larger the armies are. Corners help those who leave: when an army of half the
strength [flees in time](#what-a-retreat-saves), its champion lives in 49 of 100 battles, and in 34 of 100 from side to
side, because two edges are close to a corner.

Of the spells, two were no longer worth their mana. The computer casts Fair Wind while an army still walks, and it was
worth only 39 gold, so it gives 17 armour now instead of 14. Shelter was worth 76, so it gives 26 instead of 31.

Heavy infantry costs 300 now instead of 315. It was worth 306 with both hands, but 283 with shields, 282 as dwarves and
323 as elves, and the second and third of these were more than 10% below the price. Now it is 302, 276, 279 and 319.
Unicorns cost 350 instead of 320: in 3,000 battles they are worth 366, where it was 334 at the old distance.

## Measured prices

The formula assumes that everyone can reach an enemy. Swarms, range, speed, charges and spears break that, and then it
is wrong by up to 60%. So the price of a unit is not the formula but what simulated battles say it is worth:

```
dotnet run --project src/Covenant.Cli -c Release -- balance
```

- Two armies of the same price fight. Two thirds of their squads are the same, drawn at random from the nine
  conventional types. The rest is the unit in question on one side, and other types on the other side.
- The result is the **margin**, the share of health the winner keeps. Win rate would hide how close a fight was: an edge
  of 5% already wins nine battles in ten.
- An army whose figures are all 10% better shows what a margin means in gold. From that follows the **worth** of the
  unit, the price at which it would be neither too cheap nor too expensive.

The table shows the estimate, the price and the worth of every unit, and the margin of every unit against every other at
equal price. CI prints it for every pull request and fails unless

- the worth of everyone who can be recruited is within 10% of the price,
- none of the nine conventional types beats all the others, and none loses to all of them,
- the version that each race has of them is also worth the price, give or take 10%. It fights the same battles as the
  standard one for that.

Creatures come by magic and take no follower. Their price does not count that, only what they are worth in a fight. All
whom somebody can recruit are within 10% of their price. The check leaves out those whom nobody recruits: outlaw archers,
who can only be hired, are worth 6% less than their price, and restless dead 5% more. The closest to a limit are heavy
infantry of the elves, who are worth 326 gold and cost 300, their light cavalry, 202 for 220, and heavy infantry of the
dwarves, 278 for 300.

Prices hold for the way in which the computer leads, so they moved when it began to keep
[its line](battles.md#how-the-computer-leads-squads). Whoever shoots is worth less, because the enemy no longer arrives
one squad after the other, and whoever fights hand to hand is worth more, because nobody arrives alone. These were too
far from their worth, or stood in the way of the others:

| | price before | worth in line | price now | worth now |
|---|---|---|---|---|
| Archers | 100 | 92 | 90 | 88 |
| Armoured archers | 180 | 166 | 170 | 161 |
| Mounted archers | 180 | 156 | 160 | 158 |
| Rangers | 245 | 209 | 220 | 211 |
| Light cavalry | 185 | 220 | 205 | 221 |
| Heavy infantry | 280 | 319 | 310 | 324 |
| Goblins | 140 | 148 | 145 | 148 |
| Wolf riders | 185 | 189 | 190 | 201 |
| Wild hunters | 225 | 193 | 200 | 188 |
| Sun riders | 280 | 251 | 260 | 253 |
| Water horses | 270 | 304 | 300 | 310 |
| Cave trolls | 285 | 306 | 305 | 294 |
| Living armours | 270 | 308 | 305 | 293 |
| Marble guardians | 270 | 308 | 310 | 302 |
| Walking trees | 290 | 339 | 350 | 368 |

Goblins and wolf riders changed only so that all starting armies still cost the same. When armoured archers cost 165,
five of their squads met four of light cavalry in the report, and nobody of the nine beat them any more. So they strike
with 150 instead of 200 hand to hand, and shoot with 250 instead of 234. Now riders beat them again. What a squad needs
every turn follows its price, so heavy infantry and light cavalry need one more armament, and four creatures more
crystal.

They moved again when captains began to [choose whom they fight](#captains-who-choose). Whoever is tough and slow is left
for last now, and is worth less for that. These were too far from their worth, or stood in the way of the others:

| | price before | worth before | worth with captains who choose | price now | worth now |
|---|---|---|---|---|---|
| Light cavalry | 205 | 221 | 211 | 220 | 223 |
| Heavy infantry | 310 | 325 | 327 | 315 | 314 |
| Wolves | 130 | 124 | 115 | 115 | 121 |
| Goblins | 145 | 148 | 147 | 150 | 149 |
| Lions | 215 | 214 | 192 | 190 | 193 |
| Skeletons | 200 | 188 | 187 | 190 | 196 |
| Fire hounds | 225 | 214 | 181 | 185 | 183 |
| Wolf riders | 190 | 201 | 205 | 200 | 185 |
| Ogres | 260 | 270 | 204 | 205 | 211 |
| Water horses | 300 | 312 | 331 | 320 | 298 |
| Cave trolls | 305 | 294 | 240 | 240 | 226 |
| Marble guardians | 310 | 303 | 239 | 230 | 217 |
| Walking trees | 350 | 370 | 253 | 220 | 217 |
| Living armours | 305 | 293 | 284 | 285 | 269 |
| Giants | 330 | 342 | 299 | 300 | 282 |

At 205 light cavalry beat all others of the nine. At 220 heavy cavalry beats it. Heavy infantry costs more because that
of the elves was worth over 10% more than its price. Goblins and wolf riders changed only so that all starting armies
still cost the same. Skeletons were worth only 177 at 200, once squads no longer turned back and forth on their way. The
needs of all of them follow their price.

Three moved since captains [ride around the wall](#when-the-ride-around-pays), because heavy cavalry is worth more by
that, and the two creatures less. The worth is from 400 battles with `prices`, but the last column is from `balance`:

| | price before | worth before | worth with captains who ride | price now | worth now |
|---|---|---|---|---|---|
| Heavy cavalry | 400 | 437 | 438 | 410 | 428 |
| Living armours | 285 | 259 | 250 | 260 | 264 |
| Walking trees | 240 | 221 | 213 | 220 | 220 |

With heavy cavalry for 420 the light cavalry of the elves was worth 11% less than its price, and with light cavalry for
210 instead of 220 armies of nobody else won 87 of 100 battles on average instead of 68. At 410 and 220 all are within
their limits.

Two more things changed since. [Armoured archers](#armoured-archers-alone) are softer and shoot better, so they are worth
169 gold for 170 instead of 166. And riders of the elves strike 15% harder when they charge. Their light cavalry stood
at the limit before already: 200 gold for 220 with the 400 battles of this report, but only 195 with 1,600. What a
heavier charge makes of them, with 1,600 battles:

| charge of elves | Light cavalry, 220 | Heavy cavalry, 410 | Light Magic Rider, 450 | Medium, 500 | Heavy, 550 |
|---|---|---|---|---|---|
| as hard as all others | 194 | 424 | 409 | 484 | 587 |
| 5% harder | 194 | 428 | 413 | 486 | 591 |
| 10% | 196 | 433 | 419 | 492 | 599 |
| **15%** | 198 | 436 | 423 | 496 | 601 |

All light cavalry for 215 gold instead of 220 would not have been enough, 193 gold, and valkyries would have been worth
10% less than their price.

The other way would be to leave the prices of tough creatures and to make them hit harder, so that nobody can leave them
for last. That would keep them rare and dear, but it changes what they are, so it is up to the designer.

Large margins between two types are intended. They are the reason to mix an army and to look at the enemy first.

The nine conventional types have no defence, so the defence of creatures counts in their worth, but offence counts in no
worth at all. It only pays against creatures, and heavy infantry and heavy cavalry got it without a higher price.

## Large creatures

**Decided**: it takes many units to bring down a giant or a creature as large, and it is good against smaller, weaker
units. The aims are **provisional**: a giant holds its own against three squads of light infantry or goblins and beats
two of them clearly. Two squads of heavy infantry, heavy cavalry together with infantry, or many archers still bring it
down. A test holds it to that.

```
dotnet run --project src/Covenant.Cli -c Release -- giants 400 squads crowd lairs
```

sends one squad of each against one to four squads of others. The numbers say by how much more of its health the
creature keeps, in percent, before it [swung at several and broke out](battles.md#large-creatures) and now. Below zero it
loses. They are from 400 battles each:

| Against | Giant | Fire giants | Cave troll | Ogre | Marble guardian | Walking tree |
|---|---|---|---|---|---|---|
| 2 light infantry | 65, now 84 | 70, now 76 | 52, now 77 | 36, now 69 | 49, now 76 | 61, now 80 |
| 3 light infantry | 21, now 67 | 21, now 57 | -15, now 53 | -46, now 37 | -22, now 50 | 16, now 60 |
| 4 light infantry | -48, now 43 | -50, now 32 | -62, now 21 | -72, now -12 | -64, now 15 | -51, now 35 |
| 2 goblins | 28, now 74 | 38, now 64 | 3, now 59 | -36, now 46 | 3, now 56 | 28, now 67 |
| 3 goblins | -54, now 41 | -55, now 26 | -67, now 12 | -75, now -17 | -68, now 6 | -54, now 30 |
| 2 archers | 69, now 57 | 69, now 67 | 61, now 58 | 50, now 46 | 60, now 57 | -26, now -35 |
| 3 archers | 35, now 5 | 35, now 25 | 20, now 11 | -13, now -30 | 17, now 10 | -85, now -88 |
| 4 archers | -27, now -56 | -34, now -50 | -50, now -58 | -66, now -70 | -53, now -59 | -93, now -94 |
| 1 light cavalry | 61, now 74 | 63, now 66 | 46, now 66 | 28, now 48 | 54, now 65 | 66, now 72 |
| 2 light cavalry | -43, now 29 | -60, now -28 | -59, now -1 | -74, now -47 | -58, now -10 | -35, now 13 |
| 1 heavy infantry | -23, now 47 | -28, now 12 | -44, now 8 | -60, now -28 | -46, now 3 | -22, now 46 |
| 2 heavy infantry | -80, now -40 | -82, now -62 | -86, now -64 | -90, now -75 | -87, now -67 | -81, now -54 |
| 1 heavy cavalry | -23, now 17 | -47, now -26 | -46, now 0 | -63, now -41 | -47, now -4 | 7, now 18 |
| 2 heavy cavalry | -85, now -60 | -93, now -89 | -88, now -74 | -93, now -84 | -88, now -75 | -82, now -68 |

- A giant has 24,000 health instead of 21,000, and the one at whom it aims gets 1,200 instead of 1,500, because five
  others get half of that as well. A walking tree strikes with 650 instead of 789, and the others with at most two
  percent less.
- Ogres, trolls and guardians reach 0.7 tiles instead of 0.6, as far as light infantry with its spears. Before, those
  spears killed a troll that held its place from where it could not hit back. Against three squads of light infantry
  that alone is worth 11 to 16 points, and next to nothing against others.
- All of them but the ogre beat even four squads of light infantry, and a giant beats three squads of light troops more
  clearly than the aim asks for. Prices are from whole armies, where they are worth no more than what they cost.
- Archers are the only ones against whom these creatures got worse. That is probably because nothing is left of a blow for
  the next one any more, and archers seldom stand close enough together for a swing. Nobody measured that by itself.

In a minute, or as long as it lives, a creature surrounded by three squads does this. "Before" it hit more than one only
by what was left of a blow that killed:

| Surrounded by | Light infantry, before | now | Goblins, before | now | Heavy infantry, before | now |
|---|---|---|---|---|---|---|
| Giant | 1.80, 0, 23 | 5.00, 80, 50 | 1.57, 7, 16 | 5.20, 82, 40 | 0.89, 20, 0 | 5.21, 111, 0 |
| Fire giants | 1.49, 13, 23 | 2.94, 33, 36 | 1.33, 15, 16 | 3.14, 49, 35 | 0.91, 11, 1 | 3.30, 47, 1 |
| Cave troll | 1.32, 14, 13 | 3.41, 36, 33 | 1.22, 18, 10 | 3.46, 81, 27 | 0.91, 15, 0 | 3.54, 39, 0 |
| Ogre | 1.33, 15, 12 | 3.37, 26, 32 | 1.11, 21, 6 | 3.50, 75, 22 | 0.90, 15, 0 | 3.57, 41, 0 |
| Marble guardian | 1.28, 15, 12 | 2.47, 51, 31 | 1.19, 18, 9 | 2.48, 59, 24 | 0.90, 13, 0 | 2.60, 33, 0 |
| Walking tree | 1.38, 12, 13 | 4.11, 72, 29 | 1.23, 13, 9 | 4.24, 93, 24 | 0.89, 20, 0 | 4.41, 106, 0 |

The numbers are how many one swing hits, how many are thrown back or further in a minute, and how many die.

Their prices rose, because in whole armies they are worth more. The first two columns are gold for a squad, and the
third is what 800 battles say, as in the report above:

| | Price before | Price now | Worth now |
|---|---|---|---|
| Ogres | 205 | 235 | 233 |
| Walking trees | 220 | 240 | 236 |
| Cave trolls | 240 | 255 | 249 |
| Marble guardians | 230 | 255 | 244 |
| Giants | 300 | 315 | 321 |
| Fire giants | 315 | 345 | 344 |

In 2,000 battles for each of them between whole armies worth 1,400 gold, of which one has such a creature and the other
spent the same gold on more troops, the side with it now wins 47 to 52 of 100. What they need every turn followed: one
to two more crystal. The circles that call them cost what they did.

In a small battle they are better than their price says, which is what they are worth in whole armies. So lairs with them
became harder for a first army than the strength on the map tells, which only adds up prices. The forecast before a
battle plays it, so it knows. How much more of its health the army keeps than the guards,
in percent, from 400 battles each:

| Lair | Guards | Strength before | now | First army, 910 gold | now | With three more squads, 1,405 gold | now |
|---|---|---|---|---|---|---|---|
| Goblin fort | 3 goblins, 1 ogre | 655 | 685 | 39 | 33 | 79 | 75 |
| Ogre den | 2 ogres | 410 | 470 | 68 | 40 | 89 | 76 |
| Ogre den | 1 ogre, 2 goblins | 505 | 535 | 64 | 51 | 86 | 81 |
| Troll cave | 2 cave trolls, 1 wolf | 595 | 625 | 53 | 10 | 85 | 66 |
| Troll cave | 1 cave troll, 2 goblins | 540 | 555 | 62 | 43 | 85 | 78 |
| Troll cave | 1 cave troll, 3 wolves | 585 | 600 | 56 | 39 | 85 | 79 |
| Giants' ring | 2 giants, 1 ogre | 805 | 865 | -35 | -56 | 64 | 35 |
| Giants' ring | 1 giant, 3 boars | 960 | 975 | -58 | -58 | 59 | 47 |
| Sunken crypt | 3 restless dead, 2 cave trolls | 810 | 840 | -22 | -29 | 70 | 52 |
| Sunken crypt | 2 ghosts, 1 restless dead, 1 cave troll | 820 | 835 | -2 | -8 | 75 | 66 |

The first army still beats every ogre den, every goblin fort and every troll cave with one troll. A cave with two trolls
became a risk: the army loses 29 of 100 such battles, and one that wins has little left. Two giants with an ogre are far
too much for it, as they were.
The computer weighs guards by the same strength, and in 60 games on each world it took as many places of nobody by force
as before: 9.2 against 9.2 in the first ten turns on First Steps, 8.0 against 8.0 in random worlds, and 4.3 against 4.4
there in the ten after that.

All of this was measured before there were [critical hits](#critical-hits), captains who
[choose whom they fight](#captains-who-choose) and the mixed guards of the [first fights](#first-fights). With them 800
battles each still agree with the prices: ogres are worth 230, walking trees 232, cave trolls 244, marble guardians 243,
giants 326 and fire giants 338. In whole armies the side that has one of them wins 46 to 53 of 100. Swings hit as many as
before. These are the lairs as they are now, from 1,000 battles each:

| Lair | Guards | Strength | First army, 910 gold | With three more squads, 1,405 gold |
|---|---|---|---|---|
| Great Temple | 1 ogre, 1 goblin, 1 outlaw archer | 485 | wins always, 57 | always, 84 |
| Ogre den | 2 ogres, 1 goblin | 620 | 88%, 20 | always, 68 |
| Ogre den | 1 ogre, 1 goblin, 2 outlaw archers | 585 | always, 51 | always, 80 |
| Ogre den | 1 ogre, 2 goblins, 1 outlaw archer | 635 | always, 42 | always, 77 |
| Troll cave | 1 cave troll, 1 goblin, 2 outlaw archers | 605 | always, 45 | always, 78 |
| Troll cave | 1 cave troll, 2 goblins, 1 outlaw archer | 655 | 99%, 37 | always, 75 |
| Troll cave | 1 cave troll, 3 wolves | 600 | always, 40 | always, 79 |
| Giants' ring | 2 giants, 1 ogre | 865 | never, -56 | always, 35 |
| Giants' ring | 1 giant, 3 boars | 975 | 1%, -56 | always, 47 |
| Sunken crypt | 3 restless dead, 2 cave trolls | 840 | never, -29 | always, 51 |
| Sunken crypt | 2 ghosts, 1 restless dead, 1 cave troll | 835 | 24%, -14 | always, 65 |

### A breath

Nobody in the open set has a [breath](battles.md#the-breath-of-a-creature), so `covenant giants 800 breath` gives one to
the giant: 800 damage, 4.5 tiles long and 1.5 wide, half a second to draw breath, more than a second of steam, and then
a pause. All of that is **provisional**. The report compares the giant with it and without it, and says which of these
limits it breaks. The numbers were chosen with one set of dice. The table gives the lowest and the highest of that set
and three others:

| | Limit | Giant with a pause of 40 s, for 340 gold |
|---|---|---|
| What it is worth in mixed armies, off its price by | 10% | 2 to 4%, and 1 to 4% without it |
| Battles of 100 that it wins alone against an army of its price, and would not win without | 10 | 6 to 8.5, against shooters |
| Percent more of its health that it keeps there | 10 | 4 to 6.5, against riders |
| People without a scratch whom one breath kills, on the same level and not weak to its element | nobody | nobody |
| Friends among those who are hurt | 10% | 8 to 9% |
| People hurt by one breath | 16 | 14 to 16, and 4.3 on average |
| Time that the computer takes for a tick, with three of them on each side | 5% more | no more |
| Breaths in a battle, alone or in armies | at least 1 | 1.0 against infantry, 1.7 in armies |

- The pause decides, and not the damage. With 20 seconds, for 345 gold, it wins 85 of 100 battles against shooters
  instead of 56. That stays so with a damage of 500 or of 300 (200 battles each), probably because the blows that come
  after the breath fell whoever it has hurt. With a pause of 60 seconds more than a tenth of those who are hurt are
  friends, probably because most of its breaths come when the lines meet.
- It does not help against everybody. Against riders the giant keeps a little more of its health with a breath, but wins
  only 4 to 5 of 100 battles instead of 11. The army that it meets is as much stronger as its breath costs, and one
  breath hurts only three of them.
- Whoever is 20% weaker than others against its element can die of one with the highest roll without a scratch before,
  if they are as light as light infantry. That happens once in 140 to 500 breaths of the giant, and once in 100 of the
  toad below.
- One of eleven breaths is stopped, by a heavy stagger, by the death of the creature or by an order to walk.
- The first estimate counts six enemies for ten square tiles. In armies there are 4.3 people on the 6.75 of this breath,
  and one of twelve is a friend.
- What a breath adds depends on how somebody fights without it. The toad of the
  [example](../procedures/make-a-pack.md#a-creature-with-a-breath) hits fewer people with its blows than the giant. It
  is worth 295 with its breath and 268 without. Alone it wins 92 of 100 battles against shooters instead of 81, and
  against infantry it keeps 11% more of its health. The report says that both are too much. No other numbers that were
  tried keep to all limits (400 battles each). A damage of 500 to 700 changes little. With a pause of 50 seconds and a
  damage of 700 both are fine, but then a little more than a tenth of those who are hurt are friends.

## Cultures and races

What a [culture](factions.md#culture) and a second and third pick of a [race](factions.md#race) change has no price. So
all cultures have to be worth the same, and so do all races at the same number of picks. The balance report lets armies
worth 1,350 gold fight, drawn at random from the nine types: one side has the people in question, and the other the same
squads as they are in the unit files. The margin says how much better their army is, compared with the margin of an army
whose figures are all 10% better. CI fails when two cultures, or two peoples with three picks of one race, differ by
more than 2%.

These numbers come from 2,400 battles each, half of them with the sides swapped, and are right to about 0.1%. Those of
the medieval Europeans are from the time when their riders had 6 more armour instead of 4, and are now a little lower:

| Three picks of | without a culture | Celtic | Norse | Medieval European |
|---|---|---|---|---|
| humans | 3.1% | 4.7% | 4.6% | 5.0% |
| elves | 3.2% | 4.6% | 4.5% | 4.9% |
| dwarves | 3.2% | 4.7% | 4.8% | 4.9% |

Since the computer keeps its line and chooses whom it fights, three picks of humans, elves and dwarves are worth 3.4%,
3.1% and 3.0% in the 800 battles of the balance report, and Celtic, Norse and medieval European customs 2.3%, 2.2% and
1.1%. All of that is still within the 2% that CI allows between any two of them. What follows was measured before.

- **Cultures.** Alone Celtic and Norse customs are worth 1.8% each and medieval European ones 1.2%, in 800 battles. With
  6 more armour for riders it was 2.2%, but then heavy cavalry had more armour than heavy infantry, who should have the
  most. An army that brings only what its culture is good at gets more: infantry of the Norse 5.5%. The
  Celtic customs are worth 1.2 to 2.1% to every such army. Speed is worth next to nothing to the computer, which does
  not outmanoeuvre anybody: 10% more of it changes nothing for a whole army, and makes riders alone 1.8% worse. A player
  may get more out of it.
- **Races before further picks.** Three picks of elves used to be worth 1.6% less than humans, and three of dwarves 3.1%
  more. Now the shots of elves are only 4% lighter instead of 8%, and dwarves have 6% more health instead of 10%, and
  both are within 0.4% of humans. That holds for whole armies. With infantry alone elves are 4.6% better and dwarves 4%
  worse, and with riders alone elves are 4.6% worse and dwarves 2.1% better.
- **Riders of the elves** charge 15% harder than others since December 2026, because their light cavalry was worth 11%
  less than its price. Three picks of elves are worth 3.6% with that, and it was 3.0% in the same report. Humans are at
  2.8% and dwarves at 3.2%.
- **Further picks.** Two picks and a third race are worth 1.1 to 1.5%, three picks 3.1 to 3.2%, and one of each race
  0.2%.
- **Mixed peoples.** Whoever recruits elven infantry, elven archers and dwarven riders, the best that each race has,
  gets 3.1% without any further pick, as much as three picks give. The computer does not do that. Squads of three races
  keep only 80% of their experience, which this comparison leaves out.

```
dotnet run --project src/Covenant.Cli -c Release -- peoples 200
```

lets the computer play whole campaigns in random worlds, in which the two players are the same people but for their
culture or their races. They meet twice in every world and swap places. In 400 games for each row, chance alone often
makes a difference of 20:

| One of them | The other | won | lost | open |
|---|---|---|---|---|
| Celtic | medieval European | 189 | 191 | 20 |
| Celtic | Norse | 189 | 187 | 24 |
| medieval European | Norse | 189 | 192 | 19 |
| three picks of dwarves | three of humans | 178 | 196 | 26 |
| three picks of elves | three of humans | 192 | 185 | 23 |
| three picks of dwarves | one of each race | 195 | 174 | 31 |
| three picks of elves | one of each race | 200 | 170 | 30 |
| three picks of humans | one of each race | 195 | 174 | 31 |

- In these games no culture and no race is better than the others by more than chance allows. The rows of the cultures
  contain the creatures that follow only some of them, and the branches of troops that some of them prefer, too.
- Three picks of one race win 590 of these 1,200 games against one of each, and lose 518. In 900 games before the guards
  of nobody [grew stronger](#how-dangerous-the-wilderness-stays) it was 429 and 366, and 485 and 295 while the computer
  drew one of all versions of its troops at once. A people of three races has three versions of every conventional type,
  so fewer creatures and heroes joined it. Now it draws the race first.
- What is left of the lead does not come from the further picks: without what they change it was 445 and 349 of 900.
  Experience did not explain the old one either. When squads of three races kept all of theirs instead of 80%, one race
  won 487 games and lost 305, with the computer as it was before.
- Medieval Europeans were better than the Norse for a while: they won 422 of 800 games and lost 332. Since rivals
  [fill their army first](#the-computer-player) and the riders of medieval Europeans have 4 more armour instead of 6, it
  is 404 and 352. Celtic people and medieval Europeans were even all the time.
- Since buildings [take turns](#building-takes-time), all of this is as even as before. The nine rows of this report
  have 184 to 198 won games of 400, and 180 to 196 lost ones.
- Both sides of a game have the same faith, so they also have the same spells.

### Any two peoples

The rows above are fixed. `match` lets any two peoples meet, also those of a pack, like the Stilters of the Delta in
[make a pack](../procedures/make-a-pack.md#does-everybody-work). A people is a line in quotes: two elements, a culture,
three races with the leading one first, and `Shield` or `BothHands`, which can be left out. All of this is one command:

```
dotnet run --project src/Covenant.Cli -c Release -- match 400
  "base:order base:order base:medieval-european base:elf base:elf base:elf"
  "base:order base:order base:medieval-european base:dwarf base:dwarf base:dwarf"
```

Like `peoples`, it plays every world twice, with the same dice and with swapped places. It splits the games by the turn
on which they end, because a people can be strong early and weak late, and a single number would hide that. A game that
nobody has won by turn 60 is open and belongs to neither side. This is what the two above did in 400 games:

| Ends on turn | games | three picks of elves won | three picks of dwarves won | share of the elves |
|---|---|---|---|---|
| 1 to 20 | 60 | 25 | 35 | 41.7% +- 12.3 |
| 21 to 40 | 271 | 130 | 141 | 48.0% +- 6.0 |
| 41 to 60 | 57 | 26 | 31 | 45.6% +- 12.8 |
| all of these | 388 | 181 | 207 | 46.6% +- 5.0 |

- In 19 of 20 cases the true share is no farther away than the number behind it. All four rows have 50% within that, so
  these games show no difference between the two.
- In 400 games chance alone moves the share of all of them by up to 5 points, so a smaller difference stays hidden. The
  short and the long games are few, so their rows only show large ones. Four times as many games halve the number behind
  the share.
- `from=1000` plays in other worlds, so several runs can be added up, as long as none of them repeats a world. 400 games
  use 200 of them and take about six minutes on GitHub.
- `match every` lets every faith play once in every culture. It finds what does not work, and a single game for each
  says nothing about who is stronger.

## Shields and both hands

The [choice between shields and both hands](equipment.md#shields-or-both-hands) has no price either, so both have to be
worth the same. The balance report measures how much gold the infantry is worth with each of them:

| | Price | Both hands | Shields |
|---|---|---|---|
| Light infantry | 110 | 109 | 110 |
| Skirmishers | 150 | 149 | 157 |
| Heavy infantry | 300 | 302 | 276 |

- A whole army, drawn from all nine types, is 0.4% better if its infantry has shields. These numbers come from 800
  battles each. CI fails when it is more than 2%, or when troops with shields are worth 10% more or less than they cost.
- In whole campaigns both are even. `peoples 400` lets Order and Chaos take turns in who has shields, because nobody can
  meet their own people. Whoever has them wins 179 games and loses 185, and 36 stay open. Before the last changes of
  prices it was 753 and 717 in 1,600 games.
- One point more or less damage changes little. With 13% less damage of blows an army behind shields is 1.6% better,
  with 15% it is 1.2%, and with 17% still 0.9%, from 4,800 battles each. So there is no reason to change the 15%.
- The computer does not choose. A rival has whichever way to fight somebody picked for it, or chance.

## Better weapons

Better weapons, armour, bows and arrows count for the strength of an army by what they add to it: half of all that is
added to the damage, and half of how much longer a squad lives with its armour. Each kind only counts for the share of
the damage that it betters. Whoever only rides does nothing with a better aim. Whoever has arrows for a whole battle
does nearly all of the damage with them, so a better knife hardly counts there. Whoever charges or throws first strikes
less of the time than others, and only gets half as much out of better blows. More range counts half as much as more
damage, and more arrows only for those who would run out of them. That gives, in percent of what a squad is worth:

| All steps together | Weaponsmith | Armourer | Bowyer | Fletcher | All four |
|---|---|---|---|---|---|
| Light infantry | 7, 14, 20 | 5, 9, 13 | | | 12, 24, 37 |
| Skirmishers | 3, 6, 8 | 4, 8, 12 | 2, 3, 5 | 4, 8, 12 | 13, 26, 39 |
| Heavy infantry | 7, 14, 20 | 3, 6, 9 | | | 11, 21, 31 |
| Light cavalry | 3, 6, 9 | 4, 8, 12 | | | 8, 15, 23 |
| Mounted archers | 0, 0, 1 | 5, 9, 13 | 8, 15, 21 | 7, 13, 19 | 19, 38, 57 |
| Heavy cavalry | 3, 6, 8 | 3, 6, 9 | | | 6, 12, 18 |
| Archers | 0, 0, 1 | 5, 10, 14 | 7, 14, 20 | 7, 13, 19 | 19, 38, 57 |
| Armoured archers | 0, 0, 1 | 3, 7, 10 | 7, 14, 20 | 7, 13, 19 | 18, 35, 51 |
| Rangers | 0, 0, 1 | 4, 8, 12 | 6, 10, 12 | 7, 13, 19 | 18, 32, 46 |

The formula comes from battles. For every type of troops, 1,600 of them say how much more it is worth in an army when it
has two steps of one kind and nobody else has any. A few percent are luck:

| +2 makes it worth more by | Weapons | Armour | Bows | Arrows |
|---|---|---|---|---|
| Light infantry | 11% | 7% | | |
| Skirmishers | 6% | 9% | 7% | 9% |
| Heavy infantry | 17% | 3% | | |
| Light cavalry | 5% | 16% | | |
| Mounted archers | 1% | 8% | 16% | 18% |
| Heavy cavalry | 7% | 8% | | |
| Archers | 0% | 9% | 12% | 13% |
| Armoured archers | 2% | 4% | 17% | 21% |
| Rangers | 1% | 7% | 10% | 15% |

So a Weaponsmith is there for infantry, and archers have next to nothing of better weapons at their side. Before that the
formula let a weapon count for twice as much and a bow for three quarters. The balance report found that. It lets whole
armies in which everybody has the same step fight armies with plain things, in 800 battles each, and then armies whose
health and damage are higher by just what the strength counts:

| Everybody has | Counts for the strength | An army that much better leads by | They lead by |
|---|---|---|---|
| weapons +1, +2, +3 | 2.7%, 5.2%, 7.7% | 3.6%, 6.6%, 8.6% | 3.4%, 6.1%, 7.8% |
| armour | 4.1%, 8.0%, 11.7% | 5.5%, 8.8%, 11.0% | 5.4%, 8.9%, 11.0% |
| bows | 3.3%, 6.2%, 8.7% | 4.7%, 7.6%, 9.3% | 4.2%, 6.7%, 8.2% |
| arrows | 3.5%, 6.9%, 10.0% | 5.0%, 8.1%, 10.1% | 5.0%, 8.0%, 9.7% |
| all of it | 13.8%, 26.9%, 39.8% | 11.8%, 15.5%, 17.7% | 11.7%, 15.5%, 17.7% |

A lead is measured against that of an army that is 10% better, and grows ever more slowly, because a small edge wins most
battles already. So only the last two columns can be compared. CI fails when they are more than 2% apart.

### Workshops

A computer builds a [workshop](equipment.md#workshops) once its leading army has eight squads and the workshop is worth
its price for them. `buildings 400` says when that is, in 400 games between equals on each world, right before champions
[could be dead](#the-fallen) and had [abilities](#champions-with-abilities), and with both:

| | First Steps, before | now | random worlds, before | now |
|---|---|---|---|---|
| players who ever have a workshop | 52 of 100 | 66 | 52 | 59 |
| the first one stands by turn, in the middle | 25 | 25 | 22 | 22 |
| games of those that last 40 turns in which somebody has a Weaponsmith | 68 of 100 | 71 | 68 | 66 |
| an Armourer | 75 | 85 | 80 | 72 |
| a Bowyer | 54 | 55 | 53 | 53 |
| a Fletcher | 49 | 43 | 51 | 48 |
| squads that workshops equip for one player | 4.8 | 7.3 | 3.5 | 4.9 |
| of all their steps, weapons, armour, bows and arrows | 27%, 45%, 14%, 11% | 27%, 51%, 11%, 8% | 21%, 45%, 17%, 15% | 26%, 47%, 13%, 11% |
| squads that wear something better on turn 40, of all who could | 53% | 57% | 48% | 55% |

More players have one now, most likely because [games last longer](#whole-campaigns). It comes as early as before,
although a temple for the dead is built first.

Nobody has to have any. In 800 games computers who never build one win 324 and lose 339 against the usual ones
(`opponents 400 workshopsAfter=99`), and it was 373 and 372 before.

All that follows about workshops was measured before champions could be dead and had abilities. It is much worse to build
them too soon. Whoever wants a workshop before anything else won 301 and lost 440
(`opponents 400 workshopsAfter=1,workshopWorth=90000`).

It does not decide much either what somebody does without. For each row one of two equal computers has that handicap, in
the same 400 games in random worlds:

| The one with the handicap | won | lost |
|---|---|---|
| has nothing different | 192 | 186 |
| never builds a workshop | 190 | 198 |
| never builds a Weaponsmith | 192 | 186 |
| never builds an Armourer | 196 | 186 |
| never builds a Bowyer | 189 | 188 |
| never builds a Fletcher | 189 | 187 |
| never finds a set | 174 | 201 |
| builds nothing in the guild of the warriors | 206 | 185 |
| builds nothing in the guild of the thieves | 185 | 193 |
| builds nothing new at all | 201 | 184 |

So no kind of them is a must. 400 games only show differences of more than about seven games in a hundred, and found sets
come the closest to it.

Whole campaigns went as they did with smiths. In 1,600 games on First Steps Order won 840 and Chaos 609, and with smiths
it was 802 and 642. In random worlds it was 897 and 629 instead of 863 and 678. As many stayed open, 151 and 74 instead of
156 and 59. Workshops equipped 5.0 and 3.3 squads for each player there, and smiths equipped 4.4 and 2.1.

How much a computer thinks of better squads is `workshopWorth`. They need no more followers and goods than others, so it
counts what they gain two and a half times. That was chosen among these, before people
[defended their homes](#villages-and-towns), from 400 games on each world for every row:

| What they gain counts | players with a workshop, First Steps and random | those with workshops won and lost against those without |
|---|---|---|
| 1.75 times | 4, 3 of 100 | 376 and 392 |
| 2.25 times | 19, 16 | 380 and 385 |
| **2.5 times** | 31, 30 | 380 and 388 |
| 3 times | 56, 51 | 381 and 380 |

- So it does not matter for who wins. With 1.75 times hardly any rival had a workshop, and only 2 of 71 long games in
  random worlds saw an Armourer. With 2.5 times computers equipped 2.2 and 1.5 squads in a game, about as many as with
  smiths then.
- Since people defend their homes, everybody hires half as many squads again, and workshops are worth it for more of
  them. With twice what they gain, 22 and 19 of 100 players had a workshop, and those with workshops won 385 and lost
  361, which chance allows.
- Steps that are half as good again, with 1.75 times, gave 34 of 100 players a workshop and changed nothing about who
  wins either: 395 and 380. So the steps stay as they are.
- The third step of a workshop is for very large armies and very long games. Of 1,600 computer players no more than 14
  ever have one now.
- What a workshop does for an army grows with the army, and its price does not. The first Weaponsmith and the hall that
  it needs cost 175 gold, and 2 armaments every turn, and make an army of all types 3% stronger, and one of infantry 7%.
  So it is for a dozen squads who can use it, and not for six.

### Before the workshops

What follows was measured before there were workshops. One step of anything gave 5% more damage and 5 more armour then,
so a set counted for a third of what it does now, and smiths of the smithing district made everything at once.

In campaigns one player finds 1.3 sets by turn 20 on First Steps and 1.7 in random worlds, and 1.5 and 1.9 in a whole
game, from 200 games each. Nobody wins more games because of them, as far as 200 games can tell. They would show a
difference of ten games in a hundred, but not one of five:

- A player who never finds any wins 96 and loses 84 of 200 games against one who finds 2.0.
- With sets, Order wins 99 and Chaos 79 of 200 games on First Steps, and without any it is 103 and 77. In random worlds
  it is 101 and 72 with them, and 102 and 71 without. The middle of the games ends on the same turn, give or take one.

The computer takes a set as it comes, like a player who changes nothing. It does not look for lairs because of them,
since nobody knows where they are.

Smiths and [merchants](equipment.md#sets-from-merchants) sold the same for gold. In 400 games for
each row of the campaigns report, one player had 1.6 squads equipped by smiths on First Steps and 1.1 in random worlds,
and bought 0.6 and 0.3 sets from merchants. On turn 40, 27% and 26% of all squads that could wear something better did,
and only 8% and 9% where nobody had smiths. That row ended on the same turns, 27 and 29 in the middle of the games, and
Order and Chaos won as often: 214 and 165 on First Steps with smiths and 212 and 166 without, 224 and 162 and 227 and 162
in random worlds.

- Before the computer came back to smiths who were close, they equipped only 0.9 and 0.4 of its squads in 200 games
  each. An army that wins is seldom at home.
- When a merchant asked 30 gold for every step, and the computer only paid a quarter more than smiths would ask, it bought
  0.06 and 0.07 sets. Now it is 25 gold, and it pays up to half more, because smiths are not everywhere and keep the army
  for a day.

Nobody has to buy any of it. Whoever never does, `gearAfter=99` in the report of the
[computer player](#the-computer-player), won 388 of 800 games and lost 381 against somebody who does. Prices hardly
matter for that: when smiths asked four fifths of today, it was 377 and 391, and with half of it 379 and 393. So better
weapons are one good use for gold among others. They are worth the most to a large army: if all of 12 squads have +1,
that counts like half a squad more, but needs nothing every turn.

## Enchanted weapons and armour

An [Enchanter](equipment.md#enchanting) puts magic into each kind of things for itself. How much stronger that makes an
army follows from the numbers of the rules. The balance report checks it like [better weapons](#better-weapons), in 800
battles for every number, with an army of Chaos against others who resist nothing. It measures them once without spells,
and once with a champion on both sides who casts those of Air:

| Everybody has | Counts for the strength | An army that much better leads by | They lead by | They lead by, with spells |
|---|---|---|---|---|
| weapons +3 | 6.2% | 7.6% | 6.6% | 5.5% |
| armour +3 | 1.1% | 1.6% | 0.0% | 3.2% |
| bows +3 | 3.9% | 5.3% | 5.8% | 4.4% |
| arrows +3 | 3.9% | 5.3% | 5.8% | 4.4% |
| all of it +1 | 5.1% | 6.4% | 6.5% | 6.6% |
| all of it +2 | 10.1% | 10.0% | 9.6% | 9.7% |
| all of it +3 | 14.9% | 12.2% | 11.6% | 11.5% |

CI fails when both are more than 2% away from what they count for. A single step of one kind is less than what luck does
to these battles, so only the third one stands there. Everything enchanted once costs up to 3% of what a squad is worth,
and everything well made once 8%, which counts for 13.8%. So for the same gold both add as much to the strength.

When the Enchanter came, all four kinds together did what one [consecration](#before-the-enchanter) in a temple had done:
4% more damage of the faith and 5% less harm from spells with every step. A test plays the same battles with the old
numbers and finds not one blow that differs. But a temple brings back the dead and makes crystal anyway, and an Enchanter
does nothing else. No computer ever built one. So twice and three times the effect were tried as well, in the same 400
games on each world:

| | as consecration | twice | **three times** |
|---|---|---|---|
| players who ever have an Enchanter, First Steps and random | 0, 0 of 100 | 0, 0 | 2.6, 1.5 |
| games of those that last 40 turns in which somebody has one | 0 of 173, 0 of 149 | 0 of 176, 0 of 141 | 20 of 179, 12 of 133 |
| in which somebody has the Mages' tower II for it | 0, 0 | 2, 2 | 33, 23 |
| whoever always wants an Enchanter won and lost | 186 and 192 | 189 and 187 | 192 and 187 |
| the games in which they got one | won 55, lost 16 | 51, 17 | 51, 22 |
| the same games with that gold for something else | won 49, lost 22 | 48, 25 | 52, 22 |

- The first three rows are from `buildings 400`, and the others from `handicaps 400 only=always` in 400 random worlds. For
  twice the effect both had `with:blessing.weapon.change.blows=400,blessing.armour.change.resistance=1000`, a comma and
  `blessing.bow.change.shots=200,blessing.arrows.change.shots=200`, and for three times it was 600, 1500 and 300.
- Whoever can pay for an Enchanter is winning already: the usual computers build theirs on turn 51, in the middle. So
  only the last two rows together say what it is worth. The same gold in squads and other buildings wins as many of these
  games, as far as so few can tell. That is so with each of the three.
- With three times the effect one in ten long games has an Enchanter. So every step does that much now, and it does it in
  enchanted sets from lairs and merchants as well.
- Nobody of 1,600 players ever had an Enchanter III or a Mages' tower III, and only six had an Enchanter II. Whoever has
  an Enchanter pays it four times out of five for weapons, and never for armour. Enchanted armour only helps against
  spells, and computers think little of that.

So in whole campaigns there is hardly any magic in weapons now, where a temple did it on the way before. 400 games on each
world of the campaigns report, before the Enchanter and now:

| | First Steps, before | now | random worlds, before | now |
|---|---|---|---|---|
| squads for whom a temple or an Enchanter works, for one player | 5.5 | 0.1 | 3.4 | 0.0 |
| squads that workshops equip | 5.0 | 4.9 | 3.8 | 3.5 |
| squads that wear something better on turn 40, of all who could | 60% | 48% | 56% | 43% |
| half of the games end by turn | 38 | 38 | 36 | 35 |
| Order wins, Chaos wins | 173, 195 | 160, 206 | 184, 192 | 189, 191 |
| still open on turn 60 | 32 | 34 | 24 | 20 |

So Chaos won 52 of 100 decided games before and wins 53 now, which chance allows. A careful
[beginner](#a-beginner-on-every-level) on the normal level, who enchants nothing, wins 61 and loses 192 of 400 random
worlds, and won 56 and lost 192 before (`beginner 400`, and now only that level, with `income=5500,home=8000`).

In one row of the handicaps report one of two equal computers goes without something, in the same 400 random worlds. With
the numbers of consecration, before and after the Enchanter came:

| The one with the handicap | won and lost before | after |
|---|---|---|
| Nothing different | 189 and 187 | 182 and 193 |
| Finds no sets | 171 and 206 | 160 and 218 |
| Has no workshops | 193 and 180 | 196 and 187 |
| Never builds a Weaponsmith | 192 and 187 | 187 and 191 |
| Never builds an Armourer | 181 and 194 | 179 and 197 |
| Never builds a Bowyer | 190 and 186 | 190 and 188 |
| Never builds a Fletcher | 190 and 186 | 184 and 190 |
| Consecrates nothing, and now has no Enchanter | 186 and 189 | 182 and 193 |
| Builds nothing in the guild of the warriors | 217 and 173 | 212 and 174 |
| Builds nothing in the guild of the thieves | 197 and 179 | 180 and 184 |
| Builds no temples | 190 and 180 | 178 and 198 |

All rows play the same worlds, so they share the same luck. A row has to be compared with the first one, and not with
one half. The numbers before of the last three rows, about guilds and temples, come from main 35311e02, with the same
rules. With three times the effect whoever has nothing different won 193 and lost 187, and without an Enchanter 194 and
185.

The opponents report has a computer with one other number play against the usual one, 400 games on each world:

| Won and lost, First Steps and random | before the Enchanter | as consecration | three times |
|---|---|---|---|
| builds no workshops, `workshopsAfter=99` | 188 and 185, 195 and 176 | 182 and 183, 198 and 186 | 180 and 184, 197 and 181 |
| pays for no gear, `gearAfter=99` | 165 and 202, 182 and 182 | 169 and 199, 176 and 193 | 161 and 199, 185 and 184 |
| always wants magic, `enchantingWorth=1000000` | | 175 and 199, 186 and 192 | 171 and 194, 192 and 187 |

So whoever always wants an Enchanter wins 49 of 100 decided games now: it is neither a mistake nor a must.

### Before the Enchanter

Until December 2026 [temples](settlements.md#temples-bring-back-the-dead) consecrated everything that a squad carries at
once. Each step gave blows, throws and shots 4% more damage of the faith, spared 5% of the harm of spells, and counted
1.3% for the strength of an army. All of it +1, +2 and +3 led by 2.5%, 4.6% and 6.5%, and an army that much better by
2.2%, 4.0% and 5.3%. It cost 3% of the squad for each step, because it had cost a twentieth and counted for 2.25% before,
and then CI failed: an army that much better than +2 led by 6.7%.

In 400 games on each world of the campaigns report, one player had 2.1 squads consecrated on First Steps and 1.2 in
random worlds. On turn 40, 35% and 31% of all squads that could wear something better did, and 27% and 26% before there
were temples. The games end on the same turns as before, 27 and 29 in the middle, and Order and Chaos won 214 and 167 of
them on First Steps, and 217 and 174 in random worlds.

In whole games nobody won more or less because of smiths or temples before there were [workshops](#workshops), as far as
1600 random worlds can tell. The handicaps report lets one of two equal computers go without them, and in one row
nothing is different at all:

| The one with the handicap | Won | Lost |
|---|---|---|
| Nothing different | 816 | 718 |
| Has no smiths | 824 | 717 |
| Consecrates nothing | 823 | 715 |

All rows play the same worlds, so they share the same luck, and here it favours whoever has the handicap. So a row has
to be compared with the first one, and not with one half: otherwise it would look as if smiths and temples did harm. A
difference of five games in a hundred would show.

A computer had 1.3 squads consecrated in each of these games. When it asked a temple only on days on which its army
stayed anyway, that was 0.4, and whoever consecrated nothing won 814 games and lost 720. So the days that it spends
there do not show either, and it goes on asking whenever the army stands there.

## Spells

The mana of a spell is the gold that one cast of it is worth. The same report measures it: two equal armies fight, and
the champion of one side has the mana for one spell. The margin says what that is worth. CI fails unless

- every spell is worth its mana, give or take 20%,
- all that the faiths know with the same library is worth the same, give or take 20%.

The second spell of a battle is worth about two thirds of the first, because the fight is half decided by then, and it
goes on like that. So all the mana of a mage is worth less than the spells that it pays for: about 131 gold without
any library, and 153, 173 and 191 gold with the library, the larger and the great one. The faith that gets the least is
14 to 20% below the one that gets the most.

Most spells cost 60 mana, those of the great library 90 or more. That is on purpose: a mage has 180 mana, and 60 more
from each library. A spell of 65 mana leaves over so much that a faith full of them gets a fifth less than the others.

Until December 2026 every champion cast, and all but the mage had 120 mana. Since then only mages do, and the report
measures all of this with their mana. What a single spell is worth is the same to the gold. But without a library a mage
knows one spell, and now it is cast three times instead of twice. To heal the same squads again helps less than another
bolt, so Life got 118 gold out of its mana there and Air 150, which is too little. Now Soothe heals by 2,500 instead of
2,200. That was worth 63 gold for one cast instead of 61, and 126 for three. In the last run it was 71 and 129.

Order and Chaos kept their spells, but three of Chaos cost something else now. Since the computer hurries its squads
before they meet the enemy, and slows those who come, Rush and Panic are worth more: 75 mana instead of 65 and 70. Rust
costs 60 instead of 65.

When armies began to stay together, half of all spells were worth too much or too little by more than 20%. What
strengthens a squad for a time is worth more now, because everybody fights at once. All kept their mana, and 29 of them
do something else for it: Kindle, Frenzy and Swift Wind add 63%, 65% and 45% damage instead of 90%, 80% and 60%, Stand
Firm gives 28 armour instead of 55, Spring Rain heals 1,450 instead of 2,400, Storm hurts by 2,000 instead of 2,450, and
Fire Burst by 3,200 instead of 2,250. The numbers of all of them are in `content/base/spells.json`.

When captains began to choose whom they fight, 27 of the 48 spells changed, and again all kept their mana. Most of what
slows an enemy was worth more than before, and most of what strengthens a squad or hurts one enemy was worth less. The
report does not say why. So Bind takes 10% of the damage instead of 60%, and Mud takes 10 armour instead of 18. Frenzy
adds 100% damage instead of 65%, and Stand Firm gives 46 armour instead of 28. Sky Bolt, Flame and Boulder hurt by about
an eighth more. Quake, Flood, Plague, Thorns, Tremor, Squall and Grave Hands hurt less.

When armies began to [stand closer to each other](battles.md#battlefields), Shelter and Fair Wind changed. Storm hurts
by 1,950 instead of 2,080, because Air got a fifth more out of its mana than Death and Chaos together. With the first
library Fire got a fifth more than Death, Life and Earth. So Fire Burst hurts by 3,200 instead of 3,320, Rot by 1,200
instead of 1,040 and Wither by 2,600 instead of 2,440. Roots takes 36 armour instead of 30, and Harden gives 115 instead
of 105.

Since champions who are hurt badly [draw back](#the-fallen), a single cast of nearly every spell is worth 2 to 5 gold
less, but all the mana of a mage is worth the same to one or two gold. Four spells that hurt were at the lower end
already: Sky Bolt was worth 45 gold, Flame 47 and Fire Burst 46 for 60 mana, and Storm 87 for 110. That is less than
four fifths. So the first three cost 55 mana now, and Storm 105. More damage instead would have given Air over a fifth
more out of all its mana than Life and Earth, which it nearly gets already: 171 and 138 gold with the first library.
Whole campaigns, beginners and the fallen were measured right before that.

**Since captains [end their line sooner](#what-captains-miss)**, one cast of five spells was worth 20 to 27% less than its
mana. Seven spells changed for that. What one cast is worth comes from 400 battles with `spells 400`, give or take 3 gold,
and in the last column from 300 with `balance`, give or take 4:

| | does now | did | mana | worth before | with those captains | now | now, `balance` |
|---|---|---|---|---|---|---|---|
| Sky Bolt | 3,800 damage | 3,160 | 65, was 55 | 45 | 40 | 57 | 59 |
| Swift Wind | 60% more damage | 45% | 60 | 52 | 46 | 61 | 64 |
| Fair Wind | 20 armour | 17 | 60 | 54 | 46 | 58 | 57 |
| Rush | 30% more damage | 26% | 75 | 64 | 59 | 73 | 77 |
| Kindle | 80% more damage | 70% | 60 | 57 | 48 | 59 | 59 |
| Boulder | 3,000 damage | 2,700 | 60 | 57 | 50 | 53 | 51 |
| Fire Burst | 3,000 damage | 3,200 | 55 | 45 | 57 | 52 | 53 |

- Sky Bolt could not simply hurt more. One alone is worth 40 gold, but three in one battle 143. So Air already got the
  most out of its mana. With 3,400 damage for 55 mana, Air and Earth got 23% less than Air with the larger library, and
  with 50 mana 27% less, because 300 mana then pay for six bolts instead of five. One heavy bolt is worth more than its
  share, so now there are fewer and heavier ones: two without a library and not three. There Air gets 122 now, the least
  of all faiths, and got 143.
- With the first library Life and Earth got 139 gold out of their mana, and Fire and Water 175. Neither of them knows any
  of the first five. The new captains had made a cast of Boulder worth less and one of Fire Burst worth more. So Boulder
  hurts more now and Fire Burst less, and it is 143 and 172.
- To strengthen Swift Wind and Fair Wind moves no faith, because the computer hardly ever casts them while it has a bolt.
- The faith that gets the least is now 14, 17, 17 and 19% below the one that gets the most, without a library and with
  each of the three. With `balance` it is 15, 18, 17 and 20%. So there is no room left with the great library, where Air
  gets 213 and Earth 172.
- Four spells that did not change are worth 18 to 20% less than their mana: Wild Bolt, Smite, Tremor and Bind.

Since captains [ride around the wall](#when-the-ride-around-pays), the mana of all faiths is worth 1 to 4 gold more, and
that of Earth with the great library only 1. That made it 20.3% less than Air and Fire with `balance`, 173 gold and 217.
So Quake hurts by 1,960 instead of 1,920, which makes it 174. Bind fell from 45 gold to 43 for 55 mana, so it takes 15% of
the damage instead of 10%, and is worth 48.

Since [armoured archers](#armoured-archers-alone) are softer and shoot better, Fear was worth only 45 gold for 60 mana.
Now it takes 55% of the damage instead of 50%, and is worth 54. Air and Fire gets 221 gold out of its mana with the great
library, and Earth got 176, which is 20.4% less. More damage for Quake did not help, 177 with 2,060 from 250 battles,
and a Boulder of 3,200 neither. A quicker cast does. So Quake takes 3.4 seconds now instead of 4 and hurts by 1,860
instead of 1,960. One cast is worth 103 gold for 90 mana, and Earth gets 181.

What that changes for the first army, from 160 battles for each group of [guards](#first-fights), with a mage who has
360 mana for nothing but Quake:

| | guards of a dangerous lair, 59% | of a temple, 49% | of a village, 92% |
|---|---|---|---|
| the mage is yours, without magic | wins 100, loses 30% | 100, 19% | 92, 70% |
| with the Quake of before | 100, 16% | 100, 10% | 100, 37% |
| with that of now | 100, 16% | 100, 9% | 100, 34% |
| the mage is theirs, without magic | 100, 50% | 100, 30% | 15, 66% |
| with the Quake of before | 31, 77% | 34, 72% | 0, 60% |
| with that of now | 23, 77% | 31, 72% | 0, 59% |

No guards of nobody have such a mage. Only a rival with a great library has one.

To stay within a few minutes, the report leaves out some things:

- Every spell is measured once, not again for each faith, and what a faith knows is measured with fewer battles than a
  unit. That is wrong by 2 or 3 gold.
- One champion of level 1 casts for all faiths, who has the body of a captain and the mana of a mage. A real mage is
  easier to kill. Higher levels, and two casters in one army, are not measured.
- The computer casts on both sides. It rarely casts some spells while it has others, above all Gust, Swift Wind, Squall,
  Chill and Shelter, because at that moment another one does more for its mana. Alone each of them is worth its mana.

The armies of the report resist nothing. Since armour no longer helps against spells, those that hurt do a fifth less
than they did before, so that they are still worth their mana. Order and Chaos resist each other's spells 20% less, so
between them a spell that hurts does a fifth more than the report counts.

## Champions with abilities

```
dotnet run --project src/Covenant.Cli -c Release -- abilities 400
```

measures what the [abilities](battles.md#abilities) of champions are worth, like the cast of a [spell](#spells): two equal
armies fight, captains lead both of them, and the champion of one side has an ability, or all that he has together. Nobody
has mana. "Used" is in how many of 100 battles somebody used it, "helped" how many squads that reached, with the
champion, and "after" when that was. From 400 battles for each row:

| Ability | Counts for | Worth in gold | Used | Helped | After |
|---|---|---|---|---|---|
| Heavy Blows, of a captain or warrior | 70 | 67, give or take 2 | 100 | 1.0 | 5 s |
| Heavy Blows, of a warlord | 70 | 74, 2 | 100 | 1.0 | 5 s |
| Stand Together, of a captain or warrior | 70 | 58, 3 | 100 | 4.8 | 4 s |
| Stand Together, of a warlord | 70 | 69, 3 | 100 | 4.8 | 4 s |
| Leads From the Front, of a captain or warrior | 34 | 35, 2 | by itself | | |
| Leads From the Front, of a warlord | 34 | 36, 3 | by itself | | |
| Hide | 45 | 49, 4 | 100 | 1.0 | 1 s |
| Ward | 45 | 50, 3 | by itself | | |
| all three of a captain or warrior | 174 | 125, 2 | 200 | 2.9 | 5 s |
| all three of a warlord | 174 | 135, 2 | 200 | 2.9 | 5 s |

The report fails when an ability is more than 20% and more than 5 gold away from what it counts for. **Provisional**: one
that a champion uses should be worth 30 to 70 gold, so about as much as one cast, and one that works by itself 25 to 50.
Captains should use the first kind in at least nine of ten battles. This is since champions who are hurt badly
[draw back](#the-fallen). Before, Heavy Blows and Stand Together were worth 3 to 5 gold more, because champions fought
to the end.

- At first Heavy Blows only hit more enemies, for 8 s, and that was worth 9 gold. Captains found a use for it in half of
  the battles, because seldom more than one other enemy stands within reach of a sword. More enemies, a wider swing or
  15 s brought it to 21 gold at most. Only with more damage for each blow is it worth the click.
- On [closer fields](battles.md#battlefields) all three of a captain were worth 96 gold together, less than the spells
  that he had cast before. An army that was [badly hurt](#first-fights) and [beginners](#a-beginner-on-every-level) felt
  it. So now Heavy Blows does twice the damage instead of half as much again, Stand Together reaches 8 tiles instead of
  5, and Leads From the Front adds 40% instead of 25%. That was 43, 49 and 21 gold.
- Captains used to wait until an ability was worth 90% of what it is on average. A small or a hurt army never got there.
  Now half of it is enough. Stand Together helps as much as before for it: 51 gold instead of 49.
- Since captains [end their line sooner](#what-captains-miss), a rogue hides in time for the first blows. Hide was worth
  40 gold before, Ward 37, and Stand Together of a captain 64. Since captains [ride around the
  wall](#when-the-ride-around-pays) Hide and Ward are worth 49 and 50 instead of 45 and 46. So they count for 45 now,
  and it was 40.
- What the three abilities of a warrior are worth together is a quarter less than their sum. So three quarters of what
  they count for go into the [strength](#strength) of an army.
- [No price](#how-far-levels-reach) counts any of this.

An ability that helps can still do harm at the wrong time. See what Stand Together did to
[a side that has to run](#what-a-retreat-saves).

### Abilities on the map

```
dotnet run --project src/Covenant.Cli -c Release -- deeds 400
```

lets two computer players play whole games in random worlds up to turn 60, and counts what their rogues
[steal and damage](world.md#deeds-of-rogues). In the last column only one side does so. 400 games stand behind each row,
and 100 behind the first one. So the last column is right to 5 of 100 games, and in the first row to 10:

| Rogues of a computer | deeds that a realm suffers in 20 turns | thefts from lairs in 20 turns | gold that a rogue brings in a turn | games won, of 100 decided ones |
|---|---|---|---|---|
| only do what is in reach by chance | 0.03 | 0.08 | 0.6 | 57 |
| go where they can do it on the same day | 0.34 | 1.59 | 19.5 | 47 |
| the same, but not to a lair that their army clears soon | 0.39 | 0.58 | 10.9 | 49 |
| the same, and for two days to a rival | 0.56 | 0.60 | 10.5 | 48 |
| **the same, and no more than 60 gold out of a lair** | 0.59 | 0.59 | 2.9 | 48 |

**Provisional**: a rogue who does nothing but steal should bring 5 to 20 gold in a turn, so that a price of 250 comes back
in half a game, and whoever uses all of this should win 47 to 60 of 100 games. The rogues of a computer bring less,
because they stay with their army most of the time.

- For computers, deeds are worth about what they cost. While a rogue is away, the army lacks a strong squad. Gold from a
  lair that the army would have cleared anyway was no gain at all, and only made games two turns longer.
- Between two computers they stay rare. Two of three realms have a rogue at some time, but seldom one of a rival's
  places within two days of it. In the worst 20 turns a realm suffered 3 deeds in one of ten games, and 7 at most, which
  is as often as three turns on watch allow.
- A realm loses less than 1% of what its places make by all that.
- After 14 of 1,683 deeds the rogue fell before their next turn began. Computers send nobody where an enemy could get
  them.
- Half of all games ended by turn 31, and by turn 30 without deeds.
- Since people [defend their homes](#villages-and-towns) it is turn 36 and 35, and nothing else has changed: a realm
  suffers 0.7 deeds in 20 turns, a rogue brings 2.8 gold in a turn, and the side that alone does deeds wins 50 of 100
  decided games. A rogue who is led by hand brings 18 gold in a turn and 460 in a game, and that side wins 38 of 100. The
  side that alone heals its army with mana wins 52.

A player can send a rogue out only to steal. With `led` both sides begin with one rogue more, and one side does that:
they always go to the lair or the place of a rival that brings the most gold for each day, as far as the player knows
them, and rest only when they are hurt too badly. 400 games stand behind each row, always in the same worlds:

| What a rogue takes out of a lair | gold in a turn | gold in a game | games won, of 100 decided ones |
|---|---|---|---|
| a third of what is there | 49 | 1,200 | 43 |
| a third, 150 gold at most | 32 | 770 | 40 |
| a third, 100 gold at most | 26 | 620 | 40 |
| **a third, 60 gold at most** | 19 | 440 | 42 |
| a fifth | 32 | 760 | 41 |
| a tenth | 16 | 370 | 41 |

- Without a limit such a rogue brought a quarter of what all places of the realm make together, because strong
  lairs can hold more than 2,000 gold. With 60 gold they pay back their price in about 14 turns.
- Whoever does nothing else with a rogue wins less often than whoever keeps them in the army. So it is worth a detour,
  and not a way to live.
- They live for 24 turns on average and fall in two of three games, because they do not look out for armies. 2 of 9 tries
  fail.

With `tending` one side heals its army with the mana that its mages have left, and the other does not. Whoever does it
begins 3.2 of 100 turns with a tenth or more of the health of such an army missing, and the others 5.0. In two times 400
games they won 48 of 100 decided ones, so nobody wins by it.

## Skills

```
dotnet run --project src/Covenant.Cli -c Release -- skills 400 duels
```

measures the [skills](world.md#heroes) of champions. No skill should always be the best choice, and none should never be
it. With `duels` two equal armies fight, and the captain of one side, who is of level 3, knows a skill. Nobody casts there
or uses an [ability](#champions-with-abilities). The numbers say how much more army that is worth, in percent, with one,
two and three ranks. 400 battles stand behind each:

| Squads, and how many of them can shoot | Archery | Fighting | Protection |
|---|---|---|---|
| 4, none | nothing | 6, 9, 11 | 6, 11, 14 |
| 4, two | 7, 10, 11 | 8, 13, 15 | 5, 8, 10 |
| 12, none | nothing | 3, 4, 6 | 7, 11, 13 |
| 12, four | 5, 7, 8 | 3, 6, 8 | 7, 10, 12 |
| 12, eight | 9, 12, 13 | 4, 7, 9 | 5, 8, 9 |

So Archery is best where many can shoot and Protection where few can. A single champion gets as much from Fighting only in
a small army. But Archery and Protection count once in an army, and Fighting helps every champion who knows it, so it is
what a second one learns.

The parts `levels`, `none`, `only`, `never` and `own` play whole games between two computer players in random worlds, up
to turn 60. **The rest of this section is older** than abilities, shields, great weapons and today's Logistics, which
had two tiles for each rank then, and will be measured again after the next changes to battles. A lord is of level 2.7
on turn 10, 3.5 on turn 20 and 4.0 on turn 40, and each player chooses 5 or 6 times in a game. With 400 games per row,
one that is wrong by 5 of 100 is nothing unusual:

| How many of 100 decided games are won by whoever | Archery | Fighting | Healing | Logistics | Protection | Scouting |
|---|---|---|---|---|---|---|
| begins with a lord who has this specialization | 50 | 48 | 46 | 55 | 48 | 51 |
| never learns this skill | 53 | 52 | 51 | 46 | 50 | 45 |
| learns only this skill, and then nothing more | 41 | 39 | 39 | 54 | 40 | 48 |

Whoever learns nothing at all wins 34, so what a player chooses can be felt, and does not decide a game. Four of the six
by themselves are only a little better than that: their second rank is soon reached, and other champions add nothing to
it. Logistics was the strongest by far, with two tiles for each rank, so it has one now.

This is how often the computer chooses each skill, in percent. It draws lots, with more of them for what helps the army
of the champion, and the numbers in `opponent` say how much it cares for what does not help in battle:

| Turns | Archery | Fighting | Healing | Logistics | Protection | Scouting |
|---|---|---|---|---|---|---|
| 1 to 5 | 11 | 22 | 11 | 9 | 8 | 36 |
| 13 to 19 | 17 | 28 | 16 | 13 | 13 | 11 |
| 27 to 60 | 18 | 30 | 15 | 15 | 11 | 8 |
| all | 16 | 27 | 14 | 12 | 11 | 17 |

The computer gets less out of Healing than a player can, because it never waits until its wounds have healed.

Games between equals end sooner with skills, says the part `pace`: half of them by turn 29 instead of turn 33 in a world
without skills, and 12 of 400 have no winner by turn 60, instead of 28. That leaves less time for buildings to pay back.
The part `rush` lets one of the two never build anything, with 400 games per row:

| Skills in the world | Whoever never builds wins, of 100 decided games | Half of the games end by turn |
|---|---|---|
| none | 39 | 34 |
| all six | 44 | 29 |
| just Logistics | 46 | 30 |
| just Scouting | 47 | 28 |
| just one of the others | 42 to 47 | 34 |

So the computer gets out of its buildings more than they cost, with skills a little less so. With two tiles for each rank
of Logistics, whoever never builds won 47 with all six skills and 52 with Logistics alone, more than with any other.

## Schools

**Provisional**

```
dotnet run --project src/Covenant.Cli -c Release -- skills 400 studies schools
```

measures what [schools](settlements.md#schools) change. The part `studies` plays whole games between two computers in
worlds without schools, then with them, and then lets one of the two never build any. In `schools` both begin with the
same schools and one of them never has anybody study, or only one of them begins with a school and the other one has
squads for the same gold.

**Schools make no hero of another kind.** This is what 400 games for each column say:

| | First Steps, without schools | with them | random worlds, without schools | with them |
|---|---|---|---|---|
| strength of the hero in the middle on turn 40 | 463 | 463 | 505 | 505 |
| ranks that a hero has then | 2.7 | 2.8 | 3.2 | 3.3 |
| heroes of a player then | 1.16 | 1.19 | 0.86 | 0.83 |
| strength of all armies of a player then | 2,943 | 3,065 | 3,116 | 2,969 |
| half of the games end by turn | 37 | 37 | 34 | 34 |

Only 8 of 100 players in First Steps and 6 in random worlds had anybody study, and 19 and 11 of 100 lessons came to
nothing. On turn 40 about 2 of 100 heroes had studied. Nobody was more than 11% stronger by it.
Whoever never builds a school wins 50 of 100 games in First Steps and 53 in random worlds, which can be chance.

**What one lesson costs and gives.** The first one costs 75 gold, and squads for 100 gold have a strength of about 100.
So that is two thirds of a squad of light infantry, or a quarter of the squad in the middle of the price list. The hero
is away for four turns as well. In return an army of 12 squads fights like one that is 3 to 9% larger, says the table
[above](#skills), as long as the hero leads it: half a squad to a whole one, without a follower and without goods.

To see what becomes of it, 120 games between two computers with all schools went on twice from two turns before each
lesson: once with it, and once with nobody of that player at any school from then on. This is not part of the report.
There were 426 lessons, and this is how much stronger all armies of that player were with the lesson than without it.
Behind each number stands how far chance usually takes it, and a little more than that, because one game had several
lessons:

| Turns after the lesson has begun | 4 | 8 | 12 | 20 |
|---|---|---|---|---|
| 197 who stood at the school already, or had just joined there | -1 ± 1% | -1 ± 2% | 0 ± 2% | +2 ± 3% |
| 229 who came from somewhere else for it | -1 ± 1% | -4 ± 2% | -6 ± 2% | -2 ± 3% |

So a lesson earns its price where the hero is at home anyway. The way there and back costs more than the lesson does,
because an army without its hero conquers less, and what it has not conquered brings no gold later. Therefore no hero of
a computer goes to a school from elsewhere any more, and players who wait for a quiet moment get what they pay for.

**Is studying a fair choice?** Both players begin with the same schools and with the halls that these need, and one of
them never studies and never builds another school. How often that one wins has to be compared with games in which
nobody studies at all (`with:studyWorth=0`), and not with one half: both players are the same there, and still the luck
of the same 200 worlds makes 43 to 54 out of it. Of 100 games that somebody won:

| Whoever never studies wins | studying as it is | nobody studies |
|---|---|---|
| all schools, First Steps | 45 | 43 |
| all schools, random worlds | 51 | 51 |
| Mages' school, First Steps | 51 | 47 |
| Mages' school, random worlds | 56 | 50 |
| Rogues' school, First Steps | 46 | 47 |
| Rogues' school, random worlds | 58 | 54 |
| Military academy, First Steps | 53 | 52 |
| Military academy, random worlds | 59 | 53 |
| all of them | 52.4 | 49.7 |

Chance alone makes a difference of 1.8 between the two sums, and of 5 between two single rows. So a computer still
loses a little by it, or nothing. It was much more at first, because several heroes were away while the leading army was
small. These are the sums for other rules:

| A champion studies | Whoever never studies wins, of 100 |
|---|---|
| from eight squads on, and comes from up to two turns away for it | 59.3 |
| from ten squads on, and also comes for it | 54.9 |
| the same, but being away counts twice as much | 53.8 |
| from twelve squads on, and also comes for it | 52.8 |
| the same, but a lesson takes three turns instead of four | 52.6 |
| the same, but a lesson costs 50 and 35 gold instead of 75 and 50 | 52.6 |
| the same with both | 52.9 |
| only where they stand, from eight squads on | 54.4 |
| only where they stand, from ten squads on (**the rule**) | 52.4 |
| only where they stand, from twelve squads on | 51.2 |

A cheaper or shorter lesson changed nothing that could be measured, so price and time stay. With twelve squads hardly
anybody would study at all.

**What computers study**, in percent of all lessons:

| | Archery | Concentration | Fighting | Healing | Logistics | Protection | Scouting |
|---|---|---|---|---|---|---|---|
| First Steps, 91 lessons | 6 | 11 | 15 | 5 | 26 | 25 | 11 |
| random worlds, 62 lessons | 0 | 13 | 15 | 0 | 29 | 26 | 18 |

- Archery and Healing need the second step of their schools. Only 5 of 100 players build that of the Rogues' school, and
  2 that of the Mages' school. So with so few lessons it can happen that nobody studies them at all, as in random worlds
  here.
- Each school teaches first what heroes would choose less often. When the Rogues' school began with Archery, nobody ever
  studied Scouting in First Steps. When the Mages' school began with Healing, nobody studied Concentration in 161
  lessons.
- A computer counts all its champions when it asks whether a school is worth its price. When it only counted those who
  stood in the town, it built hardly any second step. Nobody studied Archery or Fighting then, and half of all lessons
  in First Steps were Concentration.
- Schools do not keep a computer from troops of its own. In 120 random worlds 185 of 240 players got some with schools
  and 186 without, and 27 of 100 recruits were own troops both times. This is not part of the report either.

**A school from the start** against squads for the same gold, and the same when nobody can study there, so that it only
stands around. Of 100 games that somebody won, whoever has the school wins:

| | First Steps | nobody can study | random worlds | nobody can study |
|---|---|---|---|---|
| Military academy, 75 gold | 50 | 47 | 51 | 50 |
| all three steps of it, 325 gold | 69 | 69 | 63 | 63 |
| Rogues' school, 75 gold | 45 | 45 | 45 | 45 |
| all three steps of it, 325 gold | 49 | 49 | 54 | 55 |
| Mages' school, 75 gold | 37 | 37 | 48 | 47 |
| all three steps of it, 325 gold | 51 | 53 | 60 | 59 |

A school in which nobody can study wins as often as one that is used. So these numbers tell what the other side makes of
its squads, and nothing about schools. One more squad on the first turn helps, most of all in First Steps. Three more
squads do harm: whoever began with nothing won 65 of 100 games against squads for 325 gold, but 36 against the same gold
in coins, in 240 games each.

**The prices.** With 100 gold for a first rank instead of 75, a player studied 0.38 times instead of 0.72 in First
Steps, and 61 of 100 lessons were Archery instead of 43.

**Concentration belongs only to the Mages' school.** It would be a poor choice at a new level: whoever learned nothing
else won 29 of 100 games, fewer than with any other skill, where it was 33 to 45. Whoever never learned it won 47. A
mage gets 60 more mana for each rank. 200 games stand behind each of these numbers.

**A beginner on the normal level** never studies, and the computer does. This is `beginner` with
`income=5500,home=8000` in 1200 games:

| | won | lost | open after 60 turns |
|---|---|---|---|
| careful, without schools | 288 | 462 | 450 |
| careful, with them | 286 | 471 | 443 |
| bold, without schools | 581 | 364 | 255 |
| bold, with them | 584 | 371 | 245 |
| never leaves home, without schools | 0 | 1144 | 56 |
| never leaves home, with them | 0 | 1136 | 64 |

**The turn of a computer takes no longer.** 400 games took 1,051 seconds without schools and 1,024 with them in First
Steps, and 1,117 and 1,022 in random worlds, one after the other on the same computer. Under an earlier rule, with five
times as many lessons, it was 2 to 3% longer.

The numbers about the prices and about Concentration are from before armoured archers became
[softer](#armoured-archers-alone). Everything else is from after that.

## Strength

The strength of an army is the price of its squads, raised by their level and by [better weapons](#better-weapons) as in
battle and lowered by their wounds, and what the mana that they have left, and the
[abilities](#champions-with-abilities), artifacts and [skills](#skills) of their champions add to that. The computer
decides by it, and the player sees it before a battle. **Provisional**:

- Every point of mana counts 0.7 gold, and more with the level of its caster, because spells grow with it. So all the
  mana of a mage of level 1 counts 126, somewhat more than another squad of light infantry. With the tower of their town
  it is 168, with its larger library 210, and with the great one 252. Nobody else has any.
- Abilities count three quarters of what each of them [is worth](#champions-with-abilities) (`pricing.abilities`), and
  more with the level: 130 for a warrior of level 1, and 34 for a rogue or a mage. It does not matter whether they
  have been used, because they are there again in the next battle.
- An artifact counts for what it does in battle: half of what it adds to the attack, and half of how much longer
  somebody lives with more armour, because prices are the root of both together. Faster blows count like harder ones.
  The War Banner makes its army 5% stronger and the Enchanted Armour its bearer about 20%. The Mana Crystal counts as
  mana. What only helps on the march counts nothing.
- Skills count half of that (`pricing.skills`), so a rank of Fighting makes a captain about 11% stronger, and one of
  Archery everybody who shoots 7%. In a whole army that is about what the duels under [Skills](#skills) say about three
  ranks, and less than they say about one. Armour above 100 counts nothing, because it helps nobody.
- A [race](factions.md#race) of a pack that carries the elements of its faith in it says itself how much stronger that
  makes a squad. Guards and bands that serve nobody have no faith, so it does not count for them.
- What one side loses in a battle is experience for the other, and for that only the price counts, with level and wounds.

```
dotnet run --project src/Covenant.Cli -c Release -- strength 400 skills=10000 abilities=5000 abilities=10000
```

lets the computer play random worlds. Whoever fights a rival there, and every third turn both leading armies, fight each
other eight times more. In 400 games that made 5,718 pairs in which nobody was more than 2.2 times as strong. The
columns show how often the side with more mana, abilities, artifacts and skills won when it was so strong, in percent of
the other side. Close pairs are those in which nobody is more than 1.3 times as strong:

| What counts | 70 to 85% | 85 to 100% | 100 to 115% | 115 to 135% | the stronger wins | in close pairs |
|---|---|---|---|---|---|---|
| only level and wounds | 21% | 52% | 84% | 98% | 86.7% | 77.2% |
| mana, abilities and artifacts too | 7% | 33% | 70% | 95% | 88.7% | 78.1% |
| **skills by half and abilities by three quarters, as it is** | 4% | 25% | 64% | 92% | 88.8% | 77.4% |
| skills in full | 4% | 23% | 60% | 88% | 87.7% | 74.4% |
| abilities by half | 4% | 27% | 66% | 94% | 89.3% | 78.5% |
| abilities in full | 4% | 25% | 61% | 92% | 88.2% | 76.0% |
| only level and wounds, if nobody had any of the four | 1% | 15% | 55% | 86% | 86.3% | 76.6% |

When all champions still cast spells, the report said 87.3%, 88.5%, 88.8% and 85.0% for the first three rows and the last
one, and 81.5%, 80.1%, 80.3% and 78.1% in close pairs. So abilities are weighed as well as the mana was that they replace.

If only level and wounds counted, whoever has more magic would win nearly half of the battles in which they look up to
15% weaker, and the player would be wrong about them. Mana, abilities and artifacts put that right.
Skills add nothing to that, because the champions of both sides know about as many, and in full they would tell less.
Abilities by half would tell half a percent more. They count three quarters all the same, because that is what
[three of them together](#champions-with-abilities) are worth, and a player who hires a champion should see it.

Since armies meet on [closer fields](battles.md#battlefields) and only so many fight at once at places, 300 games made
3,100 pairs, and whoever is stronger won 88.9% of all battles and 81.0% of the close ones. So the strength says as much
as before.

An older run with 4,424 pairs compared prices for mana. With 0.5 or 0.9 gold for a point instead of 0.7 the number told
less by a trifle. It also helps the computer to choose its fights: of 600 games (`opponents 300 mana=0`), whoever left
out the mana won 216 and lost 274.

It says nothing about which troops beat which. It also leaves out shields, cultures and races. They make a usual army 2
to 5% better, and one of only elven infantry of the Norse 10%, while the computer attacks a rival when it is no more
than 10% weaker, and guards only when it is 1.6 times as strong.

### Elite squads

**Provisional**. [Elite squads](settlements.md#what-two-guilds-build-together) are few and dear. For the same gold they
should be as good as ordinary troops, and squad for squad much better.

```
dotnet run --project src/Covenant.Cli -c Release -- elites 400
```

lets them fight against squads drawn by lot from the nine conventional types, 400 battles for each number. "In armies"
is one third of an army of 1,800 gold, whose other two thirds are the same on both sides, and everybody has room. How many
of 100 battles they won, and what the report about prices says they are worth:

| | price | worth | in armies, same gold | one squad, same gold | four, same gold | four against four |
|---|---|---|---|---|---|---|
| Elite Guard | 400 | 403 | 38 | 82 | 74 | 100 |
| Elite Axeman | 450 | 453 | 52 | 70 | 74 | 100 |
| Light Magic Rider | 450 | 442 | 42 | 80 | 98 | 100 |
| Medium Magic Rider | 500 | 518 | 58 | 77 | 91 | 100 |
| Elite Breaker | 550 | 544 | 49 | 84 | 94 | 100 |
| Heavy Magic Rider | 550 | 562 | 59 | 78 | 92 | 100 |
| Elite Archer | 380 | 367 | 38 | 44 | 24 | 100 |
| Elite Hunter | 440 | 410 | 34 | 90 | 84 | 100 |
| Elite Marksman | 520 | 487 | 44 | 45 | 85 | 100 |
| *Heavy cavalry* | 410 | 429 | 55 | 50 | 66 | 100 |
| *Heavy infantry* | 300 | 295 | 55 | 51 | 50 | 94 |
| *Rangers* | 220 | 211 | 34 | 26 | 26 | 59 |
| *Light cavalry* | 220 | 217 | 61 | 69 | 88 | 77 |
| *Armoured archers* | 170 | 169 | 58 | 58 | 97 | 42 |
| *Mounted archers* | 160 | 165 | 51 | 52 | 64 | 33 |
| *Skirmishers* | 150 | 148 | 42 | 40 | 44 | 15 |
| *Light infantry* | 110 | 109 | 35 | 46 | 36 | 1 |
| *Archers* | 90 | 94 | 64 | 54 | 60 | 1 |

- **The limit was changed.** At first no elite squad was allowed to win more than 55 of 100 in armies for the same gold.
  That was decided before anybody knew that the ordinary types win between 34 and 67 in the same measure, so the Heavy
  Magic Rider broke it with 58. Now none of them may do better than the best ordinary type in the same run, and each has
  to stay within 10% of its worth. The report fails otherwise.
- The versions of elves and dwarves are within 10% of their worth as well. The furthest off are the Elite Guard of the
  elves with 8% more, or 10% in 1,600 battles, their Light Magic Rider with 8% less, the Elite Archer of the dwarves with
  9% less, or 7% in 1,600 battles, and their Elite Hunter with 7% less, or 8%.
- An army of nobody but elite squads of all nine kinds wins 56 of 100 against ordinary troops, if both cost 2,440 gold,
  like twelve ordinary squads, and all have room. It may win 58 at most. With 1,600 battles instead of 400 it is 59, and
  61 before armoured archers got [softer](#armoured-archers-alone). Before there were elite shooters it won 47.
- Rangers and mounted archers beat all three kinds of elite infantry for the same gold, and heavy cavalry loses to all
  three. Of all conventional troops the Elite Breaker does best against the elite riders.
- The worth of all other units is the same as before, because nobody else is measured against elite squads.
- **No elite squad on foot is much slower than an Archer.** Captains send nobody after shooters who are more than 1.25
  times as fast, because they would never catch them. At first the Elite Guard walked at 1.4 tiles in a second and an
  Archer at 1.8, which is 1.29 times as fast. So Archers stood in front of the Guards and shot them down. With the same
  mixed troops for 1,350 gold on both sides, 1,100 gold more for Archers won 95 of 100 battles against as much for
  Guards. Now the Guard is as fast as heavy infantry, with 1.5 tiles, and with that speed alone it was 44. To cost what
  it is worth, it has 9,500 health instead of 10,100. Rangers are still too fast for it, as they are for heavy infantry.
  The same holds the other way round: no elite shooter is more than 1.25 times as fast as heavy infantry or any elite
  infantry of the same people. Tests look after both.
- **A giant is no easy prey for them.** Few strong figures could lose much less to whoever hits many at once. For the
  315 gold of one giant, elite infantry wins 7 of 100 battles and ordinary infantry none. Against four giants it is 11
  and none. Elite riders win none and 8, ordinary riders 83 and 2. Elite shooters win 31 and 57, ordinary ones 45 and 94.

**With more gold than places they are far ahead.** Twelve dear squads against ordinary troops, when twelve of each side
fight at once and the others wait:

| Twelve squads of | against as much gold | 1.25 times as much | 1.5 times | twice as much |
|---|---|---|---|---|
| elite squads | 100 | 98 | 62 | 0 |
| heavy cavalry | 100 | 98 | 70 | 6 |
| heavy infantry | 75 | 26 | 2 | 0 |

So ordinary troops have to cost between 1.5 and 2 times as much to be even, and it is no different with heavy cavalry,
which everybody could recruit before. With room for ten, six or four of twelve squads both win 100 of 100 against as
much gold.

**Many shooters.** Shooters stand behind others, so many of them could be worth more than one squad among others. The
report lets them fight for 1,800 gold on each side. For a third and for two thirds of the gold, the rest is the same
ordinary squads on both sides. Behind infantry, half of the gold goes to shooters and half to heavy infantry or to Elite
Guards in front of them. How many of 100 battles they won against ordinary armies drawn by lot, and in the last column
Elite Guards and shooters against heavy infantry and ordinary shooters:

| Shooters | a third | two thirds | behind heavy infantry | behind Elite Guards | Guards against heavy infantry |
|---|---|---|---|---|---|
| Elite Archer | 37 | 32 | 86 | 85 | 64 |
| Elite Hunter | 32 | 45 | 87 | 99 | 52 |
| Elite Marksman | 45 | 57 | 96 | 97 | 84 |
| all three | 46 | 34 | 88 | 94 | 75 |
| *Archers* | 65 | 74 | 75 | 61 | 56 |
| *Armoured archers* | 53 | 78 | 96 | 97 | 87 |
| *Rangers* | 41 | 33 | 56 | 48 | 46 |
| *all three* | 52 | 47 | 60 | 60 | 56 |

- **This limit was changed, too.** At first an army with many elite shooters was not allowed to win more than 65 of 100.
  Among other troops they never do. Behind infantry they won 86 to 99, but ordinary Armoured Archers won 96 behind heavy
  infantry and 100 behind Elite Guards. So the reason is infantry in front of good shooters, and nothing that only elite
  squads bring. It did not help either to make elite shooters so weak that they were worth 12 to 20% less than their
  price: behind Elite Guards they still won 97 of 100, in 120 battles. Now they may win 65 of 100, or as many as the best
  ordinary shooters in the same place. The report fails otherwise.
- **Since armoured archers are [softer](#armoured-archers-alone), Elite Hunters break this limit, and the report fails.**
  Behind Elite Guards they win 99 of 100, and armoured archers 97. With 1,600 battles it is 98.7 and 97.1, so this is no
  luck. With 485 instead of 510 for a shot it would be 97.4, still more, and Elite Hunters would be worth 389 gold for
  440, which is too little for their price. So nothing about them has changed. What to do about it is up to the designer.
  All others stay within the limit, Elite Marksmen with 96 behind heavy infantry and 97 behind Elite Guards.
- Whether infantry in front of shooters should be worth less is a question about [battles](battles.md) and not about elite
  squads. Nothing about it has changed here.
- The Elite Archer has 32 shots and the Elite Marksman 24, and nearly all others who shoot have more. While both had more
  themselves, armies of nobody but elite squads won 60 of 100, which is more than they may, and an Elite Marksman behind
  heavy infantry won one battle in 100 more than Armoured Archers. Fewer shots only matter in long battles.
- A shot of the Elite Marksman does 1,500 damage. At first it was 2,700 every four seconds, but no single hit may take
  more than two thirds of the [health of a champion](battles.md#blows-and-shots), and a critical one took more than all of
  a Mage's. Now there are smaller shots more often, and it is worth the same.

**Open**: shall numbers count for more once both sides have more squads than places?

### Where only some fight at once

At a [place](battles.md#battlefields) most of a large army may have to wait. **Provisional**: for whoever decides whether
to go there, an army counts for less then. If `S` is the strength of all its squads, and `F` that of an average part of
them that has room, it counts for the root of `F x (2S - F)`: as long as somebody waits, `F` stays the same, so each side
loses strength as fast as the other one has on the field. If everybody has room, that is `S` again.

```
dotnet run --project src/Covenant.Cli -c Release -- fields 300 slots=4
```

lets armies drawn by lot fight at such a place, 300 pairs of them four times each. How often the side with more squads
won when it was so strong, in percent of the other side, and how often the stronger one won at all:

| Room for | What counts | 85 to 100% | 100 to 115% | 115 to 135% | the stronger wins |
|---|---|---|---|---|---|
| 4 | all squads in full | 10% | 49% | 81% | 89.5% |
| 4 | **less for those who wait, as it is** | 19% | 69% | 97% | 92.2% |
| 6 | all squads in full | 5% | 44% | 86% | 91.3% |
| 6 | **less for those who wait, as it is** | 11% | 73% | 98% | 94.8% |
| 10 | all squads in full | 7% | 54% | 85% | 89.9% |
| 10 | **less for those who wait, as it is** | 19% | 73% | 99% | 93.1% |

So with the plain sum the side with more squads looked up to 15% stronger in battles that were even. The same report says
in which order an army fights best. Each fought against itself in an order drawn by lot, two to three times as many squads
as have room, a quarter of them wounded, in 600 battles for each number:

| Who stands first | wins with room for 4 | for 6 | for 10 |
|---|---|---|---|
| another order drawn by lot | 49% | 49% | 53% |
| **the strongest, as computers do it** | 82% | 90% | 92% |
| the strongest, but every fourth one an archer | 74% | 87% | 89% |
| the weakest | 64% | 68% | 79% |
| archers | 62% | 61% | 64% |
| riders | 47% | 49% | 43% |
| a champion with spells, against the same army with the champion in the middle | 65% | 71% | 67% |
| the champion last | 22% | 24% | 28% |

The order is worth much, so a player who arranges an army well can win where it looks weaker. In whole campaigns between
computers none of this shows: whoever knew nothing of slots (`opponents 200 slots=99`) won 189 of 400 games and lost 191.

## How often captains are right

```
dotnet run --project src/Covenant.Cli -c Release -- forecasts 100
```

lets the computer play campaigns. Every turn it asks the captains [what they expect](battles.md#what-captains-expect) of
two battles against somebody whom that player knows of, one of them against whoever is closest in strength, and then
really fights each of these battles eight times. In 60 games on First Steps and random worlds, up to turn 40, that made
9,403 battles. The last column says how often the end was worse than the worst of the nine battles that they play ahead,
which is what they [warn of](battles.md#what-captains-expect):

| They expect | battles | won | lost | strength left, expected and real | squads left, expected and real | worse than they warned |
|---|---|---|---|---|---|---|
| a victory | 7,711 | 98.5% | 1.5% | 80%, 78% | 9.0, 8.9 | 6.0% |
| probably a victory | 278 | 75% | 25% | 34%, 32% | 4.5, 4.3 | 11% |
| it can go either way | 291 | 45% | 55% | 23%, 24% | 3.0, 3.2 | 13% |
| probably a defeat | 196 | 18% | 82% | 23%, 25% | 2.7, 3.1 | 4% |
| a defeat | 927 | 1.4% | 98.6% | 35%, 36% | 3.3, 3.4 | 3% |

- They used to name the average alone, which says nothing of how much worse it can get. Of the victories that they
  expect against guards of nobody whom the player has seen, only 2.4% cost more than their warning, 9.2% of those at
  places of rivals, and 4.6% of those against armies.
- They are least sure of places of nobody whose guards have [grown stronger](world.md#lairs-and-roaming-creatures) since
  the player saw them, or whose [people](settlements.md#home-defence) have come back: 8% of the victories that they
  expect there are lost, 26% cost more than their warning, and of all others 0.5% are lost. The game says of
  such a place that those who defend it are probably stronger now, and an army stops when it sees that they are.
- The lord falls in 0.4% of the battles that they expect to win, and in 0.2% without those guards.
- More battles ahead would not help. In an earlier run with 15 instead of 9 hardly a row changed.
- Fewer do little harm, which counts for [large armies](#how-long-large-battles-take-the-computer). In a later run of 60
  games, `forecasts 60 9 5 3`, 1.1% of the victories were lost that captains expect after 9 battles, 1.2% after 5 and
  1.4% after 3. Of the defeats 0.5%, 1.2% and 3.6% were won. After 3 battles they only know victory, defeat and "it can
  go either way".
- They stayed about as right since armies meet on [closer fields](battles.md#battlefields) and only so many fight at once
  at places. Of 6,972 victories that they expected in 60 games, 97.8% were won, and of 605 defeats 1.2%. Of 175 battles
  that could go either way 41% were won. Right before it was 99.1%, 1.2% and 40%. All of the difference comes from guards
  who had grown since the player saw them: 10% of the victories expected there were lost, and 5% right before.

The strength alone, which the swords used to stand for, says less. It is much closer since it
[counts mana and artifacts](#strength). Before, an attacker who looked barely stronger won nearly always, because
their magic was missing from the number:

| Strength of the defenders | won, without magic | won, now | strength left, now |
|---|---|---|---|
| up to 66% | 99.4 to 100% | 98 to 100% | 67 to 94% |
| 66 to 80% | 98% | 91% | 51% |
| 80 to 95% | 89% | 64% | 36% |
| 95 to 110% | 66% | 27% | 33% |
| 110 to 150% | 20% | 4% | 38% |
| more | 5% | less than 1% | 35% |

Whoever attacks somebody of the same strength loses more often than not in this report. One reason are guards who have
grown since the player saw them. In even battles between two known armies nobody has such an edge.

It takes a tenth of a second for each place on the first turn, a fifth on turn 20 and an eighth on turn 40, on a computer
of GitHub, and never more than a third. In a world of 16 players an army on turn 40 knows of 44 places with somebody to
fight, and all of them take 5.6 seconds on one thread. The game uses up to four in the background and begins with what the
mouse points at, and asking takes the game itself up to 7 thousandths of a second. On the first turn there are 8 places,
and 0.7 seconds.

## What a retreat saves

Captains [give up a battle](battles.md#when-captains-give-up) that is as good as lost. Before, nobody who was led by them
ever left the field.

- A side that is worth less than half of its enemy still wins one even battle in a hundred. Below 70% it is three.
- Of a side that loses an even battle nobody came back. Now it keeps a quarter of its strength, and half of its champions
  live. A third of them fall before anybody tells them to leave, and one in seven on the way out.
- Nobody wins by it. Of 5,142 battles of armies against their own mirror image, a side that may flee won 48.6%, and one
  that fights to the end 51.3%. When champions left as soon as their side was the weaker one, it won only 22%.
- It favours no culture and no race. The edge that each of them gives moves by less than half a percent if everybody may
  flee.
- An [ability](battles.md#abilities) can undo it. Stand Together makes everybody half as fast, and at first that went on
  while they ran. A captain with three squads of light cavalry against a warlord with eight squads of goblins, a battle
  that nobody wins, then fell in 81 of 100, instead of in 10 to 17 without any ability. When captains still had spells to
  cover their retreat it was one in a hundred. Now the ability ends for whoever retreats, and he falls in 7 to 12. From
  400 battles for each number.

In whole campaigns it only counts since the winner of such a battle rests for the turn. Before, they marched on and
caught the same army again, which could not flee a second time, and beginners lost their lord as often as without any
retreat. With that rest, an army that is far too weak could run away every turn without a blow, and nobody could catch
it. So nobody leaves before a third of their strength is lost. 100 games between equals for each row:

| Captains retreat | world | no winner by turn 60 | end, on average | battles between players | lords who fell | armies lost |
|---|---|---|---|---|---|---|
| never | First Steps | 4 | turn 36 | 10 | 2.1 | 11.3 |
| as soon as it is lost | First Steps | 17 | turn 47 | 23 | 1.5 | 10.8 |
| after a third is lost | First Steps | 12 | turn 41 | 16 | 2.0 | 10.7 |
| never | random | 8 | turn 40 | 14 | 2.3 | 13.7 |
| after a third is lost | random | 14 | turn 44 | 20 | 2.2 | 11.4 |

So games last four or five turns longer, and six to eight more of 100 have no winner by turn 60. A side that gives up
later, below 35% of the enemy instead of half, changes nothing about that: 11 games without a winner, and turn 41. If
only wounded champions leave and nobody else, it is 5 on First Steps and 12 on random worlds, but armies are lost as
often as before.

The report of [whole campaigns](#whole-campaigns) came to nearly the same end before and after, with the creatures that
rivals call since then: 23 and 19 of 100 games between equals on First Steps had no winner by turn 60, and 15 and 17 on
random worlds. Half of the games ended by turn 42 and 44, and by turn 39 and 42.

A beginner on First Steps at normal difficulty, played by a simple rule that recruits what stands first in the list or
what costs the most and lets captains lead every battle, 100 games up to turn 21 for each row:

| Beginner | lord lost before | now | no army left before | now |
|---|---|---|---|---|
| takes the first of the list, attacks what is at least a third weaker | 53 | 43 | 12 | 2 |
| takes the dearest, attacks what is at least a third weaker | 44 | 28 | 5 | 0 |
| takes the first of the list, attacks even what is a tenth stronger | 54 | 43 | 16 | 1 |

Hardly anybody is left without an army any more. A lord still falls in three or four of ten games, because they stand in
front and everybody goes for them.

## Leading by hand

```
dotnet run --project src/Covenant.Cli -c Release -- orders 400
```

lets one side of a battle be led by simple orders, the kind that a player can give without much thought, and the other
one by the computer. Both armies are drawn by lot and worth the same. Each has a champion who has the mana of a mage and
knows the spells of the first library, and an army of eight squads has two of them. Nobody has
[abilities](#champions-with-abilities) here, and nobody gives up. Each army is led by
hand twice, once as the attacker and once as the defender, so whoever leads as well as the captains wins 50%. The numbers
are battles won out of 400, so they are off by less than 5.

| The player | 3 squads | 5 squads | 8 squads | before: 3 | 5 | 8 |
|---|---|---|---|---|---|---|
| uses "Automatic" | 50% | 50% | 50% | 50% | 50% | 50% |
| advances into the middle of the enemies | 38% | 39% | 35% | 51% | 46% | 47% |
| sends each squad at the closest enemy | 44% | 27% | 25% | 29% | 18% | 16% |
| sends everybody at the same enemy | 41% | 35% | 30% | 49% | 47% | 34% |
| walks into the middle of the enemies | 1% | 0% | 0% | 0% | 1% | 1% |
| waits until they are close, then uses "Automatic" | 35% | 42% | 43% | 30% | 41% | 40% |
| gives no order at all | 23% | 20% | 14% | 17% | 21% | 20% |

"Before" is the same report before captains [chose whom they fight](#captains-who-choose), when each squad went for
whoever was closest. Then a player who advanced and did nothing else was about as good as they were. Now that wins
about two battles in five. Who sends squads one by one still loses, because they arrive one by one, but it costs less
since armies [begin closer to each other](#how-battles-begin): at the old distance that won 27%, 13% and 12%, and
nothing else in the table moved by more than chance. When the computer
sent its squads in one after the other, too, the best that a player could do was to wait for them, and that won 83% with
eight squads.

In both columns champions choose their spells alone. Without that a player who never casts wins at most 3% of these
battles whatever else they do, because the other side does cast.

Whoever attacks and only waits rarely wins, because the defenders wait too. Of these battles more than half end undecided
with three squads, 38% with five and a third with eight, and then the attacker withdraws. Whoever waits as the defender
wins 46%, 54% and 50%, about as often as the captains, who win 42%, 54% and 50% as defenders.

None of these rules asks what the captains themselves miss. That is [another report](#what-captains-miss).

## Captains who choose

```
dotnet run --project src/Covenant.Cli -c Release -- captains 800
```

compares the captains, who [choose whom they fight](battles.md#how-the-computer-leads-squads), with those of before, who
sent each squad at whoever was closest. The armies cost the same, both sides have a champion with the mana of a mage,
and each pair of armies fights twice with the sides swapped. From 800 battles for each number, which chance moves by
less than 4:

| Won against the captains of before | 2 to 4 squads | 6 to 8 | 12 |
|---|---|---|---|
| both armies drawn by lot | 57% | 60% | 63% |
| infantry and archers against riders, or the other way around | 60% | 65% | 71% |
| creatures against people, or the other way around | 55% | 67% | 73% |
| the same army on both sides | 58% | 66% | 71% |

The last row is for 3, 8 and 12 squads. Without spells it is 59%, 76% and 76%. With the 120 mana that champions had
before, instead of 180, the same battles say 62%, 64% and 65% for armies drawn by lot, and 66%, 76% and 73% for the same
army on both sides. The more spells decide, the less it matters who fights whom.

**Riders in circles.** The report then gives one side a squad of riders among 4 or 8 squads, and a simple rule leads it.
"In circles" rides around the enemy, always out of reach. "Bound" is what the enemies are worth who follow the riders
although they cannot catch them, in percent of the riders:

| 8 squads, 800 battles | won before | bound before | won now | bound now |
|---|---|---|---|---|
| light cavalry, led by the captain | 54% | 1% | 51% | 4% |
| light cavalry in circles | 35% | 107% | 37% | 3% |
| light cavalry in circles, while the others wait | 14% | 68% | 16% | 18% |
| light cavalry that strikes the weakest from behind | 44% | 6% | 47% | 2% |
| no light cavalry at all, and nothing instead | 3% | 0% | 3% | 0% |
| mounted archers, led by the captain | 52% | 5% | 53% | 2% |
| mounted archers in circles | 40% | 81% | 36% | 3% |
| mounted archers in circles, while the others wait | 23% | 69% | 23% | 5% |
| mounted archers that strike the weakest from behind | 46% | 10% | 49% | 3% |

- So one squad of riders no longer leads around as much of an army as it is worth itself, or more. With 4 squads light
  cavalry bound 99% before and binds 5% now, and mounted archers 32% and 6%.
- Riders are still worth their price to whoever leads them well. An army that lacks them loses nearly always, and simple
  strikes at the weakest come within 5 of 100 of what the captain does. None of these rules beats the captain. A person
  who looks at the battle may, but no report can show that.
- Fewer enemies follow, but that does not make circles a good plan. With 8 squads light cavalry in circles wins 37% where
  it won 35%, and mounted archers 36% where they won 40%. With 4 squads it is 41% instead of 36%, and 31% instead of 32%.

**Changing their minds.** A squad finds another target 1.5 times in a minute and not 1.2 times, and 0.6 times instead of
0.3 it goes back to the one before. Changes because somebody has fallen or got away do not count.

**Less predictable.** When the same two armies meet again, 47% of the squads go for the same enemy first. It was 74%.
The three sorts of captains are about equally good: in an earlier run they won 68%, 66% and 67% of 7,200 battles each
against the captains of before.

**Time.** On a computer of GitHub a battle of 8 against 8 squads takes 13 thousandths of a second instead of 12, and a
forecast from nine of them 118 instead of 110. A single step of it takes as long as before, 10 millionths of a second, but
the battles last 63 seconds instead of 56.

## What captains miss

```
dotnet run --project src/Covenant.Cli -c Release -- aims 400
```

leaves a side to the captains except for one simple thing that a player could do by hand, and lets it fight captains
with the same army. Each pair of armies fights twice with the sides swapped. If that wins clearly more than half of the
battles, the captains miss something. From 400 battles for each number, which chance moves by less than 5.

**Archers.** The player sends archers who have no enemy close by at whoever is closest, and leaves the rest to the
captains. That won far too much in large battles:

| Won with archers sent at the closest | 8 squads in the open | 4 slots | 12 slots | 20 slots | 40 squads in the open |
|---|---|---|---|---|---|
| captains as they were | 53% | 46% | 55% | 70% | 76% |
| only the archers changed | 55% | 44% | 49% | 56% | 70% |
| only the line changed | 38% | 45% | 57% | 69% | 61% |
| both changed, as it is now | 42% | 38% | 45% | 46% | 49% |

- The archers were not idle: they shot in 81 to 85% of the time in which they could. But in 3 to 6% of it they walked
  although somebody was in range, because there is always somebody better in a large battle, and nobody shoots on the way.
  For everybody else a target counts half if the way to it takes 2.5 seconds, or 1.5 for one sort of captains. For
  archers that is half a second now (`BattlePlan.Shooting`), and they walk like that in 2 to 3%.
- The captains kept their [line](battles.md#how-the-computer-leads-squads) until an enemy was within 8 tiles. Until then
  squads go in step and have no target, while the archers of the other side already shoot and its squads come at full
  speed. Now the line ends at 12 tiles (`BattlePlan.Open`). With both sides at 12 nobody wins more often by ending it at
  10 or 14, except with 40 squads in the open, where 10 won 58%.
- It takes both. Each of them alone leaves the large battles to the player.
- Captains as they were win 33%, 46%, 39%, 31% and 38% of the same battles against those of now.

**Unequal sides.** The line only ends sooner while each side is worth less than one and a half times the other
(`BattleAi.FarStronger`). At first it did so in every battle, and that made the [first fights](#first-fights) harder,
although the guards had hardly become better: the first army came to them one squad after the other. A far weaker side
lost more of those who could still get away. From 400 battles for each place and each army, in percent of the strength:

| | before | sooner in every battle | as it is now |
|---|---|---|---|
| the first army loses at a temple, on average | 18.5% | 22.5% | 18.7% |
| at the temple of Order on First Steps | 16.7% | 22.4% | 16.7% |
| at lairs of the second tier | 19.2% | 21.8% | 19.4% |
| at lairs of the third tier | 32.4% | 33.4% | 32.8% |
| at hamlets | 3.0% | 3.5% | 3.0% |
| a lord with three squads falls when eight stronger ones attack | 9 of 100 | 33 | 9 |

The places are those within three turns of both starts of First Steps and of one start in each of three random worlds. No
place there shows other [swords](battles.md#what-captains-expect) than before.

**Rogues.** Both armies have one. The player lets the own one hide as soon as an enemy is within 14 tiles, and says
for whom. The first three columns are armies drawn by lot, the others two fixed ones, with one or two squads of each type:

| Won with a rogue sent at | 4 squads | 8 | 14 | one of each | two of each |
|---|---|---|---|---|---|
| the best armour, before | 46% | 50% | 53% | 51% | 72% |
| the best armour, now | 42% | 43% | 48% | 22% | 60% |
| the dearest squad, before | 52% | 51% | 53% | 62% | 56% |
| the dearest squad, now | 49% | 48% | 45% | 42% | 55% |
| the closest squad, before | 49% | 54% | 54% | 38% | 74% |
| the closest squad, now | 50% | 46% | 45% | 49% | 64% |

- Captains choose well for whom a rogue hides. No other rule wins more with armies drawn by lot, neither before nor now.
- What won with the fixed armies was the time. Captains only let a rogue hide once the line had ended, at 8 tiles. A
  rogue who hides sooner is there when the fight begins, and by going ahead ends the line of the own side sooner, too.
  Since the line of equal sides ends at 12 tiles, a rogue hides after about 1 second instead of 4.
- With two squads of each type a player still wins 60 to 64% by hiding sooner and going for the heavy infantry or for
  whoever is closest. To let captains hide even sooner changed nothing more for all other armies, so they do not.

**Against the old rule.** From 400 battles for each number the captains win 58%, 68% and 70% with 2 to 4, 6 to 8 and 12
squads drawn by lot against those who only go for [whoever is closest](#captains-who-choose), and it was 58%, 60% and
64%. Riders in circles lead nobody around, as before. When the same two armies meet again, 59% of the squads go for the
same enemy first instead of 54%.

**Time.** Small battles take a little longer to compute, large ones do not. These are the middle ones of 37 runs of each,
which took turns on the same machine, and of 4 for the armies in the open:

| | before | now |
|---|---|---|
| 3 squads against 3, thousandths of a second for a battle | 4.5 | 4.8 |
| 8 squads against 8 | 14.1 | 14.4 |
| 12 squads against 12 | 26.2 | 26.2 |
| armies of 12 squads in the open | 79 | 84 |
| armies of 30 squads in the open | 140 | 139 |
| armies of 60 squads in the open | 392 | 358 |

A single step takes as long as before, give or take 3%, but with 3 and 8 squads the battles themselves last 1 and 3
seconds longer. Whoever compares the two sides only does it while the closest enemy is between 8 and 12 tiles away.

**What else moved.** These are from the same worlds, first with the captains alone, and then with [dearer
mages](#what-heroes-are-worth-in-a-campaign) and [seven other spells](#spells), too:

| | before | captains | and mages and spells |
|---|---|---|---|
| a careful beginner on the normal level, 1,200 games: won, lost, open | 159, 630, 411 | 171, 593, 436 | 177, 557, 466 |
| a bold one | 357, 501, 342 | 386, 475, 339 | 416, 421, 363 |
| a careful one on the easy level, 400 games | 265, 30, 105 | 275, 25, 100 | 274, 29, 97 |
| a bold one | 309, 17, 74 | 306, 26, 68 | 305, 22, 73 |
| the computer beats a rival who only ends the turn | 1,598 of 1,600 | 1,596 of 1,600 | 1,597 of 1,600 |
| two computers are not done by turn 60, First Steps | 34 of 400 | 24 of 400 | 32 of 400 |
| the same in random worlds | 25 of 400 | 25 of 400 | 24 of 400 |
| whoever is stronger wins a close battle, with everything that counts | 80.2% | 80.4% | 80.0% |
| three picks of one race against one of each, 1,200 games: won, lost, open | 623, 514, 63 | 660, 482, 58 | 609, 512, 79 |

- So the careful beginner loses 76 of 100 games that somebody has won on the normal level, and it was 80, which is the
  most that it should be. With dearer mages alone it was 78.
- Three picks of one race were ahead of a [mix](#cultures-and-races) before, too, with 55 of 100 decided games. With the
  captains alone it was 58, and with everything it is 54. Chance moves the difference between two of these by 2, so none
  of the changes certainly did anything to it.
- Units, races, shields and gear stay within their limits. The closest to one is heavy cavalry, worth 437 gold for a price
  of 400, and it was 414. Seven [spells](#spells) had to change to stay within theirs.

## Which army beats which

```
dotnet run --project src/Covenant.Cli -c Release -- armytable 400
```

lets fourteen sensible armies for the same gold fight each other, and one whose troops are drawn by lot. Captains lead
both sides, half of the battles have the sides swapped, and the shares below are shares of the gold. From 400 battles for
each pair, which chance moves by less than 5. The report has three sizes: what 6 ordinary squads cost (1,218 gold), what
12 cost (2,436), and the same with places for 6 squads of each side at once. Each of them comes without champions and
with the same champion on both sides, drawn by lot, with abilities and spells.

| | army |
|---|---|
| A | half heavy infantry, half armoured archers: the **wall** |
| B | 40% heavy infantry, 40% armoured archers, 20% light cavalry |
| C, D | light infantry with armoured archers, light infantry with archers |
| E, F | only heavy cavalry, only light cavalry |
| G, H | heavy infantry with heavy cavalry, and both with armoured archers |
| I | mounted archers with light cavalry |
| J | skirmishers with heavy infantry |
| K, L, M, N | only rangers, only heavy infantry, only light infantry, only armoured archers |
| O | drawn by lot, another one for every battle |

How many battles of 100 the army of the row wins, with 1,218 gold and no champions. Captains lead [as they do
now](#when-the-ride-around-pays). Earlier tables came from captains whose riders fought like everybody else, and
`armytable 400 former=riders=0` still says beside each army what that changes:

| | A | B | C | D | E | F | G | H | I | J | K | L | M | N | O | on average |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A |  | 79 | 100 | 100 | 100 | 32 | 99 | 100 | 8 | 65 | 69 | 23 | 100 | 0 | 92 | 69 |
| B | 21 |  | 80 | 98 | 85 | 4 | 41 | 41 | 40 | 14 | 31 | 3 | 98 | 0 | 66 | 44 |
| C | 0 | 20 |  | 20 | 99 | 8 | 88 | 86 | 76 | 6 | 60 | 1 | 94 | 0 | 68 | 45 |
| D | 0 | 2 | 80 |  | 98 | 2 | 53 | 35 | 2 | 9 | 81 | 0 | 100 | 0 | 44 | 36 |
| E | 0 | 15 | 1 | 2 |  | 88 | 27 | 29 | 92 | 8 | 100 | 0 | 0 | 17 | 65 | 32 |
| F | 68 | 96 | 92 | 98 | 12 |  | 38 | 60 | 99 | 78 | 100 | 27 | 54 | 100 | 91 | 72 |
| G | 1 | 59 | 12 | 47 | 73 | 62 |  | 37 | 42 | 34 | 47 | 1 | 52 | 5 | 60 | 38 |
| H | 0 | 59 | 14 | 65 | 71 | 40 | 63 |  | 66 | 15 | 75 | 1 | 80 | 0 | 72 | 44 |
| I | 92 | 60 | 24 | 98 | 8 | 1 | 58 | 34 |  | 100 | 100 | 100 | 99 | 22 | 64 | 62 |
| J | 35 | 86 | 94 | 91 | 92 | 22 | 66 | 85 | 0 |  | 0 | 4 | 100 | 0 | 62 | 53 |
| K | 31 | 69 | 40 | 19 | 0 | 0 | 53 | 25 | 0 | 100 |  | 100 | 88 | 0 | 24 | 39 |
| L | 77 | 97 | 99 | 100 | 100 | 73 | 99 | 99 | 0 | 96 | 0 |  | 100 | 3 | 49 | 71 |
| M | 0 | 2 | 6 | 0 | 100 | 46 | 48 | 20 | 1 | 0 | 12 | 0 |  | 0 | 45 | 20 |
| N | 100 | 100 | 100 | 100 | 83 | 0 | 95 | 100 | 78 | 100 | 100 | 97 | 100 |  | 97 | 89 |
| O | 8 | 34 | 32 | 56 | 35 | 9 | 40 | 28 | 36 | 38 | 76 | 51 | 55 | 3 |  | 36 |

The same with 2,436 gold:

| | A | B | C | D | E | F | G | H | I | J | K | L | M | N | O | on average |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A |  | 83 | 100 | 100 | 100 | 46 | 100 | 100 | 26 | 88 | 59 | 70 | 100 | 0 | 98 | 76 |
| B | 17 |  | 94 | 99 | 71 | 0 | 50 | 36 | 48 | 24 | 26 | 10 | 97 | 0 | 64 | 46 |
| C | 0 | 6 |  | 16 | 95 | 0 | 96 | 20 | 22 | 0 | 13 | 1 | 96 | 0 | 58 | 30 |
| D | 0 | 1 | 84 |  | 94 | 0 | 76 | 12 | 1 | 1 | 41 | 2 | 97 | 0 | 37 | 32 |
| E | 0 | 29 | 5 | 6 |  | 89 | 35 | 29 | 100 | 10 | 100 | 2 | 0 | 4 | 78 | 35 |
| F | 54 | 100 | 100 | 100 | 11 |  | 50 | 72 | 100 | 56 | 100 | 39 | 66 | 100 | 97 | 74 |
| G | 0 | 50 | 4 | 24 | 65 | 50 |  | 30 | 29 | 12 | 46 | 1 | 14 | 0 | 58 | 27 |
| H | 0 | 64 | 80 | 88 | 71 | 28 | 70 |  | 62 | 20 | 62 | 5 | 74 | 0 | 76 | 50 |
| I | 74 | 52 | 78 | 99 | 0 | 0 | 71 | 38 |  | 100 | 100 | 100 | 100 | 1 | 78 | 64 |
| J | 12 | 76 | 100 | 99 | 90 | 44 | 88 | 80 | 0 |  | 2 | 11 | 100 | 0 | 75 | 56 |
| K | 41 | 74 | 87 | 59 | 0 | 0 | 54 | 38 | 0 | 98 |  | 100 | 74 | 0 | 26 | 46 |
| L | 30 | 90 | 99 | 98 | 98 | 61 | 99 | 95 | 0 | 89 | 0 |  | 100 | 0 | 43 | 64 |
| M | 0 | 3 | 4 | 3 | 100 | 34 | 86 | 26 | 0 | 0 | 26 | 0 |  | 0 | 50 | 24 |
| N | 100 | 100 | 100 | 100 | 96 | 0 | 100 | 100 | 99 | 100 | 100 | 100 | 100 |  | 100 | 92 |
| O | 2 | 36 | 42 | 63 | 22 | 3 | 42 | 24 | 22 | 25 | 74 | 57 | 50 | 0 |  | 33 |

From such a table follows the mixture that nobody can beat: whoever draws the army by these shares wins at least half of
the battles, whatever the other side brings. Many armies in it mean that there is something to choose.

| | mixture nobody can beat | armies without a meeting under 40 of 100 |
|---|---|---|
| 1,218 gold | 42% L, 39% F, 19% N | none |
| 1,218 gold, champions | 60% F, 24% A, 16% N | none |
| 2,436 gold | 54% F, 42% A | none |
| 2,436 gold, champions | 47% F, 27% N, 26% L | none |
| 2,436 gold, 6 squads at once | 41% L, 36% E, 23% I | none |
| the same, champions | 37% L, 29% E, 18% I, 10% A, 5% K | none |

- **The wall** wins 69 and 76 of 100 on average, and mounted archers with light cavalry are the answer to it: they win
  92 and 74 of 100, and with champions 68 and 79. For 1,218 gold and with champions, B wins 64, too.
- **Armoured archers alone** beat everybody but light cavalry, which wins all of 100 against them, and 70 and 78
  with champions, see [below](#armoured-archers-alone).
- **Heavy cavalry alone** is no riddle in the open, where it wins 32 and 35 of 100. Where only 6 squads fight at once,
  it wins 93, because a squad of it holds 410 gold in a single place. Heavy infantry beats it there, 79 of 100, and 88
  with champions.
- **Mounted archers with light cavalry** win 62 and 64 of 100 on average. Light cavalry alone wins 99 and 100 of 100
  against them, and armoured archers alone 78 and 99.

### Why nobody rode at the archers

```
dotnet run --project src/Covenant.Cli -c Release -- riders 400 IA BA
dotnet run --project src/Covenant.Cli -c Release -- plans 400 ours=IB theirs=A
```

This is what these reports said about captains until the end of December 2026. Since then they know better, see below.

Captains sent riders at the wall. That was the first goal of 97 to 100% of all squads of riders against A, in six armies
and both sizes. Later they sent 1 to 10% of the squads at archers at least once. Of those who set out, 79 to 100%
arrived, and hardly any turned back for somebody better. They could go: in 93 to 98% of the moments in which riders were
free, the way to the archers was free or there was one around the others. The half of the riders of I who struck at an
archer at all, with 2,424 gold, got there without having been sent: only 2% of the squads were.

The reason was how captains [choose](#captains-who-choose). For the same health, armoured archers do about as much harm
as heavy infantry, 15.5 against 16.7, and they are further away. That a struck archer no longer shoots, and what a fight
against the wall costs, counts nowhere. No other part of the choice mattered: without loyalty to the last goal, without
company, with less weight on the way, without whims and with the full harm of archers, captains sent free riders at them
in 0 to 1% of the moments. If archers counted twice as much it was 8 to 23%, and four times as much 30 to 73%.

Somebody who led only the riders, and left the rest to the captain, won this against A:

| | captain | straight at the archers | around both wings | around one | both, and others wait |
|---|---|---|---|---|---|
| I, 1,212 gold | 1 | 23 | 24 | 23 | |
| I, 2,424 | 1 | 19 | 45 | 54 | |
| B, 1,212 | 2 | 7 | 12 | 12 | 19 |
| B, 2,424 | 0 | 4 | 8 | 13 | 4 |
| H, 1,212 | 1 | 1 | 6 | 6 | 2 |
| G, 1,212 | 4 | 3 | 7 | 7 | 1 |
| F, 1,212 | 35 | 4 | 8 | 6 | |
| F, 2,424 | 24 | 0 | 13 | 8 | |
| E, 1,212 | 1 | 1 | 0 | 0 | |

### When the ride around pays

```
dotnet run --project src/Covenant.Cli -c Release -- flanks 400 together captains=riders=0
```

fights battles of those captains with several ways to lead riders, over the table and over 28,000 pairs of armies by
lot, and looks for conditions that a captain can see at the start. Half of the battles choose the conditions, and the
other half say what they are worth.

- **Nobody can catch the riders.** This decides. A catcher fights hand to hand and is at least four fifths as fast. If
  the enemy has one, the ride around costs up to 56 battles of 100. Otherwise it wins some, up to 95.
- **There is a wall.** If all enemies shoot, there is nothing to ride around, and the way costs up to 48.
- **Others are there.** An army of riders alone does better if it fights whoever is closest. Up to three fifths of the own
  gold in riders who fight hand to hand is fine. Whoever keeps the wall busy need not be on foot: mounted archers do.
- The room at the wings and how much faster the riders are matter little.

Two more came up when captains tried it in the game:

- **There are enough archers.** Where 6 squads fight at once, A brings its strongest first, and hardly anybody shoots. G
  won 39 of 100 there instead of 45 by riding around. The first army got 60 of 100 villages instead of 64, and lost 23%
  of its strength at a temple instead of 19%. If at least a quarter of the enemies have to be archers, all of that is as
  before. Skirmishers are none, because they stand in front.
- **The battle is not won already.** Whoever is one and a half times as strong wins anyway, and lost more by sending
  riders away: 36% of the first army at lairs of the third tier instead of 34%. Without that it is 35%.

So this is the [rule of all captains](battles.md#how-the-computer-leads-squads), those of a player too: if no enemy can
catch them, at least a quarter of the enemies are archers and a quarter do not shoot, riders are three fifths of the own
army at most, and that is not one and a half times as strong as the enemy, then those go around both wings at the
archers. For mounted archers those who shoot count four times as much meanwhile. The numbers stand in `BattlePlan`.

**The other side answers.** With the ride alone, and with 2,436 gold, D won 0 to 6 of 100 against B, G, H and I instead
of 69 to 98, and C 32 to 44 against G, H and I instead of 81 to 95. So whoever has to expect such a ride sends squads
back to their archers. These were tried, from 200 battles for each meeting:

- Archers for whom riders on their way count twice or four times as much as others changed little, and that not always for
  the better.
- Somebody who stays with the archers from the start helps D most against riders who come: 45 and 60 of 100 against G
  and H instead of 6 and 8. But it costs too much when nobody comes: 27 of 100 for D against H,
  and 16 for C against B.
- To turn back only when riders are 2 tiles ahead of all others costs next to nothing. That is how it is now. At 1
  tile C lost 4 or 5 of 100 against B by it.

This is what the armies with riders won of 100 while [armoured archers](#armoured-archers-alone) still had 3,000 health.
First with captains of both sides who do nothing of this, then **if only their own captain does**, and then if both do:

| | 1,218 gold | champions | 2,436 gold | champions | 6 squads at once |
|---|---|---|---|---|---|
| I against A | 1, **76**, 50 | 20, **46**, 35 | 1, **73**, 44 | 10, **59**, 42 | 0, **0**, 0 |
| I against C | 16, **52**, 11 | 34, **60**, 34 | 17, **96**, 40 | 33, **94**, 71 | 100, **100**, 100 |
| I against D | 49, **100**, 98 | 61, **98**, 95 | 30, **100**, 99 | 51, **100**, 99 | 100, **100**, 100 |
| B against A | 2, **13**, 13 | 29, **66**, 62 | 0, **8**, 7 | 16, **15**, 17 | 0, **0**, 1 |
| B against C | 74, **96**, 80 | 69, **71**, 56 | 53, **99**, 89 | 39, **84**, 79 | 100, **100**, 100 |
| B against D | 73, **100**, 98 | 62, **82**, 55 | 32, **100**, 98 | 37, **97**, 90 | 100, **100**, 100 |
| G against A | 1, **8**, 0 | 14, **16**, 10 | 0, **0**, 0 | 1, **0**, 0 | 45, **46**, 49 |
| G against C | 34, **44**, 12 | 25, **34**, 10 | 4, **65**, 2 | 5, **33**, 1 | 100, **100**, 100 |
| G against D | 42, **60**, 47 | 33, **50**, 31 | 1, **96**, 24 | 8, **80**, 17 | 100, **100**, 100 |
| H against A | 1, **2**, 0 | 10, **15**, 2 | 0, **0**, 0 | 4, **1**, 3 | 6, **8**, 8 |
| H against C | 28, **57**, 8 | 43, **51**, 12 | 18, **62**, 48 | 17, **33**, 29 | 100, **100**, 100 |
| H against D | 25, **85**, 59 | 42, **77**, 40 | 8, **86**, 84 | 17, **61**, 61 | 100, **100**, 100 |

Whoever has the better captain never loses by it: of 210 meetings in each table the worst cost 2 or 3 of 100 battles, and
those that looked worse with 400 were no more than that with 1,600. On average it wins 1 to 3 more of 100 in the open, and
nothing where 6 squads fight at once.

If both captains are alike, everybody has an answer to the wall, and archers behind light infantry pay for it:

| on average | A, before | now | C, before | now | D, before | now |
|---|---|---|---|---|---|---|
| 1,218 gold | 79 | 75 | 45 | 48 | 46 | 37 |
| 1,218 gold, champions | 71 | 69 | 43 | 47 | 50 | 47 |
| 2,436 gold | 85 | 81 | 44 | 38 | 51 | 32 |
| 2,436 gold, champions | 81 | 78 | 46 | 40 | 52 | 39 |

In a campaign it changes little. A careful [beginner](#a-beginner-on-every-level), whose captains ride around, too, wins
109 of 400 games on the normal level, loses 140, and 151 stay open. When it was measured last, with the district of the
thieves and the mages, it was 97, 148 and 155.

**Provisional**: I was meant to win 40 to 65 of 100 against A in the open. Since armoured archers are
[softer](#armoured-archers-alone) it wins more, and that is accepted for now. An answer to the wall may win clearly, as
long as it has answers of its own: on average I must win less than A, and no more than 75. From 400 battles for each
pair:

| | 1,218 gold | champions | 2,436 gold | champions |
|---|---|---|---|---|
| I against A | 92 | 68 | 74 | 79 |
| I on average | 61.5 | 63.5 | 63.6 | 69.0 |
| A on average | 69.1 | 65.9 | 76.5 | 75.7 |
| F against I | 99 | 84 | 100 | 97 |
| N against I | 78 | 84 | 99 | 96 |

Light walls should not lose more than 8 of 100 on average by the ride and the softer archers together. That does not
hold for D, and with 2,436 gold not for C either:

| on average | 1,218 gold | champions | 2,436 gold | champions |
|---|---|---|---|---|
| C, before anybody rode around | 45 | 43 | 44 | 46 |
| C, with the ride | 48 | 47 | 38 | 40 |
| C, now | 45 | 45 | 30 | 35 |
| D, before anybody rode around | 46 | 50 | 51 | 52 |
| D, with the ride | 37 | 47 | 32 | 39 |
| D, now | 36 | 47 | 32 | 38 |

Rangers behind light infantry win 43 of 100 against armies by lot, says `fights 400`, and it was 60. That is because of
the ride: for 1,218 gold they won 62 of 100 against I before, 56 if only their own captain is of today, and 2 if both
are, from 200 battles each.

### Armoured archers alone

No plan helped against these. With champions and 2,424 gold, E, G, I and L won none of 100, however somebody led them,
and F won 37 with the best of ten ways, where the captain won 34. That was measured with captains whose riders fought
like everybody else, but N is no wall to ride around. So this was a matter of numbers. For its price an armoured archer
bore nearly as much as heavy infantry, 128 health behind armour for each gold against 135, struck as hard, and shot. The
price was right among others, where they were worth 164 gold for 170, because there somebody else stands in front.

Trials with 2,424 gold and champions, 400 battles for each pair. The worth is from 400 battles in the [price
report](#measured-prices), and it may be 10% off:

| an armoured archer with | worth, for a price of 170 | N wins on average | F wins against N | mixture nobody can beat |
|---|---|---|---|---|
| nothing changed | 164 | 98 | 34 | 100% N |
| 2,400 health instead of 3,000 | 151 | 87 | 94 | 39% F, 38% L, 23% N |
| 2,400 health, and 265 with the bow instead of 236 | 166 | 93 | 83 | 45% F, 30% L, 25% N |
| 25 armour instead of 45 | 156 | 93 | 84 | 45% F, 30% L, 25% N |
| 25 armour, and 265 with the bow | 170 | 95 | 63 | 55% F, 30% N, 15% L |
| a price of 200 | 157 | 74 | 99 | 39% F, 37% L, 24% I |
| a price of 230 | | 21 | 100 | 32% L, 30% I, 28% E, 10% F |

- Less strength hand to hand does nothing. With 90 instead of 141 they still win all battles against F, from 40 for each
  pair with 1,212 gold.
- A higher price takes them out of the mixture, but then they are worth 22% less than they cost among others.
- Less health for a stronger bow keeps their worth, and light cavalry becomes a clear answer. They stay the best single
  type.

**So they have 2,500 health now instead of 3,000, and shoot with 260 instead of 236**, for the same price. These are the
steps in between with captains of today, for 1,218 gold and with champions, where light cavalry does worst. The first row
is from 400 battles for each pair, the others from 1,600:

| health and bow | F wins against N | I against A | I on average | A on average |
|---|---|---|---|---|
| 3,000 and 236 | 55 | 35 | 59.7 | 69.1 |
| 2,550 and 257 | 69 | 67 | 63.3 | 66.4 |
| **2,500 and 260** | 71 | 71 | 63.9 | 66.1 |
| 2,400 and 265 | 74 | 77 | 65.1 | 65.0 |

- Light cavalry should win at least 70 against them everywhere, and I less than A on average. Only one of these rows
  does both.
- Light cavalry wins all of 100 against them with 1,218 and with 2,436 gold, where it was 92 and 70, and with champions
  70 and 78, where it was 55 and 34. On average N still wins 89 to 94 of 100, and won 93 to 98.
- They are worth 169 gold for 170, and it was 166. Behind infantry they win a little less: 94 of 100 with heavy infantry
  against armies by lot, and 80 with light infantry. It was 96 and 88, from `fights 400`.

Whole campaigns between two equal computers changed a little, from 600 games on each world. Riders of the elves who
charge harder, and the [spells](#spells) that changed, are in these numbers, too:

| | before | now |
|---|---|---|
| First Steps: Order wins, Chaos wins, open | 245, 304, 51 | 277, 276, 47 |
| random worlds | 266, 284, 50 | 287, 281, 32 |
| half of the games end by turn | 37, 34 | 36, 34 |

- Order wins 50.3 of 100 decided games instead of 46.5. On First Steps alone it is 5.5 more, where chance makes about 3.
- No faith moves by more than 3 of 100, from about 370 decided games for each of the eight with a single element. For
  that, two peoples who differ only in their faith played 200 games for each of eight pairs.
- A careful [beginner](#a-beginner-on-every-level) on the normal level wins 475 of 2,000 games instead of 487, loses 801
  instead of 734, and 724 stay open instead of 779. A bold one wins 943 instead of 993 and loses 616 instead of 585. That
  is 3 more defeats of 100 for the careful one, 1 victory less, and 2 or 3 victories less for the bold one. Chance makes
  1.5.

### What champions change

```
dotnet run --project src/Covenant.Cli -c Release -- leaders 4000 AL AK AB
```

From 4,000 battles for each number, with the same champion on both sides, and captains whose riders fought like
everybody else. Now A wins 36 of 100 against B with 1,218 gold and both, instead of 72. What A won of 100:

| | nobody | only his strength | with abilities | with spells | with both |
|---|---|---|---|---|---|
| against L, 1,212 gold | 18 | 30 | 48 | 33 | 49 |
| against K, 1,212 | 68 | 72 | 48 | 70 | 47 |
| against B, 1,212 | 99 | 93 | 77 | 87 | 72 |
| against L, 2,424 | 64 | 65 | 68 | 66 | 71 |
| against K, 2,424 | 57 | 69 | 60 | 67 | 60 |

Heavy infantry stops being an answer to the wall in small battles because of the abilities, 18 of 100, and because of
the champion himself, 12. Spells do 1 to 3. Among abilities it is Heavy Blows, 56 instead of 28 against heavy infantry,
and Stand Together, 47. Against rangers the same two work the other way, 46 and 36 instead of 66.

### What follows

1. **Captains ride around**, and those of the other side answer. Done, see [above](#when-the-ride-around-pays).
2. **Armoured archers are softer and shoot better.** Done, see [above](#armoured-archers-alone).

Two things are left for the designer. Armoured archers alone still beat everybody but light cavalry. And heavy cavalry
has only heavy infantry against it where few fight at once, with 79 of 100, because places there count squads and not
gold.

## First fights

**Provisional**. The army that everybody begins with used to walk over all guards close to its start. Now these are the
aims, and tests hold the first three (`FirstFightTests`):

- The guards of a Great Temple are worth about half of the first army, 40 to 62%. Captains win there in at least nine of
  ten battles, but lose 15 to 35% of the strength of the army. That is always about the same: in nine of ten battles less
  than 1.6 times the average.
- Somebody without any care loses at least a third more there, and at least 35%. That is whoever sends their champion
  ahead and every squad at whoever is closest, and casts no spell. It was half as much again until armies began to
  [stand closer to each other](#how-battles-begin), see below.
- Within three turns of every start, on First Steps and in random worlds, lie at least three places worth up to 35% of
  the first army, four until [villages](#villages-and-towns) became hard to take, one of 40 to 60%, and one of 55 to 75%
  with at least 300 gold in it. Nobody has to attack that one early.
- On the easy level a careful beginner loses no more than [a third of the games](#a-beginner-on-every-level).

```
dotnet run --project src/Covenant.Cli -c Release -- fights 400
```

lets the first army of the eight faiths with a single element attack every group of guards of the first three tiers, 400
battles for each group and each way to lead. "Strength lost" is in percent of the army, and in brackets what one battle in
ten stays below and one in ten goes beyond:

| Guards | worth | captains lose | the careless lose | and win |
|---|---|---|---|---|
| lairs of the first tier, on average | 23% | 6% (4 to 8) | 11% (8 to 14) | always |
| hamlets | 16% | 4% (1 to 9) | 5% (1 to 12) | always |
| **villages** in the beginning | 23% | 5% (2 to 9) | 8% (4 to 14) | always |
| **villages** now, except the closest | 92% | 77% (58 to 93), and win 67% | everybody | hardly ever |
| **temples** in the beginning | 36% | 14% (8 to 21) | 21% (16 to 31) | always |
| **temples** now | 49% | 19% (13 to 26) | 39% (32 to 46) | always |
| 2 bandits, goblin, outlaw archers, all of level 2 | 52% | 19% (15 to 23) | 39% (31 to 49) | always |
| ogre, goblin, outlaw archers | 45% | 23% (17 to 29) | 38% (32 to 45) | always |
| ghost, skeleton, restless dead | 50% | 16% (12 to 21) | 37% (30 to 44) | always |
| 2 skeletons, restless dead, all of level 2 | 50% | 19% (14 to 25) | 41% (36 to 47) | always |
| **lairs of the second tier** in the beginning | 36% | 10% (5 to 16) | 20% (14 to 26) | always |
| **lairs of the second tier** now | 47% | 17% (12 to 23) | 28% (22 to 36) | always |
| **lairs of the third tier** in the beginning | 60% | 34% (15 to 57) | 55% (26 to 100) | 87% |
| **lairs of the third tier** now | 59% | 33% (22 to 47) | 50% (35 to 72) | 98% |
| **a smaller town** before | 85% | 78% (60 to 95), and win 70% | everybody | 9% |
| **a smaller town** now | 113% | 63% (55 to 71) before they retreat, and never win | everybody | never |

- Since armies [begin closer to each other](#how-battles-begin), captains lose as much as before, and the careless lose
  less, because their squads arrive together. The same battles with 27 tiles between the armies and with 16:

  | | captains lose | the careless lose | squads that they lose | they win |
  |---|---|---|---|---|
  | temples, 27 tiles | 21% | 41% | 0.9 | always |
  | temples, 16 tiles | 21% | 35% | 0.1 | always |
  | lairs of the third tier, 27 tiles | 38% | 66% | 2.3 | 82% |
  | lairs of the third tier, 16 tiles | 38% | 50% | 0.7 | 98% |
  | a cave troll with three wolves, 27 tiles | 48% | 98% | 4.8 | 6% |
  | a cave troll with three wolves, 16 tiles | 47% | 53% | 0.6 | always |

- So two groups of temple guards went up to level 2: bandits, who cost the careless least, and skeletons. That brings
  the careless back to 39%, but captains lose more as well. With all four groups of level 2 it is 43%, and 28% for
  captains. No level of the guards makes the difference between both as large as it was.
- What the guards are worth says little about how hard they are. Three bandits with outlaw archers are worth 55% of the
  army and cost captains 21%, and two ogres with a goblin are worth 58% and cost them 49%.
- Captains who send away squads that are nearly gone lose as much strength as the others, but fewer squads: at the
  temples hardly any, instead of one in seven battles. In a cave with a troll it is a small mistake:
  they win 99 of 100 battles there instead of all, and against two ogres 98.
- An army that is badly hurt felt it when its captain no longer [cast spells](#champions-with-abilities). So many of 100
  battles the first army wins with 40% of its health, and in so many its lord falls:

  | | while the captain cast | with his first abilities | now |
  |---|---|---|---|
  | two goblins, wolf riders, outlaw archers | 58, 2 | 12, 22 | 45, 6 |
  | two goblins, two outlaw archers | 59, 0 | 65, 0 | 98, 0 |
  | a cave troll with three wolves | 10, 4 | 7, 1 | 20, 0 |
  | three squads of restless dead | 100, 0 | 100, 0 | 100, 0 |

### What lies around a start

```
dotnet run --project src/Covenant.Cli -c Release -- starts 100 40 10
```

lets five peoples that differ a lot begin on First Steps and in ten random worlds that no test looks at, and lets their
first army attack everything within three turns, 100 times each. In all 55 of these starts at least eight places were
cheap: even in the worst battle that captains play ahead 70% of the army is left. It was ten before
[villages](#villages-and-towns) were hard to take. Two to ten cost more, and at most three would be a defeat, the
smaller town among them. The temple is always less than a turn away. The dangerous lair is the one worth 55 to 75% that
costs most:

| People | temple: captains lose | the careless lose | dangerous lair: captains lose, and win | the careless lose, and win |
|---|---|---|---|---|
| Chaos, Norse humans | 22% | 41% | 44%, 100% | 64%, 80% |
| Order, medieval humans | 19% | 38% | 41%, 100% | 61%, 92% |
| Air, Celtic dwarves | 19% | 39% | 42%, 100% | 63%, 90% |
| Death, medieval elves | 20% | 37% | 42%, 100% | 63%, 88% |
| Earth, Norse humans | 19% | 38% | 41%, 100% | 62%, 90% |

So nobody is stuck, and no people suffers much more than the others. Before the guards grew stronger, the temple cost
captains 13 to 16% and the careless 21 to 23%.

Then somebody who attacks guards up to 62% as strong as their army plays the first 20 turns at the normal level, 500
games in random worlds for each way to lead. This is how strong all of their armies are, and those of the computer player
beside them:

| | turn 5 | turn 10 | turn 20 | the lord fell |
|---|---|---|---|---|
| captains lead | 1513 | 1889 | 2480 | 19% |
| nobody takes care | 1298 | 1620 | 1755 | 61% |
| the computer player | 1556 | 2148 | 3281 | 14% |

- Without care an army is a seventh smaller after five turns, and more than a quarter by turn 20. Before armies began
  [closer to each other](#how-battles-begin) it was a fifth and a third, and the lord fell in 31% and 49% of the games.
- Captains who [end their line in time](battles.md#how-the-computer-leads-squads) and mages for 450 gold changed little of
  that. Right before both, in the same games and as many on First Steps, the lord fell in 16% with captains and in 47%
  without care. Now it is 18% and 52%. All armies stay within a twentieth of what they were. When this was first
  measured, the lord fell less often, in 11% and 24% of the games in random worlds.
- Since people [defend their homes](#villages-and-towns), nobody grows slower. In 500 games in random worlds, right
  before and right after, the armies of whoever lets captains lead were worth 1347 and 1346 on turn 5, 1764 and 1748 on
  turn 10, and 2372 and 2507 on turn 20. The rival had 1380 and 1373, 1970 and 1949, and 2711 and 3395. On First Steps
  the first armies are a little smaller, 1360 and 1225 on turn 5. And the lord of the beginner falls in 12 of 100 games
  within 20 turns instead of in 20, and on First Steps in 13 instead of 35.
- In an earlier run nearly every lord who fell did so in a battle with the rival, on average on turn 16, and none of the
  places around the start ever ended one.
- Computer players take their own temple by turn 20 in 97 of 100 games. When the guards had just grown stronger it was 91,
  before captains [chose whom they fight](#captains-who-choose).
- Before the guards grew stronger, the armies of somebody with captains were worth 2611 on turn 20, and their lord fell in
  17% of the games. Computer players had as much as now. So the normal level has become harder for beginners, which
  [whole games](#a-beginner-on-every-level) show too.

## Villages and towns

**Provisional**. Too few used to defend them: the first army lost nothing but a few wounds in a village, and an open town
of a rival fell to anybody. Now people [defend their homes](settlements.md#home-defence). These are the aims, and
`PopulationCenterTests` hold what such places are worth on the first turn:

- The first army wins about half of its attacks on a village, and pays for it with more than half of its strength. The
  closest village of every start is easier, so that everybody can get one early, but costs much more than before.
- A smaller town never falls to the first army. One that is half as strong again takes it, and pays with more than half of
  its strength.
- A capital in which nothing has been built yet falls to an army twice as strong, and not to one that is only half as
  strong again.
- Later that is still an effort: with every 24 turns all of them gain a level, and guilds, guards and buildings of the
  owner come on top.

```
dotnet run --project src/Covenant.Cli -c Release -- home 40 5 1 13 25
```

first counts who holds the places of 40 random worlds. Then it lets captains lead both sides in 20 of them, 5 battles for
each number. Nobody has an army at the place, and rivals have built nothing. The larger armies are the first one with
light infantry and archers until it is worth 1.5, 2 or 3 times as much. On the first turn they win so often, and lose so
much of their strength when they do:

| Place | worth of its defenders, before and now | the first army | 1.5 times | twice | three times |
|---|---|---|---|---|---|
| closest village, held by nobody | 23%, 56% | 96%, loses 27% | 100%, 14% | 100%, 10% | 100%, 6% |
| any other village of nobody | 22%, 81% | 83%, loses 54% | 100%, 25% | 100%, 18% | 100%, 12% |
| village of a rival | 0%, 86% | 53%, loses 73% | 100%, 27% | 100%, 20% | 100%, 13% |
| smaller town of nobody | 88%, 117% | never | 95%, 56% | 100%, 26% | 100%, 13% |
| smaller town of a rival | 0%, 117% | never | 82%, 60% | 100%, 28% | 100%, 14% |
| capital of a rival, with four guards | 40%, 181% | never | never | 90%, 67% | 100%, 27% |

Before, the first army won all of these battles but those for a smaller town of nobody, where it won 58 of 100 and lost
74%. A village cost it 6% and a capital 7%, and a village or a smaller town of a rival nothing, because nobody was there.

On turn 13 only the bandits and creatures have grown: the first army takes 32 of 100 villages of nobody. On turn 25 all
have. The first army takes 12 of 100 villages of a rival then, one that is half as strong again half to two thirds of the
smaller towns, and one twice as strong a capital in 52 of 100 battles. The armies of computer players are worth three
times the first one by turn 20.

When the captain of the first army got [stronger abilities](#champions-with-abilities), it took 98 of 100 villages of
nobody instead of 67 and lost 44% there instead of 55%. So one more squad holds each of them now, but not the closest
one of every start.

For a while 14 squads defended a smaller town and 17 a capital, for which the first army had to grow to twice and to three
times its strength. Ten and twelve are still many more than before, and [beginners](#a-beginner-on-every-level) and
[whole campaigns](#whole-campaigns) say why it is not more of them.

- Within three days' march of every start lie at least five places of nobody worth up to 35% of the first army, and
  eight at the start in the middle. It was 8 and 11 when villages were among them, in 20 worlds.
- Whoever takes a town has to hold it alone at first. Nobody of its home defence is left, and it takes 5 turns until the
  first squad stands up for the new owner. So whoever loses a town can take it back.
- Everybody gets their first village later, but does not grow slower for it, because a capital begins with 14 followers
  now: see [A beginner on every level](#a-beginner-on-every-level).

## Hamlets that sell raw goods

**Provisional**. Hamlets with raw goods used to bring 2 gold per turn and nothing else until a building worked those up.
Now [those are sold](economy.md#hamlets) for half of what the goods made of them would bring, and all hamlets make about
twice as much. This is from 400 games for each number, on the same worlds right before and after, with

```
dotnet run --project src/Covenant.Cli -c Release -- campaigns 400 only=none,idle
dotnet run --project src/Covenant.Cli -c Release -- buildings 400
dotnet run --project src/Covenant.Cli -c Release -- beginner 400
```

| | First Steps, before | after | random worlds, before | after |
|---|---|---|---|---|
| half of the games end by turn | 39 | 38 | 35 | 35 |
| nobody has won by turn 60 | 31 | 34 | 22 | 25 |
| the computer beats a rival who only ends the turn, on both sides | 799 of 800 | 800 of 800 | 798 of 800 | 798 of 800 |
| buildings that a player builds in a game | 17.7 | 19.7 | 20.3 | 21.0 |
| squads recruited by one player, by the end | 11.3 | 12.4 | 12.5 | 13.3 |
| whoever is stronger on turn 20 wins, of 100 games | 86 | 86 | 78 | 81 |
| whoever has more hamlets on turn 20 wins, of 100 games | 73 | 74 | 61 | 61 |
| the first building for raw goods that a player begins pays back in, turns | 7 | 7 | 9 | 9 |
| the best one on the first turn on which there is any | 13 | 11 | 13 | 13 |

- So players are a little richer, and the games stay the same. Nobody starves more often, and no more games stay open than
  chance allows.
- Whoever has more hamlets on turn 20 wins 67 of 100 games of both worlds together, and it was 67 before, when raw
  goods brought nothing. So what hamlets pay does not seem to decide who wins. Probably whoever is stronger takes more.
- A building pays back once it has earned its price of 75 gold, not counting the turns until it stands. The computer
  begins what pays back soon, so its first one is better than the best one that there is on the first turn. If nothing is
  left over or missing and nobody works there, a market makes 11 gold of flour that sells for 5, so it takes 13 turns. A
  brewery takes 11 then, and each of the three buildings for ore 19. Whatever ends a shortage pays back much sooner. With
  28 food from flour in place of 24 the best one on the first turn takes 11 turns in both worlds, and the rest of this
  table stays the same within what chance allows.
- Beginners do a little worse on the normal level, although the armies of both sides are about 4% stronger there on turn
  20. These are games won, lost and open. Those of the normal level are from the worlds from number 0, 1000 and 2000 on:

  | Level | careful, before | after | bold, before | after |
  |---|---|---|---|---|
  | Easy | 269, 29, 102 | 265, 30, 105 | 310, 17, 73 | 309, 17, 74 |
  | Normal, 1,200 games | 172, 605, 423 | 159, 630, 411 | 408, 481, 311 | 357, 501, 342 |
  | Even | 0, 354, 46 | 2, 366, 32 | 38, 303, 59 | 29, 324, 47 |
  | Hard | 0, 398, 2 | 0, 399, 1 | 3, 396, 1 | 2, 394, 4 |

  Of the games on the normal level that somebody has won, the careful one loses 80 of 100 now and lost 78 before. It
  should not be more than 80, so there was no room left there for anything else that makes rivals richer. Since captains
  [miss less](#what-captains-miss) and mages cost more it is 76.
- The computer thinks about as fast as before. In 12 random worlds with five players, played up to turn 30 with the
  numbers from before and from now on the same machine, a round took 0.49 seconds before and takes 0.47 now. Single worlds
  take up to 45% less or 28% more, because they become other games, so a difference of a tenth could still hide there. The
  only world that `scale` plays takes 21% more.

## Critical hits

Before, one hit in twenty was critical for everybody and did 175%. Now every unit has [its own
chance](battles.md#blows-and-shots), and a critical hit does three times the damage. The other hits of everybody do so
much less that all of them together hurt as before, which the [measured prices](#measured-prices) confirm. The aim is that
nobody knows exactly what a battle costs. One hit may fell a soldier, but should not turn a battle.

The report `fights` of the last section also fights the same battle again and again, 400 times, with captains and
with an army that has all, 70% or 40% of its health. "+-" is the standard deviation: two battles of three are no farther
from the average. "Dice" is what remains of it on one and the same field:

| Guards | health | won, before and now | strength lost | +- | dice | figures lost, and in one of ten battles more than |
|---|---|---|---|---|---|---|
| 3 restless dead | 100% | 100%, 100% | 15.0%, 14.8% | 2.1, 2.4 | 1.4, 1.8 | 1.5 (2), 1.4 (2) |
| | 70% | 100%, 100% | 20.0%, 19.7% | 3.1, 3.5 | 2.0, 2.7 | 2.7 (4), 2.7 (4) |
| | 40% | 100%, 100% | 35.1%, 34.2% | 5.8, 6.8 | 3.9, 4.9 | 6.3 (9), 6.3 (10) |
| 2 goblins, 2 outlaw archers | 100% | 100%, 100% | 24.4%, 23.6% | 4.4, 4.4 | 2.0, 2.2 | 2.8 (5), 2.6 (5) |
| | 70% | 100%, 100% | 36.5%, 35.4% | 8.8, 8.8 | 4.8, 5.0 | 7.5 (13), 7.0 (13) |
| | 40% | 31%, 42% | 50.7%, 52.1% | 13.5, 14.0 | 10.6, 11.0 | 11.6 (16), 11.6 (16) |
| 2 goblins, wolf riders, outlaw archers | 100% | 100%, 100% | 22.6%, 22.5% | 3.9, 4.4 | 2.1, 2.6 | 3.5 (6), 3.5 (6) |
| | 70% | 100%, 100% | 33.0%, 32.8% | 7.3, 7.6 | 3.6, 4.5 | 6.9 (12), 6.9 (12) |
| | 40% | 59%, 58% | 57.7%, 56.5% | 14.0, 14.8 | 9.5, 9.7 | 11.9 (16), 11.9 (16) |
| cave troll, 3 wolves | 100% | 100%, 100% | 34.2%, 34.5% | 7.6, 9.3 | 4.4, 5.2 | 5.7 (9), 6.0 (10) |
| | 70% | 96%, 96% | 49.7%, 50.0% | 13.0, 13.0 | 7.6, 8.9 | 9.3 (14), 9.2 (14) |
| | 40% | 24%, 24% | 61.9%, 61.3% | 11.2, 11.2 | 7.2, 8.1 | 12.3 (17), 12.2 (16) |

- With the same field, dice decide more than before, by 2 to 35% and by 17% on average. That is what critical hits do.
- Over a whole battle hundreds of hits even out. Where everybody meets differs from battle to battle and counts for more
  than the dice, so both together have only grown by 8%. How hard the guards are and how healthy the army is counts
  most: a fight against a strong enemy, or with a wounded army, is far less certain than an easy one.
- Since captains [choose whom they fight](#captains-who-choose), they do not choose the same in every battle, so the same
  field no longer means nearly the same battle. The goblins and archers cost a healthy army 19%, +- 4.5 on other fields
  and 4.2 on the same one.
- Hardly any battle ends the other way because of critical hits. The shares of battles won stay the same but for one: an
  army with 40% of its health beats the goblins and archers in 42% of the battles instead of 31%.

Spells and charges could be critical too before, for 3.75% of their damage. They do that much more now instead. Thorns
do 14% more than before, because one cast was worth only 52 gold for its 60 mana even then. It is worth 54 now.

Archers behind a wall of infantry gain nothing from them. The same report lets such armies fight 400 battles against
armies of the same price, drawn by lot from the nine types of troops. A lead of 10% is as much as if all of their
figures were 10% better, and chance alone makes about 1%:

| Army | won, before and now | lead |
|---|---|---|
| light infantry and archers | 61%, 62% | 2.4%, 2.4% |
| light infantry and armoured archers | 82%, 82% | 4.9%, 5.0% |
| heavy infantry and archers | 65%, 66% | 3.0%, 3.2% |
| heavy infantry and armoured archers | 92%, 92% | 7.3%, 7.6% |
| light infantry and rangers | 42%, 42% | -1.1%, -1.3% |
| light infantry and mounted archers | 44%, 45% | -0.9%, -0.8% |

So armoured archers behind infantry were better than their price before, and still are, within the tenth that prices
allow.

## Whole campaigns

```
dotnet run --project src/Covenant.Cli -c Release -- campaigns 200
dotnet run --project src/Covenant.Cli -c Release -- handicaps 200
```

The first lets the computer play whole campaigns on every world and sums up how often the players meet, when, at what
odds, and who wins. It also plays against someone who only ends the turn. The computer should come for them in nearly
every game, but not in the first turns. It does in 92 to 97 of 100, around turn 30.

Since then the grid of the world became twice as fine, and everybody has half as much health again. Distances, travel
times and sight stayed the same, but no single game is the same as before, so the other numbers on this page are still
the older ones. Since the guards of nobody [grow stronger](#how-dangerous-the-wilderness-stays) and armies
[keep their line](battles.md#how-the-computer-leads-squads), 200 games for each row of the first report and 100 for each
of the second say:

- Between equals, with 400 games on each world, Order wins 418 of 800 games and Chaos 345, and 37 are still open on turn
  60. It is 205 to 179 on First Steps and 213 to 166 in random worlds. Half of these games end by turn 30 and 29. Whoever
  moves first wins 399 and loses 364. That is with [guildhalls](#guildhalls), and right before Order won 403 and Chaos
  355. When [battlefields that fit the armies](battles.md#battlefields) came, it was 408 and 355, and 413 and 350 before
  them. Before captains [chose whom they fight](#captains-who-choose), and before skills and smiths, it was 409 and 324,
  and 67 open, and half of the games ended by turn 34 and 33. Since people defend their homes it is 387 and 352, and 61
  stay open, as told below.
- No single reason for that has turned up. When Order won 415 and lost 323, before the computer filled its army first, it
  still won 196 and lost 170 with the two sides exchanged on First Steps, 237 and 137 there with only their armies
  exchanged, 388 and 342 with the spells of the other, and 425 and 310 with their creatures. Their
  [cultures](#cultures-and-races) are nearly even since, 404 to 352, and Order still wins as often as before. So it is
  probably several small things together. Whoever plays First Steps begins as Order, so it makes the first game easier.
- The computer beats a rival who only ends the turn in 196 to 200 of 200 games.
- A player with the income of the hard level wins 64 of 100 and loses 25, and with all artifacts 76 and 23. The easy
  level has a [report of its own](#a-beginner-on-every-level).
- Whoever builds nothing new wins 161 of 400 games and loses 207, so buildings pay off, as they should. Since they [take
  time](#building-takes-time), they win 196 and lose 197.
- Whoever leaves out the warriors' guild wins 197 and loses 170, which chance allows. Before the computer
  [filled its army first](#the-computer-player), that was 237 and 141, and prices were not the reason: with training at
  half the price it was 230 and 148, and with the heavy armoury and the destriers a third cheaper 228 and 144.
- Whoever begins with two buildings that belong together, and stays with them, wins 54 to 70 of 100 and loses 24 to 35.
  The barracks help the least and the stables the most.

Since Order has [shields and Chaos fights with both hands](#shields-and-both-hands), the first report with 200 games for
each row says nearly the same. Between equals Order wins 204 of 400 games and Chaos 149, and 47 are still open. In the
rows in which the villages of one side pay nothing it is 379 and 327 of 800. Half of the games between equals end by turn
38 on First Steps and by turn 41 in random worlds. The computer beats a rival who only ends the turn in 195 to 200 of 200
games. So the choice did not make Order stronger than it was.

Harder guards at the [first fights](#first-fights) and [critical hits](#critical-hits) hardly changed whole campaigns.
Two equal computer players, 400 games on each world, right before both and right after:

| | First Steps, before | after | random, before | after |
|---|---|---|---|---|
| battles in a game | 41.0 | 41.9 | 39.4 | 39.6 |
| squads recruited | 28.1 | 26.8 | 27.1 | 28.1 |
| lairs cleared that can hold captives | 0.06 | 0.07 | 1.59 | 1.70 |
| half of the games end by turn | 33 | 33 | 33 | 32 |
| Order wins, Chaos wins | 202, 152 | 202, 160 | 199, 174 | 217, 156 |
| still open on turn 60 | 46 | 38 | 27 | 27 |

So computers grow as fast as before. They still attack guards who are worth up to 62% of their army. Order wins more often
than Chaos, 419 and 316 of all these games after and 401 and 326 before. The difference has not grown by more than chance.

People who [defend their homes](settlements.md#home-defence) make whole campaigns longer. 400 games on each world, both
with [healers](#healers), right before and now:

| | First Steps, before | now | random, before | now |
|---|---|---|---|---|
| battles in a game | 42.2 | 46.7 | 39.7 | 43.0 |
| squads recruited | 18.0 | 28.6 | 20.1 | 27.9 |
| squads hired | 10.8 | 15.8 | 10.6 | 14.9 |
| half of the games end by turn | 30 | 35 | 29 | 32 |
| nine of ten end by turn | 56 | after 60 | 50 | 50 |
| Order wins, Chaos wins | 203, 171 | 186, 172 | 206, 173 | 201, 180 |
| whoever moves first wins | 201 | 181 | 187 | 207 |
| still open on turn 60 | 26 | 42 | 21 | 19 |

No more than 5 of 100 games more should stay open than before, and that was the reason for some of the numbers. They were
chosen among these before there were healers, when 16 and 21 games were open without anybody who defends their home:

| Squads that defend a smaller town, a capital | squads that a computer wants first, and in all | open on First Steps | in random worlds |
|---|---|---|---|
| 14, 17 | 16, 20 | 57 | 23 |
| 14, 17 | 10, 12 | 92 | 57 |
| 12, 14 | 16, 20 | 49 | 15 |
| 10, 12 | 16, 20 | 39 | 27 |
| 10, 12 | 10, 16 | 40 | 24 |
| **10, 12** | **10, 14** | **31** | **21** |

An earlier version, before [guildhalls](#guildhalls) and [battlefields that fit the armies](battles.md#battlefields) and
with 14 and 17 squads, tried some more. When all of them gained a level every 12 turns instead of 24, 49 and 28 games
stayed open instead of 33 and 21, and when nobody ever gained one, 40 and 19, with 12 followers at the start instead of
14. A squad every 3 turns instead of every 2 changed nothing, 47 and 22. Rivals who only attack when they are a tenth
stronger, and not already when they are a tenth weaker, left 25 and 12 games open. But against them a
[beginner](#a-beginner-on-every-level) on the normal level lost 379 of 400 games instead of 363, so they stay as they
are.

What a player had or did without decided about as much as before then, in 200 games of the second report for each row.
With the income of the hard level somebody won 64 of 100 games and lost 33, with that of the easy level, fewer defenders
and less courage 4 and 93, and with all artifacts 71 and 27. Whoever built nothing new won 45 and lost 51, and whoever
left out one district won 41 to 51. Whoever began with two buildings that belong together, and stayed with them, won 37 of
100 with the barracks, 47 and 48 with the stables and the archery range, and 56 with the mages' tower.

Now that champions have [abilities](#champions-with-abilities) and [can be dead](#the-fallen), and there are
[workshops](#workshops), these are the numbers from 100 games for each row. With the income of the hard level somebody
wins 69 and loses 25, with the easy level 3 and 94, and with all artifacts 69 and 23. Whoever builds nothing new wins 36
and loses 52, and whoever leaves out one district wins 35 to 48. Whoever begins with two buildings that belong together
wins 47 with the barracks, 55 with the archery range and 56 with the stables.

With the mages' tower and the summoning circle it was 88, and 10 lost. It had been 74 since only mages cast and others
have abilities, and 84 since champions can be dead. The mages were the reason, not the creatures, and
[they cost more now](#what-heroes-are-worth-in-a-campaign): in 400 games such players win 228 and lose 155.

Nor does it change much that only mages cast, and that all others have [abilities](#champions-with-abilities) instead. The
same 400 games on each world, right before that and since:

| | First Steps, before | now | random, before | now |
|---|---|---|---|---|
| battles in a game | 39.6 | 41.5 | 39.0 | 40.7 |
| squads recruited | 19.6 | 22.0 | 22.2 | 24.5 |
| one game in ten, half of them and nine in ten end by turn | 18, 28, 46 | 18, 30, 52 | 19, 29, 47 | 19, 30, 49 |
| Order wins, Chaos wins | 200, 183 | 220, 161 | 218, 170 | 207, 175 |
| still open on turn 60 | 17 | 19 | 12 | 18 |

So games lasted a turn or two longer. With home defence they last longer still. The same 400 games right before
[abilities](#champions-with-abilities) came to it, with the captains who cast, with abilities, and now that
[the fallen](#the-fallen) are dead or injured as well:

| | First Steps, before | with abilities | now | random, before | with abilities | now |
|---|---|---|---|---|---|---|
| battles in a game | 46.7 | 51.5 | 51.5 | 43.0 | 47.6 | 48.6 |
| squads recruited | 28.6 | 33.9 | 34.5 | 27.9 | 32.8 | 33.8 |
| half of the games end by turn | 35 | 43 | 44 | 32 | 36 | 39 |
| Order wins, Chaos wins | 186, 172 | 186, 150 | 159, 157 | 201, 180 | 213, 156 | 190, 158 |
| still open on turn 60 | 42 | 64 | 84 | 19 | 31 | 52 |

So 17 of 100 games had no winner by turn 60 then, and since [rivals finish](#rivals-who-finish) it is 7. It was 12 with
abilities alone, 8 with home defence alone and 6 before that, and the fallen alone [hardly changed it](#the-fallen).
Mostly it is because champions die in victories: when all of them live and no whole squad does, as before, 76 and 24
games stay open. That a computer pays more for champions than they are worth changes nothing, 85 and 53 without it.
These are more than the 5 of 100 games that people who defend their homes were allowed to add.

That was right before [workshops](#workshops), which change nothing about it. With them the same games have 51.3 and 48.1
battles, a player recruits 33.7 and 32.6 squads, half of the games end by turn 43 and 36, and 84 and 53 stay open.
Order wins 171 and 222 of them and Chaos 145 and 125. That is 59 of 100 games that end, as many as with workshops alone.
Without workshops it was 53, and luck moves that by about 3.

What abilities add to it alone is not because of deeds, and other numbers for the computer hardly change it: 66 and 31
games stay open when it fills its army up to 17 squads instead of 14, 70 and 33 with 20, 61 and 21 when it only attacks
rivals who are no stronger than itself, and 66 and 36 when they have to be a tenth weaker.

All of that was before [rivals learned to finish](#rivals-who-finish). A turn of the computer took as long as before:
0.03 to 0.05 seconds in worlds of two to eight players, and 0.08 instead of 0.11 with sixteen (`scale 30 2 4 8 16`, on
one thread of a computer of GitHub).

The numbers below come from the report of the rules with mercenaries and merchants, armies that need half at their own
places, guards who are followers, defence and offence, force and poise, blows that miss, and one reach for all troops of
human size. Between equals, about a fifth of the games have no winner by turn 60, half of them are decided by turn 40 or
41, and Order and Chaos win about as often, 77 and 84 of the 200 games. With 200 games per row it was 165 and 153 of
400.

The second plays random worlds in which one of the two has the income of another level of difficulty, or all artifacts
from the start. Both should decide most of the games between equals, but not all of them. A player with the income of
the easy level, 70% then, wins 23 of 100 and loses 61, with that of the hard level 84 and 9, and with all artifacts 76
and 19. A player whose villages pay nothing wins about 26 of 100 and loses about 52.

Since followers came, both worlds also have rows in which one of the two has no villages near its start, and so no new
followers. That player wins about 20 of 100 and loses about 59, clearly worse than one whose villages pay nothing.
Before guards it was 29 and 52: the places that it takes need guards, and they come out of the followers that it began
with. Since mercenaries came it does a little better, because they take no follower. The computer recruits 8 to 11
squads in a game between equals, and the followers that a player begins with last for most of them. When the towns began
with twice as many followers, a player without villages did as well as its rival in random worlds, 42 to 41, so they
begin with fewer.

Guards need goods every turn, but nobody pays for them. When a squad of guards needed half of what it needs in an army,
the gold for that was missing for recruits: the computer recruited 10 squads in a game on First Steps instead of 13, and
it came for a rival who only ends the turn in 93 to 98 of 100 games. Beginning with 10 followers in the capital instead
of 6, or with room for 2 guards at a Great Temple instead of 4, changed nothing of that. With a quarter of the needs it
came closer, and with a tenth the report with 200 games per row was as close to the one before guards as chance allows,
but for the rows without villages. So guards need a tenth.

After that it plays random worlds in which one of the two never builds anything new, or nothing in one of the districts.
Whoever does without all of them should win about 40 of 100 games: buildings pay off, but an army can make up for them.
Now it is 41 won and 51 lost, and 87 won and 89 lost with 200 games per row. A single district should hardly be missed,
because the gold goes into something else. At 60 of 100 it would be a waste of gold. Without the warriors' guild a
player comes closest to that, with 52 won. Doing without brewing or the temple costs the most, 36 won and 39 or 40 lost.
Half of these games end by turn 39 to 44. Buildings pay back over time, so they are worth more in a longer game.

Then one of the two begins with two other buildings that belong together, instead of the barracks and the archery range
and their guildhalls. The hall of the guild in which it builds stands as well, and its troops only ever come from there:
from the barracks and the light armoury, from the stables and the coursers, from the archery range and its armoury, or
from the mages' tower and the summoning circle. If each of them wins about half of the games, there is more than one
good way to begin. Three of them did, 41 to 47 of 100, but the archery range won 59. Then it was the mages' tower that
won far too often, until [mages cost more](#what-heroes-are-worth-in-a-campaign). The stables won 68 before mercenaries
came. With 200 games per row
they won 123 of 200 then and 98 now. Keeping to one branch helps by itself, and a head start in it helps too, which is
why the computer now buys its buildings for troops in one branch only.

The next two paragraphs are from before mercenaries and merchants [stayed longer](#mercenaries-and-merchants). They
visit both players about equally often: 7.9 and 7.9 times in a game on First Steps, 8.6 and 8.9 times on random worlds,
and with 200 games per row no row differs by more than 0.4. In a game between equals each computer player hires 3 or 4
squads of mercenaries and recruits 5 or 6 squads fewer than before, and buys better trade about once and an artifact
about once. Games between equals end sooner: on First Steps a tenth of them by turn 17 instead of 26, and only 17 of 100
stay open instead of 32. With 200 games per row the second hundred stayed close to before, 21 open instead of 23, so
part of that is chance. Whoever moves first won 46 of the 83 decided games on First Steps and 35 of 78 on random worlds,
which is chance as well.

Since mercenaries and merchants walk the map, a way that is too long for the time that chance gave them takes longer, on
average a tenth of a turn on First Steps and a fifth on random worlds. The report shows 8.2 and 8.2 visits on First
Steps and 8.8 and 8.5 on random worlds. In the rows with a handicap the two players differ by 0.3 at most, except where
Chaos has no villages on First Steps: 8.3 and 8.9. Whoever moves second won 45 of the 80 decided games there, and chance
alone often makes such a difference in a hundred games.

[Captives](world.md#captives) from strong lairs are a surprise now and then, and decide no games. The workflow
"Simulate" played 200 games per row. In random worlds both players together clear 2.6 lairs of the third and fourth tier
in a game and free 0.56 captives, about one in two games. These games do not end sooner or later than without captives:
the middle of them ends on turn 38 in both rows, and 15 stay open instead of 10, a difference that chance makes easily.
A player for whom nobody waits in any lair wins 94 and loses 96, while the other one frees 0.30 captives in a game. Since
guards grow, both together clear 1.7 such lairs and free 0.36 captives, and without captives it is 44 and 47 of 100.

On First Steps nobody was freed in any of these games. Only two lairs there are that strong, both hold an artifact at
first, and the computer clears one of them in about every fourth game. So on that map somebody can only wait there after
other creatures have moved in.

CI prints both tables for every pull request, and the one with [cultures and races](#cultures-and-races) too. A hundred
games per row are right to about 5 of 100. The workflow "Simulate" plays more: with 400 it is 2 or 3 of 100. With changes
like `only=none,building` it plays only the rows that have one of these words, which takes less time.

### What units do for their gold in whole games

```
dotnet run --project src/Covenant.Cli -c Release -- units 150 80 2
dotnet run --project src/Covenant.Cli -c Release -- units 80 80 2 without=lion,rogue
```

[Prices are measured](#measured-prices) in battles, but in a whole game somebody has to pay for a squad, bring it to a
battle and get it home again. So one of two computers never pays for a kind of unit, not even for a mercenary, and the
other one plays as usual. Both play each of 80 random worlds from either side, with [castles](world.md#castles) and up to
turn 80. Of the 160 games for each row 126 to 144 were won. Without any difference it would be half of them, and chance
alone is good for 8 or 9 points up or down.

| Never pays for | wins, of 100 | what the other one spends on it |
|---|---|---|
| light infantry | 53 | 3.5% |
| light and heavy infantry | 55 | 4.6% |
| archers | 46 | 3.9% |
| armoured archers | 50 | 0.9% |
| skirmishers | 52 | 1.6% |
| all three kinds of riders | 50 | 2.4% |
| goblins | 50 | 15.4% |
| wolf riders | 43 | 11.3% |
| wolves | 53 | 4.4% |
| bandits | 53 | 4.5% |
| outlaw archers | 56 | 3.7% |
| lions | 51 | 10.1% |
| marble guardians | 48 | 5.4% |
| unicorns | 50 | 2.8% |
| warriors | **37** | 7.1% |
| rogues | **39** | 7.3% |
| mages | **36** | 6.7% |

- No troops and no creatures here are too cheap or too dear by more than chance allows. Wolf riders are the closest to it,
  and of 14 such rows one will often be as far off without any reason.
- Heroes are worth much more than their price, each kind of them, which [was known](#what-heroes-are-worth-in-a-campaign).
  That waits for the designer.
- **What this does not tell**: a computer draws its recruits by lot, so it spends little on what needs a costly building
  first. Heavy infantry was 0.7% of the gold for squads in 150 games, and heavy cavalry 0.4%. Nobody can say from
  so few of them what they are worth in a game.

The first form of the report lists what each kind does and loses in battle, as a share of what it is worth, and whether
winners pay for more of it than losers. Whoever shoots or stands behind others loses less, so it only helps to compare
those who fight in the same way.

## Mercenaries and merchants

```
dotnet run --project src/Covenant.Cli -c Release -- travellers 800 players=2 only=computers swap
```

The report counts what travellers bring to each player in random worlds. With `swap` every world is played once for
every place in the turn order, with the peoples moved on by one, so that nobody takes the people for the turn order.
"Before" are the old numbers, `stay=3,stayMost=3,roamLeast=4,roamMost=10`: 3 turns at every place, and 4 to 10 between
two of them. Both play the same games with all other rules of now, so armies deal with travellers on the road in both:
800 with two players and 120 with four. All players are computers, and the games go up to turn 80:

| For each player | two players, before | now | four players, before | now |
|---|---|---|---|---|
| Time that travellers spend at places | 30% | 51% | 27% | 42% |
| Turns at each place, and on the road between two | 2.8 and 6.6 | 3.9 and 3.7 | 2.9 and 7.6 | 4.3 and 6.0 |
| Turns that begin with mercenaries for hire at a place | 28% | 46% | 31% | 42% |
| Turns that begin with a merchant at a place | 28% | 49% | 31% | 44% |
| Visits in a game | 6.7 | 8.5 | 13.2 | 13.2 |
| Mercenaries hired, and how many of them on the road | 4.3 and 0.7 | 6.1 and 0.5 | 6.9 and 1.0 | 8.9 and 0.8 |
| Squads recruited | 12.3 | 11.2 | 27.8 | 26.0 |
| Better trade, artifacts and sets bought | 1.4, 0.8 and 1.0 | 1.7, 0.9 and 1.0 | 3.0, 0.8 and 1.3 | 3.3, 0.8 and 1.2 |
| Games that are over by turn 80 | 796 of 800 | 790 of 800 | 69 of 120 | 79 of 120 |
| Turn on which half of the games are over | 29 | 29 | 73 | 71 |

Nobody gains from their place in the turn order, as far as 1,600 games can tell. With the numbers of now, whoever moves
first wins 756 of them and whoever moves second 819, and chance alone makes a difference of up to 80 in 19 of 20 such
reports. In the first 800 games it is 363 to 427, and in the other 800 it is 393 to 392. With the numbers from before it
was 398 to 398. Both begin 46 and 45% of their turns with mercenaries for hire, have 8.4 and 8.5 visits and hire 6.1 and
6.2 squads. The ready-made Chaos wins more of these games than Order: 59 of 100 now, 935 to 640, and 56 of 100 with the
numbers from before, 448 to 348. Chance alone can make that difference, but 800 games are too few to be sure. With four
players it is 20, 22, 12 and 25 of the 79 decided games, and 18, 20, 14 and 17 of 69 before, which is chance as well.

Before armies could deal with anybody on the road, and before another band took the place of one that was hired, a
computer player hired 3.2 squads in a game with two players and recruited 13.0. On the same 400 worlds it is 6.2 and
11.4 now.

A beginner who follows simple rules against one computer player hires 7.1 squads in a game instead of 4.2, and wins 46 of
400 games instead of 42. Those games were played before and after all of it was built, on the same worlds.

- Travellers go to a place drawn by lot, and half of the places where they come have 3 followers or fewer. So most stays
  are short, and only few are long. That is why 4 turns at the least instead of 3 changes little: 55% of the time at
  places, and 6.1 squads hired.
- Most ways take longer than the 1 to 3 turns of chance, because a traveller walks 14 tiles of open ground in a turn. So
  the shares hardly depend on that chance any more. With four players the ways between them are longer, which is why
  travellers there still spend more than half of their time on the road.
- Since merchants set out with sets, and sell them on the road as well, a computer player buys about one in a game with
  two players. That was 0.3 in random worlds before.

## How dangerous the wilderness stays

```
dotnet run --project src/Covenant.Cli -c Release -- wilderness 200 turnsPerLevel=10 squadsPerTier=3
```

lets the computer play whole campaigns. Every ten turns it takes the player with the strongest army and counts the
places of nobody that this army could reach within five turns of marching. A place is a match for it when its guards are
worth 60 to 90% of the army. Against that many an army wins [most battles](#how-often-captains-are-right), but loses a
third to a half of its strength. Without the last two words the report only measures the rules as they are.

Before, all guards stayed as they were on the first turn, and only newcomers in empty lairs gained levels. Then everybody
began to [grow stronger](world.md#lairs-and-roaming-creatures), after every 8 turns at first, and computers to
[attack them sooner](#the-computer-player). 200 games for each row, places on average:

| World | Turn | Army, before | weaker | a match | stronger | Army, now | weaker | a match | stronger |
|---|---|---|---|---|---|---|---|---|---|
| First Steps | 10 | 1,120 | 8.3 | 2.7 | 0.5 | 1,105 | 7.4 | 2.4 | 1.8 |
| | 20 | 1,694 | 5.4 | 0.5 | 0.2 | 1,675 | 3.3 | 2.2 | 0.7 |
| | 30 | 2,213 | 7.8 | 0.1 | 0.1 | 2,293 | 6.3 | 1.5 | 0.4 |
| | 40 | 2,571 | 11.6 | 0.0 | 0.0 | 2,573 | 10.0 | 1.6 | 0.6 |
| random | 10 | 1,313 | 12.9 | 2.9 | 0.5 | 1,310 | 10.6 | 3.8 | 2.0 |
| | 20 | 2,042 | 10.9 | 0.5 | 0.1 | 2,064 | 8.2 | 2.5 | 1.1 |
| | 30 | 2,314 | 14.9 | 0.5 | 0.2 | 2,302 | 10.2 | 3.0 | 2.5 |
| | 40 | 2,562 | 19.4 | 0.1 | 0.0 | 2,606 | 14.2 | 3.5 | 2.8 |

- Three or four matches on every turn were the aim. Random worlds come close to three. First Steps has only eight
  dangerous places, two of them towns, so there are about two at most.
- Something weaker is always there as well, above all hamlets and lairs of the first tier. After 40 turns the strongest
  group in any of those is still worth no more than two thirds of the army that everybody begins with. That was so for
  villages, too, until people [defended them](#villages-and-towns).
- When they only grew after every 10 turns, there were fewer matches on turn 20 in random worlds, 1.9 instead of 2.7 with
  the rivals of that time.
- With room for three squads per tier instead of four, there are 2.7 and 2.2 matches on turns 30 and 40 in random worlds
  instead of 3.0 and 3.5, and with two squads 2.2 and 1.8. When only levels grow, it is 1.2 and 0.8.
- Computers still find as much to beat as before. That player takes 9, 4 and 1 places by force in the first three times
  ten turns on First Steps, and 8, 5 and 2 in random worlds, with and without the rule. But they beat fewer dangerous
  lairs, those of the third and fourth tier: both together 1.3 in a random game instead of 2.6. With room for three squads
  per tier it is 1.4, and with two 1.9, but then a grown army finds only half as many matches at the end.
- Games do not take longer. After turn 40, 176 of these 400 games still went on, and 188 without the rule.
- Both halves of the table were measured before armies [kept their line](battles.md#how-the-computer-leads-squads) and
  before 15 prices changed with that. With both, the strongest army is worth 1,391, 1,901, 2,205 and 2,491 on First
  Steps and finds 3.3, 1.7, 1.7 and 1.4 matches. In random worlds it is worth 1,538, 2,251, 2,447 and 2,627 and finds
  3.0, 2.3, 3.2 and 3.1. After turn 40, 142 of 400 games still go on.

With the guards of the [first fights](#first-fights) everybody grows after every 6 turns, and those far from every start
begin with higher levels. Before and now, 200 games for each row, on average for every player and not only the strongest:

| World | Turn | Army | weaker | a match | stronger | beaten in ten turns |
|---|---|---|---|---|---|---|
| First Steps | 10 | 1,727, 1,741 | 10.0, 10.5 | 1.6, 1.1 | 0.0, 0.1 | 8.9, 8.9 |
| | 20 | 1,994, 2,075 | 4.8, 4.4 | 0.9, 1.2 | 1.3, 1.1 | 3.7, 3.9 |
| | 30 | 2,180, 2,214 | 7.0, 6.3 | 1.4, 1.3 | 1.8, 2.1 | 0.6, 0.7 |
| | 40 | 2,404, 2,557 | 10.1, 9.2 | 1.8, 1.5 | 1.9, 2.4 | 0.3, 0.3 |
| random | 10 | 1,822, 1,838 | 13.5, 13.3 | 2.1, 2.2 | 0.8, 0.8 | 7.9, 7.9 |
| | 20 | 2,338, 2,432 | 9.3, 9.2 | 2.0, 2.2 | 1.7, 2.6 | 3.8, 3.9 |
| | 30 | 2,409, 2,511 | 11.5, 10.9 | 2.7, 2.4 | 3.7, 4.5 | 1.3, 1.1 |
| | 40 | 2,478, 2,416 | 14.0, 12.7 | 3.0, 2.8 | 4.7, 7.3 | 0.4, 0.4 |

- Computers take as many places as before, and their armies grow as fast.
- There are no more matches than before, but in random worlds more places stay out of reach for a while. For the strongest
  player that is one place more on turns 20 and 30, and two more on turn 40. The strongest guards in reach are worth
  2,475, 3,082 and 4,352 then instead of 1,945, 2,485 and 3,029, so there is always somebody whom not even a great army
  should attack.
- After turn 40, 120 of 400 games still go on, 119 before.

Since then many rules have changed, and at last people [defend their homes](#villages-and-towns). Again on average for
every player, in 200 games on each world:

| World | Turn | Army | weaker | a match | stronger | beaten in ten turns |
|---|---|---|---|---|---|---|
| First Steps | 10 | 1,670 | 8.6 | 2.4 | 0.2 | 9.1 |
| | 20 | 2,243 | 3.5 | 0.9 | 0.8 | 4.4 |
| | 30 | 2,583 | 4.9 | 0.9 | 1.3 | 1.4 |
| | 40 | 2,803 | 7.5 | 1.0 | 2.4 | 0.5 |
| random | 10 | 1,856 | 12.8 | 3.4 | 1.1 | 7.8 |
| | 20 | 3,062 | 9.2 | 1.9 | 1.9 | 5.3 |
| | 30 | 3,118 | 10.9 | 2.3 | 4.2 | 1.5 |
| | 40 | 2,969 | 12.9 | 2.9 | 8.1 | 0.4 |

- Computers beat as many places of nobody as before, and more of them between turns 10 and 30, because villages and towns
  have to wait until an army is large enough.
- After turn 40, 118 of 400 games still go on.

### Rivals who finish

**Provisional**

In 17 of 100 games between two computers nobody had won by turn 60, though one of them was often far ahead. The report
`wars 400 from=1000` plays 400 other games on each world and tells the story of every one that stays open. Three things
stood out. Armies followed others that marched as fast as they did. The stronger one often knew no town of its rival any
more and wandered around. And armies were thrown away, because a computer attacked with nine tenths of the strength of
the others. This is how its attacks on towns of its rival ended in all 800 games, before and now:

| strength of the attacker, of that of the defenders | 90% | 100% | 110% | 120% | 130% |
|---|---|---|---|---|---|
| attacks, before | 190 | 181 | 142 | 109 | 137 |
| won | 15% | 41% | 67% | 79% | 94% |
| attacks, now | 30 | 99 | 94 | 173 | 163 |
| won | 17% | 56% | 74% | 87% | 97% |

So a computer does [four things](world.md#the-computer-player) in another way now, and two more follow below. They came
one after the other, and each row has all of those above it. 400 games on each world, always the same ones:

| | open on First Steps | in random worlds | half of the games end by turn | Order wins, Chaos wins, of all |
|---|---|---|---|---|
| before | 84 | 53 | 43, 36 | 393, 270 |
| goes for towns before armies that it cannot reach on the same day | 54 | 44 | 43, 37 | 409, 293 |
| comes to towns, villages and temples of rivals with 1.2 times what they have there, and with a little less in every turn after its patience has ended | 57 | 36 | 43, 36 | 408, 299 |
| its smallest army looks for their towns once the leading one has six squads | 32 | 22 | 39, 34 | 414, 332 |
| **attacks armies only when it is at least as strong** | **38** | **23** | **39, 35** | **378, 361** |

- In the 800 other games it is 30 and 23 instead of 70 and 47. So of all 1,600 games 7 of 100 are still open, and it was
  16: 8 or 9 of 100 on First Steps and 6 in random worlds.
- Order wins 51 of 100 games that end now, and it was 59. Luck moves that by about 2.
- Wars begin earlier, because somebody finds out where the others live. Half of the players have met by turn 15 on both
  worlds, and it was 18 and 20. A player recruits 22 and 25 squads instead of 34 and 33 in a game, both together fight 48
  and 47 battles instead of 51 and 48, and workshops equip 4.5 and 3.5 squads of a player instead of 7.3 and 4.9.
- The second step alone does not end more games. It is there so that nobody throws an army away. Why it asks for less
  with time: when it always wanted 1.2 times as much, somebody who never leaves home lost only 226 of 400 games on the
  normal level instead of 328, because nobody ever came for them.
- In most games that are still open the leading armies take the towns of each other in turns, while hardly anybody is at
  home. In 46 of the last 53 that happened four times or more after turn 30.
- What makes one of two computers stronger decides more, because more games end. In 100 random worlds for each row of
  `handicaps 100` a computer on the easy level wins 1 and loses 97, it was 3 and 94. On the normal level it is 17 and 81
  instead of 22 and 67, and on the hard one 82 and 16 instead of 69 and 25. In all 28 rows 124 of 2,800 games stay open
  instead of 324. These numbers are with the last two steps below as well.
- In worlds of sixteen players a turn of the computer takes 0.19 seconds and not 0.15, because scouts look at the whole
  world. With up to eight it is 0.02 to 0.11, and was 0.02 to 0.09.

Whoever only stayed at home was harder to beat after these four steps. A full army went to the town that it knew, saw
that the army there was too strong, turned away, forgot that army at once and came back, in some games for thirty turns,
and took nothing else meanwhile. So a computer now remembers for ten turns whom it saw at a place of a rival, and
whoever is too weak for the towns that they know goes for creatures and free places first. These are other worlds than
above, from number 2000 on, and the same ones in each column. Still open on turn 60:

| | games | before | four steps | **with these two as well** |
|---|---|---|---|---|
| two computers on First Steps | 800 | 182 | 63 | **71** |
| two computers in random worlds | 800 | 100 | 36 | **42** |
| somebody only ends the turn, on First Steps | 200 | 1 | 6 | **0** |
| the same in random worlds | 200 | 4 | 11 | **0** |
| a beginner on the normal level never leaves their capital | 400 | 68 | 93 | **19** |
| a careful beginner | 400 | 154 | 153 | **147** |
| a bold one | 400 | 126 | 102 | **94** |

- The careful and the bold beginner together won 201 of their 800 games before, and win 203 now. In 800 more, from number
  3000 on, it was 183 and is 173. The first army comes to the one who never leaves home on turn 35 in the middle instead
  of 32, and half of those games end by turn 36 instead of 38.
- Between two computers Chaos wins 727 of the games that end and Order 760. Before it was 557 and 761.
- Armies come to somebody who only ends the turn on turn 30 and 28 in the middle, and it was 26 and 27. In the usual
  worlds of `campaigns 100` that player has always lost by turn 60, too, in 400 of 400 games and not in 393.
- Two more things did not help. Armies of up to 20 squads for whoever is too weak for a town, and squads before all
  buildings that do not pay for whoever hunts and is too weak: with both, 56 of 800 games between two computers stay open
  in worlds from number 3000 on. Without them it is 53, and it was 55 with the four steps alone.
- A computer that leads 40 squads thinks 0.41 seconds in a whole turn instead of 0.34, and 0.85 instead of 0.83 with 100
  squads. The longest that it thinks about one order is 0.04 seconds instead of 0.03. That is on one core, without
  battles.

These were tried and left out, before those last two steps. Luck alone moves each number by about 6:

| With the first two steps, and everybody for whom the leading army has no room looks for towns, not only the smallest army | open on First Steps | in random worlds |
|---|---|---|
| nothing else | 35 | 31 |
| three squads guard each place, not one. Order won 423 games then and Chaos 319 | 31 | 27 |
| whoever has lost their last town first takes a weaker one of a rival close by | 38 | 31 |
| squads who wait for others wait in a town with few defenders | 34 | 33 |
| armies are only attacked by whoever is at least as strong, as now | 32 | 20 |
| that, and the search begins with four squads, not six | 38 | 28 |
| that, but armies are only attacked by whoever is a tenth stronger | 44 | 35 |
| that, but at towns it is enough to be as strong, too | 37 | 24 |
| that, but armies that nobody can reach are still followed as before | 52 | 37 |
| that, but armies that nobody can reach come after everything else, creatures too | 42 | 33 |
| that, and a leading army that hunts fetches an artifact only on the same day | 31 | 18 |

Before anybody looked for towns, others were tried as well: three squads stay in a town that was taken, a second large
army, armies of up to 24 squads, small armies that meet the others before they hunt, and a leading army that stays in a
town until others hold it. None of them ended more games than luck can do, and with the last one 147 stayed open instead
of 93. A computer that buys the dearer one of two recruits is harder for [beginners](#a-beginner-on-every-level), who won
157 of 800 games instead of 179, and still left 117 games open.

## The computer player

```
dotnet run --project src/Covenant.Cli -c Release -- opponents 400 patience=10 buildingOdds=3000
```

lets a computer player with another number in `opponent` of `content/base/rules.json` play against the usual one, on
every map and in random worlds. This is how the numbers were found, one after the other, with 400 games for each row.
Back then everybody hunted for rivals after turn 25. The last row shows what luck alone can do:

| Whoever does this instead | wins of 100 games, First Steps | in random worlds |
|---|---|---|
| hunts for rivals after turn 10, not 25 | 35 | 32 |
| builds no counting houses, breweries, smithies and temples at all | 36 | 43 |
| builds them only if they pay for themselves in 6 turns, not in 8 | 39 | 42 |
| attacks rivals only when it is 20% stronger, not already 10% weaker | 46 | 48 |
| attacks guards only when it is 2.5 times as strong, not already twice | 39 | 20 |
| buys one of the other buildings in 3 of 10 cases, not in 7 | 42 | 40 |
| buys buildings for troops in every branch, not only in one | 24 | 26 |
| stops wherever it likes, even beside a much stronger enemy | 42 | 51 |
| nothing | 46 | 53 |

Preferring buildings that unlock troops, or the most expensive squad that can be recruited, did not help either, in 400
games each.

The creatures of a people show who it is, but they need a second branch of buildings, and that costs games when it comes
too early: who wanted creatures from the start in a quarter of its purchases won 142 of 350 decided games. Once three
buildings of its own branch stand, it costs less. In 200 games for each number in each world, against somebody who then
wants them in half of its purchases:

| Wants nothing but creatures | won and lost, First Steps | in random worlds | creatures in a game |
|---|---|---|---|
| never | 101 and 75 | 101 and 72 | 0.7 and 0.9 |
| in a quarter of its purchases | 91 and 81 | 96 and 82 | 2.4 and 3.0 |
| in all of them | 85 and 89 | 80 and 89 | 5.8 and 7.8 |

Two equal players came out as far apart as 79 and 93, so only the first row is more than luck. Every computer player
wants them in half of its purchases, so none has an advantage, and rivals bring about four creatures. A rival who called
none would be somewhat harder to beat, but all of them would look alike.

Since squads come first, as below, it wants them in four of five purchases, which again makes three or four a game.

New troops cost what they are worth, so a building for them only makes an army stronger once no more squads fit into it.
Back then twelve were the most that the computer wanted in one. Before that, the computer drew lots between buildings
and squads from the first turn on. 300 games in each world against that one, which called 3 to 4 creatures a game:

| Until its army has this many squads, they come first | won and lost, First Steps | in random worlds | its creatures |
|---|---|---|---|
| 6 | 160 and 117 | 139 and 139 | 3.8 |
| 8 | 168 and 101 | 141 and 128 | 3.1 |
| 10 | 178 and 93 | 145 and 130 | 2.4 |
| 12, a full army | 189 and 89 | 148 and 126 | 1.6 |
| 10, but whoever wants creatures may build before that while none can come | 162 and 106 | 151 and 132 | 2.2 |
| the same, and it wants creatures in four of five purchases, not in half | 164 and 102 | 155 and 129 | 3.3 |

The last one stayed. It wins 319 of these 600 games and loses 231, and calls about as many creatures as before. With 10
squads and without that exception, none of six rivals with only a capital and a temple called one within 60 turns.

Rivals should also differ in their troops and in when they come. That costs strength, too. 300 games for each row,
against somebody who does both and prefers its own troops in two of three purchases:

| Whoever does this instead | won and lost, First Steps | in random worlds | own troops in a game |
|---|---|---|---|
| never prefers the troops of its own branch | 147 and 94 | 136 and 114 | 2.2, not 4.9 |
| hunts for rivals after turn 25, not after 20 to 35 | 121 and 135 | 127 and 122 | the same |
| both | 153 and 101 | 146 and 105 | 2.1, not 4.9 |

Own troops are those that nobody has at first. They are worth their price in a battle, but the buildings for them come
first, so an army of cheap troops is larger early on. Patience makes no difference that is more than luck.

With 800 games for each number, half of them in random worlds, whoever prefers its own troops in half of its purchases
won 345 and lost 319 against the same rival, and in a third of them 356 and 303. So it is half of them now: that costs
hardly more than luck can do, and a rival still brings four or five such squads. Whoever draws every branch as often,
whatever the culture, won 333 and lost 333, so the favourite of a culture costs nothing.

Squads that find no room in the largest army used to wander the world one by one, until somebody met them. Now they
gather at home first and only take what nobody defends. That costs strength as well, because meanwhile they beat nobody.
Again in 800 games for each number, whoever let them set out alone won 366 and lost 285 against a rival whose squads
waited until they were five, and with three it was 332 and 301. So they wait until they are three. Before they were
allowed to take empty places on the way, five of them lost 257 and 382.

Whoever lost their last town used to run from place to place, and the winner walked after them. Now they go for a town
with all that is left, and who hunts a rival goes for towns and the army of a lord first. The reports call the time from
the first player without a town until the end the chase. 400 games for each number, the same worlds before and after:

| | chase, the middle of the games | the middle of the games ends by turn | nobody has won by turn 60 |
|---|---|---|---|
| First Steps | 14 turns, now 5 | 48, now 41 | 86, now 55 |
| random worlds | 10 turns, now 4 | 46, now 39 | 73, now 41 |

In one of ten games the chase still takes more than 27 and 20 turns.

Since people [defend their homes](#villages-and-towns), a town asks for a larger army. So 14 squads fill one instead of
12, and squads still come first until there are ten. 400 games for each number in each world against that rival:

| Whoever does this instead | won and lost, First Steps | in random worlds |
|---|---|---|
| wants 20 squads in one army, and buys them first until it has 16 | 219 and 137 | 238 and 137 |
| attacks villages and towns of nobody when it is 1.6 times as strong, not 1.25 times | 159 and 210 | 188 and 197 |

So a computer that gathers more would be harder to beat, as before. But then a [beginner](#a-beginner-on-every-level)
loses even more often to it on the normal level, and [more games](#whole-campaigns) between equals never end.

So building up first beats rushing. Whoever leaves out what pays for itself falls behind, and so does whoever is too
careful. But even more patience changes nothing any more. Neither does it matter for how many turns the gold should
last, or if a building may take 12 turns to pay for itself. That was before buildings [took
turns](#building-takes-time).

There was a rule once that an army waits until its wounds have healed. Whoever waited for 95% of their strength lost 6 of
10 games against someone who waited for 80%. Not waiting at all was just as good as that, so the rule is gone.

The guards of nobody grow stronger with time, so it should not pay to wait long before an attack on them. It does not. 400
games in each world with that rule, against somebody who does what stands in the second column:

| Attacks guards of nobody when it is | against | won and lost, First Steps | in random worlds |
|---|---|---|---|
| 2.5 times as strong | twice as strong | 98 and 174 | 113 and 178 |
| 1.6 times as strong | twice as strong | 185 and 112 | 163 and 137 |
| 1.4 times as strong | 1.6 times as strong | 151 and 150 | 180 and 130 |
| 1.25 times as strong | 1.6 times as strong | 158 and 136 | 168 and 130 |

So it is 1.6 times now and not twice. Less than that wins a little more often, but hardly more than luck can do: two
equal players came out at 148 and 145, and at 159 and 145.

## Building takes time

```
dotnet run --project src/Covenant.Cli -c Release -- buildings 400
```

tells what computer players build and when. Since buildings [take turns](settlements.md#building-takes-time), and any
number can be under way at once, whole games changed. This is from the same 400 games in each world, before and after.
For each first thing it says how many of 100 players ever had it, and the turn on which the middle one of them did:

| | First Steps, before | after | random worlds, before | after |
|---|---|---|---|---|
| the middle of the games ends by turn | 26 | 28 | 28 | 32 |
| nobody has won by turn 60 | 17 | 22 | 15 | 20 |
| buildings that a player builds in a game | 14.3 | 13.8 | 15.8 | 18.2 |
| gold that a player keeps at the end of a turn | 82 | 75 | 93 | 85 |
| first new kind of troops | 61, 16 | 63, 11 | 68, 12 | 66, 14 |
| first heavy troops | 18, 21 | 15, 20 | 19, 13 | 14, 21 |
| first creature | 30, 27 | 22, 31 | 38, 24 | 42, 26 |
| first spells | 35, 24 | 36, 27 | 46, 22 | 69, 21 |
| first industry with all three buildings | 72, 18 | 28, 31 | 62, 20 | 38, 29 |
| whoever is stronger on turn 5 wins, of 100 games | 56 | 63 | 60 | 60 |
| whoever is stronger on turn 10 wins, of 100 games | 64 | 61 | 65 | 66 |
| whoever is stronger on turn 15 wins, of 100 games | 78 | 80 | 78 | 72 |
| whoever is stronger on turn 20 wins, of 100 games | 88 | 92 | 85 | 80 |

With armies without a largest size, shared experience and hiring on the road as well, the middle of the games ends by
turn 31 on First Steps and by turn 30 in random worlds, and 21 and 15 of 400 are still open on turn 60. A player builds
15.6 and 17.1 buildings in a game, and half of them have at least seven under way at once at some time. Whoever is
stronger on turn 20 wins 80 and 84 of 100 games.

Luck alone moves numbers like these by about 5 of 100. So games last a few turns longer, and more of them are still open
on turn 60. New troops come as early as before, but the last building of an industry comes about ten turns later and
to far fewer players. That is what the turns are for. Whoever is stronger early does not win more often than before.

The computer had to learn to plan with this. Each row is 400 games, half of them in random worlds, against somebody who
does what stands in the second column. They were played on the way here, so both sides planned a little differently than
the computer does now. A difference of less than 40 games can be luck:

| Whoever does this | against | won and lost |
|---|---|---|
| builds what pays for itself within 10 turns, the turns until it stands included | within 14 | 208 and 164 |
| within 18 | within 14 | 186 and 181 |
| within 24 | within 14 | 169 and 210 |
| builds nothing that brings gold | within 10 | 179 and 204 |
| has one building under way that brings no gold | two of them | 207 and 168 |
| has four | two of them | 192 and 180 |
| has any number | two of them | 189 and 181 |

With only one such building at a time the computer perhaps won a little more often, but its towns stayed poor: 8 and 9
buildings in a game. So it has any number of them, like every player can, and with a small army it keeps enough gold for
its next squad.

**What is still open:** whoever builds nothing new wins 196 of 400 games against this computer and loses 197. Before it
was 170 and 208. So it is about even now, but a player who builds should win. Shorter turns or lower prices did not
change that by more than luck can do, so both stayed as they are. These rows are from the same 400 worlds, with
everything else the same, while the computer still counted followers from other places once for every building:

| What is different | whoever builds nothing new won and lost |
|---|---|
| nothing | 204 and 184 |
| large upgrades take 5 turns, not 6, and the last of every branch 6, not 8 to 10 | 195 and 182 |
| everything that brings no gold costs a third less | 197 and 192 |
| the computer never prefers creatures or the troops of its own branch | 180 and 213 |

So variety seems to be what costs games. But without it a rival calls hardly any creatures, and all of them look alike.

### Guildhalls

Since the guilds of the warriors and the thieves [begin with a hall](settlements.md#guilds), a town needs one more
building before its first troops. A capital and a town begin with both halls, so it should make no difference there. The
report above says whether it does, again from the same 400 games in each world, before and after:

| | First Steps, before | after | random worlds, before | after |
|---|---|---|---|---|
| the middle of the games ends by turn | 30 | 30 | 30 | 29 |
| nobody has won by turn 60, of 400 games | 26 | 16 | 16 | 21 |
| buildings that a player builds in a game | 15.1 | 15.3 | 16.5 | 16.2 |
| first new kind of troops | 60, 15 | 60, 15 | 57, 16 | 55, 15 |
| first heavy troops | 11, 20 | 14, 25 | 10, 17 | 10, 19 |
| first creature | 25, 30 | 23, 32 | 40, 27 | 36, 26 |
| first spells | 42, 26 | 41, 27 | 60, 21 | 59, 21 |
| first industry with all three buildings | 32, 31 | 32, 31 | 32, 30 | 31, 29 |

Luck alone makes such differences. What a computer player draws by lot depends on how many squads and buildings it has,
and two more buildings give it other lots. When the halls did not count for that, every number of the report stayed
exactly as it was before. That was tried once, before battlefields came. So a computer player has to pay for a hall too
seldom for anybody to see it, and spells, creatures and heavy troops wait for nothing longer than before. The price of
50 gold and the 3 turns can stay.

Those who begin with two other buildings and [keep to one branch](#whole-campaigns) have the hall of their guild as well.
In 400 random worlds for each row, against somebody who builds as usual:

| Whose troops only ever come from | won and lost before | after |
|---|---|---|
| the barracks | 168 and 217 | 171 and 216 |
| the mages' tower | 241 and 147 | 244 and 143 |
| the archery range | 213 and 173 | 202 and 185 |
| the stables | 222 and 164 | 202 and 182 |

A [careful beginner](#a-beginner-on-every-level) in 400 other random worlds wins 270 games on the easy level, 77 on the
normal one and 22 on the hard one, and won 252, 72 and 22 right before. A bold one wins 297, 113 and 44, and won 289, 97
and 47. None of these differences is larger than luck alone makes them.

### Healers

[Healers](settlements.md#healers) stand in the mages' guild and ask for its tower. Everything here was measured when they
also brought back heroes who had fallen. [Temples](settlements.md#temples-bring-back-the-dead) do that now, and
[the fallen](#the-fallen) have numbers of their own. The report above from the same 400 games in each world, before
healers and with them:

| | First Steps, before | with healers | random worlds, before | with healers |
|---|---|---|---|---|
| the middle of the games ends by turn | 30 | 30 | 29 | 29 |
| nobody has won by turn 60, of 400 games | 16 | 26 | 21 | 21 |
| buildings that a player builds in a game | 15.3 | 15.8 | 16.2 | 16.7 |
| first new kind of troops | 60, 15 | 61, 15 | 55, 15 | 54, 15 |
| first heavy troops | 14, 25 | 13, 23 | 10, 19 | 10, 21 |
| first creature | 23, 32 | 26, 33 | 36, 26 | 36, 26 |
| first spells | 41, 27 | 42, 27 | 59, 21 | 60, 21 |
| first industry with all three buildings | 32, 31 | 30, 31 | 31, 29 | 31, 30 |
| healers | | 35, 28 | | 47, 20 |

So the game goes on as before. A player loses 1.3 heroes in a game on First Steps and 1.5 in random worlds, half of them
of level 1 to 3, and 15 of 100 players bring at least one of them back. The computer has healers heal an army only 0.4
times in a game. If only one of the two has built healers, that one wins 162 of 311 games.

- At first the computer built them, and the tower, as soon as it had gold to spare. Then only 47 of 100 players on First
  Steps ever had a new kind of troops instead of 62, because many of them began with the same tower. So it only built a
  tower for healers once a hero of level 3 or more had fallen, and never does since temples bring those back.
- Nobody has to have them. In 1,600 random worlds a computer that never builds healers wins 782 games and loses 743
  against one that does. When both build them, it is 780 and 752 in the same worlds.
- A computer that pays half as much more for a hero, or no more than 60% of what they are worth, that has an army healed
  once a fifth of it is hurt, or that builds healers after any hero has fallen wins as often as the usual one: between
  176 and 196 of 400 games in all eight rows of the report `opponents`, and loses 182 to 201.
- Since warriors no longer have mana, a captain adds less strength than he costs from level 4 on. A computer that pays up
  to 1.6 times as much wins 356 of 800 games against one that does not, and loses 351. So it does, and heroes with
  experience come back as before.
- Healing is no way to learn faster. In 400 random worlds of the report [`learning`](#how-fast-armies-learn) a champion
  alone gets back every turn, wherever they are, what healers would give them at their place. Even so they beat 22.1
  places by turn 40, where one without healers beats 21.4 and one with six squads 26.0. They are level 7.4 by then, and
  the one without healers is 7.1.
- A [careful beginner](#a-beginner-on-every-level), who never goes to healers, loses 49 of 400 games on the easy level,
  283 on the normal one and 373 on the hard one, and lost 52, 286 and 367 before. That was before people
  [defended their homes](#villages-and-towns).
- What is in the table and about the beginner was measured again when healers came together with guildhalls and the new
  battlefields. The other numbers are from before that.

### Taverns and spies

**Provisional**

What a [tavern](settlements.md#the-tavern) and [Intelligence](settlements.md#intelligence) change in whole games.
"Before" is the version right before both, in which magic in the sets of merchants costs as much as now. Both columns
come from the same 400 games for each row, in the worlds from before their places kept out of the water, so other
numbers on this page and later runs do not fit to these:

| won, lost, open, or what the row says | before | with both |
|---|---|---|
| First Steps, Order against Chaos (`campaigns 400 only=none`) | 160, 197, 43 | 162, 196, 42 |
| whoever moves first wins, there and in random worlds | 186, 191 | 187, 196 |
| the middle of the games ends by turn, there and in random worlds | 39, 35 | 39, 35 |
| squads recruited and hired in a game, First Steps | 25.6, 17.4 | 25.3, 17.5 |
| the same in random worlds | 26.6, 16.0 | 26.1, 15.9 |
| nothing different for one of two computers (`handicaps 400 only=nothing`) | 193, 190, 17 | 196, 185, 19 |
| one of them never builds in the thieves' guild (`only=Thieves`) | 185, 184, 31 | 194, 177, 29 |
| one of them begins with the barracks (`only=only`) | 156, 230, 14 | 163, 223, 14 |
| with the mages' tower | 223, 157, 20 | 224, 158, 18 |
| with the archery range | 207, 161, 32 | 200, 166, 34 |
| with the stables | 219, 163, 18 | 221, 159, 20 |
| one of two computers never wants a workshop, First Steps (`opponents 400 workshopsAfter=99`) | 179, 180, 41 | 180, 180, 40 |
| the same in random worlds | 194, 182, 24 | 194, 181, 25 |
| a careful [beginner](#a-beginner-on-every-level) on the normal level (`beginner 400 income=5500,home=8000`) | 59, 189, 152 | 91, 154, 155 |
| a bold one | 134, 143, 123 | 199, 114, 87 |
| one who never leaves home | 0, 379, 21 | 0, 381, 19 |

- **Between computers nothing changes.** Chance alone puts two rows of 400 games about 14 victories apart, and up to 28 in
  19 of 20 cases. All rows about computers are closer than that.
- A computer builds a tavern seldom and late: 3 of 100 players on First Steps do, in the middle on turn 24, and 13 of
  100 in random worlds on turn 18. One of 200 builds the second step, and nobody the third (`buildings 400`). A computer
  that may not build any wins 191 games and loses 189.
- Nobody has to have one. A computer that builds a tavern before anything else wins 188 games and loses 197 against one
  that does not (`handicaps 400 only=first`). With Intelligence first it is 195 and 190, although it has no use for
  what its spies tell.
- Mercenaries were more than a third of all new squads before, and still are: 41 of 100 on First Steps and 38 in random
  worlds. A tavern brings nobody more visits. In 800 games up to turn 80 it is 9.8 for each player with it and 9.9
  before, with 7.9 and 7.9 squads hired (`travellers 800 players=2 only=computers swap`).
- No report can say what Intelligence is worth to a person, because the simple rules of the beginner do nothing with a
  warning. Nobody has measured it.

**Beginners win more with a tavern, mostly because of what travellers tell.** The beginner
of the report builds whatever is cheapest once nothing pays any more, so half of them have the tavern by turn 7. The
same 400 games for each row, with the options behind `beginner 400 income=5500,home=8000`:

| | careful: won, lost, open | bold: won, lost, open | knows the capital of the rival by turn 20 |
|---|---|---|---|
| no tavern (`never=base:tavern`) | 59, 186, 155 | 138, 144, 118 | in 34 and 46 games |
| with taverns | 91, 154, 155 | 199, 114, 87 | in 393 and 395 |
| travellers only tell what they saw on the same day (`memory=0`) | 70, 168, 162 | 173, 134, 93 | in 45 and 51 |
| the tavern before anything else (`first=base:tavern`) | 97, 149, 154 | 184, 109, 107 | in all |
| the same for 100 gold instead of 50 (and `base:tavern.price=100`) | 78, 163, 159 | 198, 116, 86 | in all |
| **who knows that capital from the first turn on, no tavern** (`knows=1 never=base:tavern`) | **75, 183, 142** | **185, 120, 95** | in all |
| **who knows it, with taverns** (`knows=1`) | **91, 154, 155** | **199, 115, 86** | in all |

- With two players every traveller comes straight from the other one, so nearly always the first visit tells where the
  rival lives, in the middle on turn 13. Without a tavern this beginner finds that capital in 191 and 230 of 400 games
  by turn 60, because they only go to places that they know and look around when nothing is left to do.
- By turn 20 the careful one has hired 4.4 squads for 637 gold without a tavern and 4.5 for 650 with one, and the bold
  one 4.9 for 711 and 4.8 for 700. On turns 5, 10 and 20 their armies are within 3 of 100 as strong as without it, and
  they earn the same but for 2 gold. So up to then it is not the hiring. The price does not matter much either: for 100
  gold a tavern that is built at once still brings 276 victories in both columns together, and 281 for 50.
- Knowing where the rival lives from the first turn on brings 16 and 47 victories without any tavern. That is half of
  what a tavern gives the careful one, and three quarters of what it gives the bold one.
- Whoever knows it anyway wins 16 and 14 games more with a tavern, which chance alone could make as well. It is nearly
  the same if they only know what stood there on the first turn (`knows=60`): 75 and 185 without one, 91 and 199 with one.
- So there may be a second reason. Without old news a tavern still brought 11 and 35 victories more, and by turn 60 these
  beginners have hired 0.8 and 0.4 squads more. No run has told that apart from chance.
- A computer gains nothing by a tavern, probably because it looks for its rivals itself. Once its leading army has six
  squads, its smallest other army [goes and looks](world.md#the-computer-player) until it has seen a town of one. It
  only knows what a player in its place would know.
- A careful beginner loses 63 of 100 games that somebody has won on the normal level, instead of 76. No more than 80 are
  meant to be.

### Elite squads in whole games

**Provisional**

What the [district of the warriors and the mages](settlements.md#what-two-guilds-build-together) changes in whole games.
"Without" is the same version, in which nobody has the district (`with:base:warriors-and-mages=0`). Its games are the
same as those of the version before, to the last number. Both columns are the same 400 games for each row:

| won, lost, open, or what the row says | without | with it |
|---|---|---|
| First Steps, Order against Chaos (`campaigns 400 only=none`) | 162, 196, 42 | 165, 196, 39 |
| random worlds, Order against Chaos | 165, 208, 27 | 172, 207, 21 |
| whoever moves first wins, there and there | 187, 209 | 189, 219 |
| the middle of the games ends by turn, there and there | 39, 34 | 38, 34 |
| the same with the second rank of both guilds from the start, First Steps | 160, 213, 27 | 162, 212, 26 |
| the same in random worlds | 182, 203, 15 | 195, 191, 14 |
| nothing different for one of two computers (`handicaps 400 only=nothing`) | 189, 184, 27 | 184, 195, 21 |
| one of them never builds in the new district | | 184, 195, 21 |
| one of them begins with the barracks (`only=only`) | 172, 203, 25 | 175, 203, 22 |
| with the mages' tower | 232, 155, 13 | 211, 169, 20 |
| with the archery range | 206, 174, 20 | 201, 168, 31 |
| with the stables | 234, 138, 28 | 230, 153, 17 |
| one of two computers never wants a workshop, First Steps (`opponents 400 workshopsAfter=99`) | 180, 180, 40 | 185, 177, 38 |
| the same in random worlds | 188, 194, 18 | 201, 181, 18 |
| a careful [beginner](#a-beginner-on-every-level) on the normal level (`beginner 400 income=5500,home=8000`) | 88, 141, 171 | 95, 148, 157 |
| a bold one | 194, 110, 96 | 201, 109, 90 |
| one who never leaves home | 0, 377, 23 | 0, 375, 25 |

- **Between computers nothing changes.** No row is more than 5 of 100 decided games away from the one beside it. The
  farthest is the mages' tower with 56 of 100 instead of 60.
- A careful beginner loses 61 of 100 games that somebody has won, and it was 62.
- **Whoever chooses the district wins as often as the others.** One in seven computers does. In 1,200 games on each world
  (`campaigns 1200 only=none`) they win 140 and lose 152 on First Steps, and 170 and 159 in random worlds. That is 48 and
  52 of 100. In the first 400 of the games on First Steps alone it is 39, so a few hundred games are not enough to tell.
  With the second rank of both guilds from the start it is 50 and 49.
- **But they hardly ever get as far as an elite squad.** None of 214 who chose the district recruited one in 800 games.
  With the second rank of both guilds from the start it was 3 of 235. Two of 100 players build the Monument, in
  the middle on turn 35 on First Steps and 37 in random worlds, and one in 100 has elite barracks or magic stables by
  turn 42 to 47 (`buildings 400`). Nobody has built a third step. So these numbers say that the district does no harm,
  and nothing about how good elite squads are in the hands of a computer.
- The third rank of both guilds is there more often, because the district asks for it: 3 to 4 of 100 players have the
  guildhall III and 1 to 2 the tower III, and before hardly anybody did.
- A computer that begins with the elite barracks and all they ask for wins 232 games and loses 138. The five buildings
  that it gets for that cost 475 gold, and other openings get two, so it only says that one can win with elite
  squads.
- **The faiths are no further apart than before, but this cannot show 10%.** They should be no more than 10% apart in
  strength on turn 40. With the second rank of both guilds from the start, every faith meets two others in random
  worlds, 200 games each (`peoples 200 only=faith`). In the games that go on by turn 40, the strongest faith has 6% more
  strength than all of them on average, and the weakest 10% less. Without the district it is 12% more and 10% less. So
  both are more than 10% apart. But a row has only about 60 such games, and the two rows of the same faith differ so
  much that chance alone sets the strongest and the weakest of eight about 18% apart. Of the games that somebody has
  won, each faith wins 44 to 56 of 100 both with the district and without, and it moves none of them by more than 4.
- All of this was measured with the Elite Guard from before it became [faster](#elite-squads). Computers have so few of
  them that nothing here depends on that.

**The district of the thieves and the mages** came later. The same 400 games for each row, "without" with
`with:base:thieves-and-mages=0`, and both with the numbers that elite shooters have now:

| won, lost, open, or what the row says | without | with it |
|---|---|---|
| First Steps, Order against Chaos (`campaigns 400 only=none`) | 165, 196, 39 | 169, 202, 29 |
| random worlds, Order against Chaos | 172, 207, 21 | 160, 216, 24 |
| whoever moves first wins, there and there | 189, 219 | 182, 196 |
| the middle of the games ends by turn, there and there | 38, 34 | 37, 35 |
| nothing different for one of two computers (`handicaps 400 only=nothing`) | 184, 195, 21 | 190, 186, 24 |
| one of them never builds in the new district | | 190, 186, 24 |
| a careful [beginner](#a-beginner-on-every-level) on the normal level (`beginner 400 income=5500,home=8000`) | 95, 148, 157 | 97, 148, 155 |
| a bold one | 201, 109, 90 | 198, 121, 81 |
| one who never leaves home | 0, 375, 25 | 0, 373, 27 |

- **No side gains by it.** Order wins 46 of 100 decided games on First Steps as before, and 43 instead of 45 in random
  worlds.
- **Whoever moves first wins less often.** In random worlds it is 52 of 100 decided games instead of 58, and on First
  Steps 49 instead of 52. The first is more than the 5 of 100 that a change may move, but it goes towards even, so it
  stays.
- **More computers go for a district of two guilds, and they do not lose by it.** Of 1,600 computers 390 draw one of the
  two, and with the first one alone it was 214. They win 193 games and lose 170. Those who draw the Shared hall win 109
  and lose 81.
- **They do not collect branches either.** Whoever draws such a district wants [two
  branches](world.md#the-computer-player). Of these 390, 86 build something for troops in two or more, and the second
  one is there in the middle on turn 36 on First Steps and 27 in random worlds. Of the 1,210 others 192 build in a
  second branch as well. Nearly all of them do it for the creatures of their people: without that wish it is 25 of 603
  (`campaigns 200 only=none with:creatureOdds=0`).
- Elite squads are as rare as before: no more than 2 of 100 who drew one of the districts recruited one from there. So
  these numbers do not say how good elite shooters are in the hands of a computer.
- Two to three of 100 players have the Shared hall, in the middle on turn 41 on First Steps and 34 in random worlds, and
  about one the elite range (`buildings 400`). A single one of 1,600 has built its third step.
- A careful beginner loses 60 of 100 games that somebody has won, and it was 61. A bold one wins 62, and it was 65.
- The columns "without" for one of two computers and for beginners are those of the first district above.

### Scrying in whole games

**Provisional**

What the [scrying chamber](settlements.md#scrying) is worth to a [beginner](#a-beginner-on-every-level) on the normal
level. The beginner looks where most land is unseen, as long as a quarter of such a circle or more is new. After that
they look at the closest army or place of the rival in reach that they know. The same 400 games for each row, with the
options behind `beginner 400`:

| won, lost, open | careful | bold | one who never leaves home |
|---|---|---|---|
| no chamber (`income=5500,home=8000`) | 97, 148, 155 | 198, 121, 81 | 0, 373, 27 |
| a chamber from the start, and nobody looks (`scrying=off income=5500,home=8000,base:scrying-chamber.stands=1`) | 97, 130, 173 | 221, 99, 80 | 0, 372, 28 |
| the same, with a look every 3 turns (without `scrying=off`) | 104, 122, 174 | 213, 110, 77 | 0, 372, 28 |
| with a look every turn (`base:scrying-chamber-3.stands=1`) | 104, 138, 158 | 220, 99, 81 | 0, 372, 28 |
| **no tavern** (`never=base:tavern`), and no chamber | 64, 196, 140 | 145, 141, 114 | 0, 376, 24 |
| no tavern, a chamber from the start, and nobody looks | 55, 178, 167 | 142, 137, 121 | 0, 366, 34 |
| **no tavern, with a look every 3 turns** | **81, 143, 176** | **187, 109, 104** | 0, 366, 34 |
| no tavern, with a look every turn | 96, 148, 156 | 186, 108, 106 | 0, 366, 34 |
| the whole way to the chamber before anything else (`first=base:scrying-chamber`) | 76, 174, 150 | 185, 124, 91 | 0, 381, 19 |

- With `stands=1` the building stands in both capitals from the first turn on, and both pay its crystal. So only the
  rows with and without looks can be compared with each other. Beginners who leave home look 17 to 18 times in a game
  with the first step, and 36 to 38 times with the third.
- **Whoever has a tavern wins no more games by looking.** The careful and the bold one together win 318 games of 800
  without a look, 317 with one every 3 turns and 324 with one every turn. Travellers tell on turn 13, in the middle,
  where the rival lives, and these beginners probably need to know little more.
- **Without a tavern it is worth much.** There it is 197 games without a look, 268 with one every 3 turns and 282 with
  one every turn. Chance alone puts two such sums about 20 apart, and up to 40 in 19 of 20 cases. By turn 60 the two
  know the capital of the rival in 547 games instead of 436, although it is out of reach from their own. They only go to
  places that they know, and a look probably shows them more of those.
- So for somebody who plays like this, the chamber is a second way to what a tavern tells for 50 gold. It takes much
  longer. Whoever goes for it before anything else looks for the first time on turn 23, in the middle, and has an army
  of 2328 instead of 2706 on turn 20 (careful), or 2444 instead of 2761 (bold). They win 34 games of 800 fewer, which
  chance alone could make as well.
- Whoever never leaves home gains nothing by it, because they do nothing with what they see.
- **Nothing changes for anybody who does not build it.** `campaigns 400 only=none` and `beginner 400
  never=base:scrying-chamber income=5500,home=8000` give the same numbers as the version before, to the last one. The
  beginner never gets that far without being told to, and the computer does not build it.
- No report can say what it is worth to a person who looks before they march, or who sees an army come. The simple rules
  of the beginner do neither, and nobody has measured it.

### Libraries of one town in whole games

**Provisional**

What it changes that a [library only teaches the mages of its town](settlements.md#who-learns-in-a-library). Before, every
library and every tower was there for all mages of a realm, as long as it had them.

**One rule against the other.** `handicaps 400 only=libraries` plays two computers that are equal, except that one of them
still has the old rule. These are the games that this one won, lost and left open:

| won, lost, open for the old rule | First Steps | random worlds |
|---|---|---|
| spells and mana only for the mages of a town (**the rule**) | 178, 187, 35 | 197, 176, 27 |
| the same in 1,600 games | | 743, 770, 87 |
| spells only for them, mana for all mages of the realm on both sides | 179, 187, 34 | 200, 176, 24 |

- **Neither rule is better for a computer.** In the 1,600 games the old one wins 27 games fewer than it loses, and chance
  alone makes up to 76.
- **Whose mana it is makes no difference either.** So there is one rule for both, which a player can say in a sentence: a
  mage has the spells and the mana of the town that they come from.
- Both computers hire their mages in one town and build everything for them there, so the old rule had little to give
  them. These games say nothing about somebody who spreads mages and libraries over several towns.

**The version before against this one**, the same 400 games for each row:

| won, lost, open | before | now |
|---|---|---|
| First Steps, Order against Chaos (`campaigns 400 only=none`) | 169, 202, 29 | 171, 195, 34 |
| random worlds, Order against Chaos | 160, 216, 24 | 163, 209, 28 |
| a careful [beginner](#a-beginner-on-every-level) on the normal level (`beginner 400`) | 97, 148, 155 | 97, 147, 156 |
| a bold one | 198, 121, 81 | 197, 122, 81 |
| one who never leaves home | 0, 373, 27 | 0, 374, 26 |
| Air against Chaos (`peoples 400 only=faith`) | 197, 183, 20 | 187, 192, 21 |
| Chaos against Death | 182, 198, 20 | 192, 182, 26 |
| Death against Earth | 185, 190, 25 | 181, 198, 21 |
| Earth against Fire | 189, 192, 19 | 188, 196, 16 |
| Fire against Life | 194, 184, 22 | 195, 182, 23 |
| Life against Order | 185, 193, 22 | 175, 197, 28 |
| Order against Water | 182, 186, 32 | 188, 188, 24 |

- **No faith gains or loses by it.** Of the games that somebody has won, no row moves by more than 4 of 100, and chance
  alone moves one by up to 7. The last row, Water against Air, was 191, 188 and 21 before. The run with the new rule was
  over its time before it got there.
- **Beginners win as often as before**, on every level that was measured both ways: on the easy one 349 and 361 games
  instead of 348 and 363, and on "Even" 5 and 56 instead of 6 and 58.

**What a mage of a second town is worth.** All of this is for level 1, and a mage costs 450 gold in either town. The
last column is measured like [the spells](#spells), from 300 battles, on average for the eight faiths with a single
element:

| the town has | spells | mana | gold that all of the mana is worth |
|---|---|---|---|
| only a mages' tower | 1 of 6 | 240 | 153, from 142 to 161 |
| a library as well | 3 | 240 | 154, from 146 to 172 |
| the larger one | 5 | 300 | 175, from 159 to 190 |
| the great one | 6 | 360 | 192, from 172 to 214 |

- **A mage from a town with nothing but a tower gets a fifth less out of their mana** than one from a town with all
  libraries, 39 gold of 192. For somebody who costs 450 that is a weaker mage, but no useless one: they fight, ward and
  tend the wounded like any other, only with less mana. In the [strength](#strength) of an army their mana counts 168
  instead of 252.
- The first library adds next to nothing in the hands of a captain, because the mana stays the same. A player gets two
  more spells to choose from, and this does not measure what that is worth.
- The other town can also have libraries of its own. All three cost 400 gold and 10 crystal per turn, take 19 turns, and
  teach everybody who has come from there, also those who are far away.
- So it pays to have one town for the mages, and to call the next one there, even if it is a longer way to the army.

**The turn of a computer takes no longer.** 60 whole games (`campaigns 30 only=none`) took 702 and 724 seconds of
processor time before, and 656 and 695 now, in turns on the same computer. A single game can take longer or shorter,
because it goes on in another way.

### The fallen

**Provisional**

```
dotnet run --project src/Covenant.Cli -c Release -- fallen 200 injuries=0 injuries=200
```

counts [who goes down](battles.md#the-fallen) in whole campaigns in random worlds, up to turn 60: 200 games between two
computer players, and 200 more for each of the two [beginners](#a-beginner-on-every-level) on the level "Even". With
`injuries=0` whoever goes down is dead, and `injuries=200` doubles every chance. Between two computer players that gave
the first three columns before champions had [abilities](#champions-with-abilities), and the rule gives the last one
since:

| | nobody lives | the rule | twice the chance | the rule, with abilities |
|---|---|---|---|---|
| of 100 champions who fight in a victory, go down | 1.5 | 1.3 | 1.2 | 2.0 |
| and are dead | 1.5 | 1.0 | 0.6 | 1.5 |
| of 100 champions who fight in a defeat, are dead | 61 | 65 | 62 | 56 |
| whole squads that go down in a victory | 0.39 | 0.38 | 0.41 | 0.44 |
| of 100 of those, only injured | 0 | 33 | 64 | 32 |
| champions of one player who die in a game | 3.0 | 2.7 | 2.3 | 3.8 |
| of those, brought back | 0.95 | 0.84 | 0.60 | 1.4 |
| players without any champion for more than five turns | 4% | 2% | 2% | 3% |
| half of the games end by turn | 32 | 33 | 31 | 36 |
| nobody has won by turn 60, of 200 games | 14 | 12 | 7 | 16 |

What follows is the rule with abilities.

- In campaigns champions rarely die in a victory, because captains only go for whoever is clearly weaker. At lairs,
  hamlets, temples and villages hardly anybody does, and at the first town of a player one in a hundred.
- It is another thing in large and even battles. By squads on both sides together, this many of 100 champions go down in
  a victory and are dead after it:

  | | up to 8 | 9 to 16 | 17 to 24 | 25 or more |
  |---|---|---|---|---|
  | computer players | 0.8, 0.6 | 0.6, 0.4 | 2.1, 1.5 | 12, 9 |
  | a careful beginner | 0.3, 0.3 | 0.2, 0.2 | 1.7, 0.7 | 47, 37 |
  | a bold beginner | 0.9, 0.4 | 0.5, 0.3 | 4.2, 3.2 | 32, 22 |

  Beginners win few battles that large, 140 and 177 in 200 games. In a defeat the computer loses 38, 66, 56 and 54 of
  100.
- **Levels hardly count.** Nobody comes near the level where a chance reaches 75%. The best champion and the best squad
  of a computer player, and the average of all of them, on the turns that are left:

  | | best champion | all champions | best squad | all squads |
  |---|---|---|---|---|
  | turn 10 | 3.2 | 2.5 | 2.8 | 1.9 |
  | turn 20 | 4.4 | 3.0 | 3.9 | 2.5 |
  | turn 40, in 77 of 200 games | 4.2 | 2.9 | 5.0 | 3.3 |
  | turn 60, in 17 of 200 games | 4.8 | 3.1 | 7.2 | 3.8 |

  On these turns no computer player was above level 8 with a champion, or above 10 with a squad. So champions have a
  chance of 25 to 32%, and squads one of 30 to 48%. Squads learn a little more slowly at first, but the best of them are
  ahead of the champions from turn 40 on, most likely because champions die and new ones begin at level 1.

**Temples.** The report `buildings`, from 400 games on each world, when healers brought back champions, since temples do,
and now that champions have abilities as well:

| | First Steps, healers | temples | now | random worlds, healers | temples | now |
|---|---|---|---|---|---|---|
| champions that a player loses in a game | 2.2 | 2.5 | 3.6 | 1.9 | 2.4 | 3.5 |
| of those, brought back | 0.64 | 0.96 | 1.8 | 0.35 | 0.81 | 1.5 |
| players who bring back any | 23% | 38% | 53% | 18% | 34% | 52% |
| players who build healers | 52% | 31% | 37% | 56% | 41% | 46% |
| half of the games end by turn | 35 | 36 | 44 | 32 | 33 | 39 |
| nobody has won by turn 60, of 400 games | 42 | 47 | 84 | 19 | 20 | 52 |

With abilities, but healers instead of temples, a player lost 3.1 and 2.7 champions and brought back 1.1 and 0.7. So
abilities cost more champions than the new rule about the fallen.

"Now" is right before [workshops](#workshops). They change none of it: with them a player loses 3.4 and 3.5 champions and
brings back 1.6 and 1.5, 52 of 100 players on either world bring back any, and 37 and 43 build healers. Half of the games
end by turn 43 and 36, and 84 and 53 of 400 have no winner by turn 60.

**Hurt champions draw back.** Everybody goes for champions, so in an even battle that captains win, most champions went
down. That was no loss while the winner carried them away. Now captains
[keep them behind the others](battles.md#how-the-computer-leads-squads) once they have less than a third of their health.
From 2,000 battles against captains of before with the same army:

| | 3 squads | 8 squads | 12 squads |
|---|---|---|---|
| of 100 champions, go down in a battle that their side wins, before | 54 | 81 | 94 |
| now | 39 | 61 | 80 |
| battles won, before | 65.0% | 75.7% | 75.9% |
| now | 64.2% | 75.5% | 75.8% |
| battles won, if they draw back whenever the others are worth 80% of the enemy | 46.4% | 34.4% | 38.9% |

- They have to win without the champion, or it costs far more battles than champions. That is why the others have to be
  worth a tenth more than the enemy. With as much as the enemy fewer champions go down, 32, 47 and 61, but they win 1 to 2
  of 100 battles less. Whether a champion turns back with a quarter, a third or half of their health changes nothing.
- In the first battle for a village, which is about even, the lord of the [first army](#first-fights) is not there any
  more after 22 of 100 battles that captains lead, won or lost. It would be 32 if nobody drew back, and was 13 while the
  winner carried them away. Whoever fights without any care loses them in 90, and lost them in 70. With
  [abilities](#champions-with-abilities) it is 21 for captains, and whoever fights without any care wins none of these
  battles and always loses the lord.

**Beginners.** 400 games on the level "Even" for each row, won, lost and open, before champions had abilities:

| | careful | bold |
|---|---|---|
| before, when champions never died in a victory | 12, 315, 73 | 64, 269, 67 |
| nobody who goes down lives | 9, 308, 83 | 53, 260, 87 |
| the rule | 6, 319, 75 | 46, 295, 59 |
| **the rule, and hurt champions draw back** | **7, 322, 71** | **51, 293, 56** |
| twice the chance, without drawing back | 9, 326, 65 | 69, 272, 59 |

- Luck moves these numbers by about ten games, so the careful one does as before. The bold one loses 6 of 100 games more,
  but not when nobody lives at all. So that is hardly the work of champions who die.
- On the normal level, which most people play, the careful one wins 64 games and loses 180, and the bold one wins 144 and
  loses 166. It was 66 and 217, and 149 and 169. So whoever begins has it no harder than before.
- Another 400 worlds, from number 1000 on, say the same. On the normal level the careful one wins 63 games and loses
  190, and the bold one 144 and 150, where it was 70 and 191, and 154 and 157. On the level "Even" it is 4 and 329, and
  65 and 264, where it was 6 and 318, and 64 and 264. In both sets of worlds together the two win 415 of 1,600 games on
  the normal level instead of 439 and lose 686 instead of 734, and luck alone moves that by about 25. Of 100 champions
  who fought in a victory of a computer player 1.1 were dead there, and of 100 whole squads that went down 33 were only
  injured, as above.
- Somebody who never leaves home loses 296 of those 400 games on the normal level instead of 263. Most likely
  that is because a champion who falls there in a victory is gone now.
- On the easy level they win 286 and 316 games and lose 29 and 19. It was 280 and 311, and 32 and 21. On the hard level
  they win 0 and 16 instead of 1 and 18.
- They bring back their best champion whenever they have the gold, and build a temple for it. That happens in one of five
  deaths. In 44 of 100 games they have no champion at all for more than five turns, and it was 38 and 30 of 100 in a
  smaller run in which champions never died in a victory. A computer player hardly ever goes without one.

## Single squads

Squads that find no room in the largest army, or no way to it, attack nobody until they are three, and only take what
nobody defends. The report `opponents` counts the battles that two equal computer players fight against each other. Half
of the games are in random worlds. Before, in 200 games, the strength of an army also left out mana and artifacts, and
nobody cared about a broken army, so not all of the difference comes from this rule. Now is from 600 games:

| In a game | before | now |
|---|---|---|
| attacks by a single squad, of both players together | 3.8 | 0.5 |
| battles with an army of one squad, attacking or caught | 5.4 | 2.6 |
| battles with a side of one squad | 10.6 | 8.6 |
| battles between the two | 15.2 | 14.4 |

Most of those that are left are for places in which a single squad stands guard.

## A beginner on every level

```
dotnet run --project src/Covenant.Cli -c Release -- beginner 400
```

lets somebody who follows simple rules, as a beginner might, play against one computer player. Captains lead all of
their battles. They build what soon pays for itself, recruit the dearest squads that they can feed, and keep everybody
in one army, which goes for the closest prey that is weak enough and defends places in danger. An army that stands at a
[workshop](equipment.md#workshops) is equipped before it marches, if at least half of it gets something for the gold
that is there. A careful one attacks guards of free places that are up to half as strong, and rivals up to 60%. A bold
one attacks guards up to 62%, places of rivals up to 88%, and their armies up to 95%. Nobody has shown yet that people
play like that. In 400 random worlds for each row, up to turn 60:

| Level | careful: won, lost, open | bold: won, lost, open | half of the first attacks come by turn |
|---|---|---|---|
| Easy | 278, 41, 81 | 296, 32, 72 | 29 |
| Normal | 74, 290, 36 | 119, 245, 36 | 21 to 22 |
| Hard | 27, 366, 7 | 46, 342, 12 | 19 |

This is with buildings that [take turns](settlements.md#building-takes-time), and the beginner lets champions learn
[skills](world.md#heroes) now, as anybody would who sees the game offer them. Without both the same 400 worlds gave:

| Level | careful: won, lost, open | bold: won, lost, open |
|---|---|---|
| Easy | 272, 46, 82 | 288, 47, 65 |
| Normal | 44, 337, 19 | 62, 309, 29 |
| Hard | 17, 379, 4 | 24, 371, 5 |

That was with armies [without a largest size](world.md), experience for
[whoever was there](battles.md#who-learns-from-a-battle) and mercenaries who can be hired on the road. Together they
help a beginner on the easy level a lot. Before them the same 400 worlds gave:

| Level | careful: won, lost, open | bold: won, lost, open |
|---|---|---|
| Easy | 197, 105, 98 | 230, 92, 78 |
| Normal | 33, 353, 14 | 43, 349, 8 |
| Hard | 11, 388, 1 | 17, 379, 4 |

Since then people [defend their homes](settlements.md#home-defence). 400 games for each row on the same worlds, right
before, with [guildhalls](#guildhalls), [battlefields that fit the armies](battles.md#battlefields) and
[healers](#healers), and now:

| Level | careful, before | now | bold, before | now | at home now |
|---|---|---|---|---|---|
| Easy | 270, 49, 81 | 280, 32, 88 | 308, 37, 55 | 311, 21, 68 | 42, 38, 320 |
| Normal | 83, 283, 34 | 12, 315, 73 | 108, 249, 43 | 64, 269, 67 | 0, 362, 38 |
| Hard | 19, 373, 8 | 1, 390, 9 | 49, 344, 7 | 18, 375, 7 | 0, 373, 27 |

- "At home" is somebody who never leaves their capital, and builds first what gives it more guards. Home defence should
  not be a way to stay in the game by doing nothing. On the normal level it is none, but on the easy level rivals grow so
  slowly that they take the capital only in one of ten games by turn 60. In an earlier version it was in three of
  eight without home defence, and in one of eight with it.
- The normal level has become harder. It should not have cost more than half of the victories, or 5 of 100 games more.
  That is true for the bold one, but the careful one wins 12 games instead of 83 and loses 8 of 100 more. It only
  attacks a place of a rival that is worth up to 60% of its army, and for a capital that takes an army of about 3,300,
  and more with every guard and every level. On turn 20 it has one of 2,500, and the rival one of 3,300. How people do
  who plan better than these rules, nobody has measured.
- On the easy level the places of rivals have only three tenths of their home defence. In that version it was the only
  level with fewer defenders.

So the normal level became softer. The places of a rival paid it 60% of what they pay a human, and eight tenths of the
defenders stood up there. Since champions who go down in a victory can be dead, [they pay it
55%](#beginners-abilities-and-the-fallen). What was the normal level until then is called "Even", and that is what all
other numbers on this page mean by the normal level. Beginners should do about as well on the normal level as before
home defence, when they won 191 of the 800 games of both rows and lost 532. Among these, 400 games for each row on the
same worlds, the last one does that with the most defenders:

| Places pay a rival | defenders | careful | bold |
|---|---|---|---|
| 100%, now "Even" | all | 12, 315, 73 | 64, 269, 67 |
| 100% | six tenths | 39, 309, 52 | 90, 266, 44 |
| 100% | three tenths | 60, 311, 29 | 106, 256, 38 |
| 70% | all | 14, 241, 145 | 106, 213, 81 |
| 70% | six tenths | 80, 241, 79 | 98, 228, 74 |
| 70% | eight tenths | 55, 239, 106 | 123, 205, 72 |
| **60%** | **eight tenths** | **66, 217, 117** | **149, 169, 82** |

- Both together won 215 games then and lost 386. More of them never end by turn 60, 199 instead of 77 before home
  defence.
- Whoever stays at home for the whole game never won, and lost 281 of 400 instead of 362 on "Even".
- [Workshops](#workshops) alone changed nothing for beginners. In the same worlds the careful one won 277, 10 and 0 of
  400 games on Easy, Even and Hard with them, and 280, 12 and 1 before. The bold one won 300, 63 and 15 instead of 311,
  64 and 18.
- Since then champions who go down [can be dead](#the-fallen) after a victory as well, and champions have
  [abilities](#champions-with-abilities). Either of them changed little here, but both together did,
  [see below](#beginners-abilities-and-the-fallen).

Those numbers of defenders and of squads in the armies of rivals were chosen among these, before there were healers, again
in 400 games on the normal level for each row:

| Squads that defend a smaller town, a capital | squads that a computer wants first, and in all | something else | careful | bold |
|---|---|---|---|---|
| 14, 17 | 16, 20 | | 1, 334, 65 | 43, 299, 58 |
| 14, 17 | 16, 20 | a level after 60 turns, not 24 | 4, 332, 64 | 43, 300, 57 |
| 14, 17 | 10, 12 | | 1, 256, 143 | 10, 224, 166 |
| 10, 12 | 16, 20 | | 21, 329, 50 | 67, 286, 47 |
| 10, 12 | 12, 16 | | 18, 323, 59 | 69, 281, 50 |
| 10, 12 | 10, 16 | | 18, 322, 60 | 70, 276, 54 |
| 10, 12 | 10, 16 | a level after 60 turns, not 24 | 26, 319, 55 | 69, 272, 59 |
| 10, 12 | 10, 16 | a squad comes back after 4 turns, not 2 | 10, 330, 60 | 74, 282, 44 |
| **10, 12** | **10, 14** | | **17, 325, 58** | **71, 267, 62** |
| 10, 12 | 10, 14 | a level after 60 turns, not 24 | 16, 323, 61 | 75, 271, 54 |
| 10, 12 | 10, 12 | | 6, 301, 93 | 68, 234, 98 |
| 10, 10 | 12, 16 | | 22, 325, 53 | 65, 277, 58 |
| 9, 10 | 10, 14 | | 10, 324, 66 | 74, 270, 56 |
| 9, 10 | 10, 16 | a level after 60 turns, not 24 | 23, 315, 62 | 80, 266, 54 |
| 8, 10 | 16, 20 | a level after 60 turns, not 24 | 39, 320, 41 | 62, 292, 46 |

- Fewer squads in towns bring back more than a third of the victories that the bold one had lost. Fewer than ten and
  twelve hardly help, and neither do later levels or squads that come back later. Differences of up to ten games are
  luck.
- With smaller armies of rivals both lose fewer games, but with twelve squads too many of them never end, and
  [between equals](#whole-campaigns), too.
- At that time only the places of rivals could have had fewer defenders. In an earlier version with 14 and 17 squads,
  where the careful and the bold one won none and 10 of 400 games on the normal level, they won 16 and 29 with six tenths
  of the home defence of rivals, and 18 and 37 with three tenths, and lost hardly fewer. So the careful one would have
  won as seldom as on "Even". With less income for rivals it is different, see above.

This is what the careful one and the rival have on the normal level, on average, in that earlier version without home
defence and now:

| | turn 5 | turn 10 | turn 20 |
|---|---|---|---|
| army of the beginner | 1354, 1297 | 1826, 1772 | 2533, 2522 |
| their followers | 13.9, 18.8 | 24.0, 25.3 | 43.4, 43.6 |
| gold that they have, and get every turn | 88 and 41, 86 and 40 | 95 and 55, 80 and 43 | 117 and 83, 110 and 79 |
| their villages | 0.8, 0.3 | 1.5, 0.7 | 2.1, 1.4 |
| army of the rival | 1379, 1233 | 2038, 1862 | 3190, 3251 |
| followers of the rival | 12.7, 19.9 | 22.0, 28.2 | 47.5, 52.5 |

Half of the beginners have their first village by turn 7 instead of 3, and nine of ten by turn 12 instead of 9.

Before champions had [abilities on the map](#abilities-on-the-map), the careful one won 264, 34 and 6 games on the three
levels in the same worlds, and lost 57, 352 and 391. The bold one won 285, 44 and 11, and lost 47, 338 and 383. So on the
easy level they win 2 to 3 of 100 games less, and lose 3 to 4 more. These beginners steal and damage nothing themselves.

What rogues steal and damage is about half of that. In 1,200 worlds on the easy level, once with it and once with
`deeds=off`, the careful one won 776 games instead of 800 and lost 179 instead of 153. The bold one won 832 instead of 848
and lost 172 instead of 148. That is 1 to 2 of 100 games won less, and 2 lost more, give or take 3. **Provisional**: if it
were more than 3, computers on the easy level should not do it to people.

While the captain of the first army still cast, the careful one won 272, 44 and 17 games and lost 46, 337 and 379. The
bold one won 288, 62 and 24, and lost 47, 309 and 371. So since only mages cast, it is a little harder everywhere, by 1 to
5 of 100 games.

That stayed so with home defence. 400 games for each row on the same worlds, right before abilities came to it, with the
abilities as they were at first, and now that a warrior's are [worth more](#champions-with-abilities) and one more squad
holds [most villages](#villages-and-towns):

| Level | careful, before | at first | now | bold, before | at first | now | at home, before | now |
|---|---|---|---|---|---|---|---|---|
| Easy | 280, 32, 88 | 271, 27, 102 | 274, 30, 96 | 311, 21, 68 | 310, 22, 68 | 297, 26, 77 | 42, 38, 320 | 27, 64, 309 |
| Normal | 12, 315, 73 | 1, 340, 59 | 3, 335, 62 | 64, 269, 67 | 45, 293, 62 | 48, 282, 70 | 0, 362, 38 | 0, 366, 34 |
| Hard | 1, 390, 9 | 0, 397, 3 | 1, 392, 7 | 18, 375, 7 | 3, 388, 9 | 8, 383, 9 | 0, 373, 27 | 0, 363, 37 |

- The careful and the bold one won 686 of these 2,400 games together, then 630, and win 631 now. That is 2 of 100 fewer,
  give or take 1. Stronger abilities did not bring them back, because rivals have the same ones.
- "Normal" is the level that is called "Even" today. On the softer normal level the careful one now wins 54 games and
  loses 210, and the bold one 132 and 166. Before abilities it was 66 and 217, and 149 and 169. Together that is 186 of
  800 games instead of 215, and before home defence it was 191.
- It is not what rogues steal and damage either. With `deeds=off` the two win 613.
- What is left is probably that these beginners never hire anybody who casts, but rivals hire mages. Before, their own
  captain cast as well. Whoever hires a mage should not feel it, but nobody has measured that.
- Their armies are as strong as before on turn 20: 2,718, 2,475 and 2,296 for the careful one on the three levels,
  instead of 2,763, 2,522 and 2,283.

### Beginners, abilities and the fallen

All of that was measured while champions who went down in a victory lived. Now they [can be dead](#the-fallen), and a
temple brings them back. The same 400 worlds with both rules, before there were workshops:

| Level | careful: won, lost, open | bold: won, lost, open | at home: won, lost, open |
|---|---|---|---|
| Easy | 269, 26, 105 | 299, 19, 82 | 19, 36, 345 |
| Normal, places pay a rival 60% | 40, 202, 158 | 116, 150, 134 | 0, 316, 84 |
| **Normal, they pay it 55% as now** | **58, 186, 156** | **149, 140, 111** | **0, 306, 94** |
| Even | 2, 330, 68 | 37, 298, 65 | 0, 363, 37 |
| Hard | 0, 392, 8 | 3, 390, 7 | 0, 353, 47 |

- On the easy level that is nearly as before either of them, 568 games won of 800 instead of 591, and on the other levels
  it is harder. The careful and the bold one together, in 800 games on the normal level, where places paid a rival 60% of
  what they pay a human if the row says nothing else:

  | | won | lost | open |
  |---|---|---|---|
  | before either | 215 | 386 | 199 |
  | champions who can be dead | 208 | 346 | 246 |
  | abilities | 186 | 376 | 238 |
  | both | 156 | 352 | 292 |
  | **both, and places pay a rival 55%, as they do now** | **207** | **326** | **267** |
  | both, 55%, and 75 instead of 80 of 100 defend their homes there | 205 | 307 | 288 |
  | both, and places pay a rival 50% | 223 | 266 | 311 |

- So with both rules they did not lose more games, but won 7 of 100 fewer, give or take 2, and more of them never ended by
  turn 60. That is the same between [two computer players](#whole-campaigns).
- Beginners should win about as much as before people defended their homes, and that was 191. So places pay a rival 55%
  now. The two rows with 55% were measured right after [four spells](#spells) got a little cheaper, all others right
  before that. Somebody who never leaves home still never wins.

[Workshops](#workshops) came to it after that. The same 400 worlds with all of it:

| Level | careful: won, lost, open | bold: won, lost, open | at home: won, lost, open |
|---|---|---|---|
| Easy | 265, 30, 105 | 290, 20, 90 | 11, 52, 337 |
| **Normal, places pay a rival 55%** | **56, 185, 159** | **123, 158, 119** | **0, 328, 72** |
| the same with 60% | 46, 233, 121 | 131, 172, 97 | 0, 334, 66 |
| the same with 50% | 57, 163, 180 | 155, 137, 108 | 0, 305, 95 |
| Even | 4, 333, 63 | 33, 296, 71 | 0, 376, 24 |
| Hard | 0, 393, 7 | 5, 392, 3 | 0, 362, 38 |

- On the normal level the careful and the bold one win 179 of 800 games together and lose 343. Right before it was 207 and
  326. With 60% it is 177 instead of 156, and with 50% it is 212 instead of 223. So workshops change nothing that is more
  than luck here, which easily moves such a sum by 15.
- Nothing has been changed because of that. With 50% beginners would win a little more than the 191 that are wanted, and
  with 55% a little less.

Then rivals learned [to finish what they begin](#rivals-who-finish). The same 400 worlds as they play now:

| Level | careful: won, lost, open | bold: won, lost, open | at home: won, lost, open |
|---|---|---|---|
| Easy | 276, 29, 95 | 300, 13, 87 | 12, 45, 343 |
| **Normal, places pay a rival 55%** | **60, 189, 151** | **139, 156, 105** | **0, 288, 112** |
| Even | 0, 348, 52 | 36, 298, 66 | 0, 334, 66 |
| Hard | 0, 394, 6 | 1, 391, 8 | 0, 287, 113 |

- On the normal level the careful and the bold one win 199 of 800 games together and lose 345, instead of 179 and 343.
  That is what they should win, so nothing had to be changed there, and the other levels are as hard as before. The
  first attack comes when it came before, on turn 24 or 25 in half of the games.
- Somebody who never leaves home still never wins from the normal level on. But they lose 72 of 100 games there and on the
  hard level, and it was 82 and 91, because nobody comes any more with an army that is only as strong as a full town.

With [castles](world.md#castles) and the larger worlds that they need, games take longer. In 200 worlds, so half as many as in
the tables above, they end like this by turn 60:

| Level | careful: won, lost, open | bold: won, lost, open | at home: won, lost, open |
|---|---|---|---|
| Easy | 136, 10, 54 | 139, 5, 56 | 0, 74, 126 |
| **Normal** | **16, 71, 113** | **46, 56, 98** | **0, 153, 47** |
| Even | 0, 125, 75 | 10, 118, 72 | 0, 180, 20 |
| Hard | 0, 184, 16 | 4, 167, 29 | 0, 191, 9 |

- More than half of the games on the normal level are still open then, so the same 200 worlds were played there up to turn 100
  (`beginner 200 income=5500,home=8000 until=100`): the careful one wins 39 and loses 103, the bold one wins 86 and loses 73.
- So the careful one loses 73 of 100 games that somebody wins. It should be no more than 80. No level had to be changed.
- Whoever stays at home for good loses 197 of 200 games by turn 100.

Right before the guards of the [first fights](#first-fights), [critical hits](#critical-hits) and captains who
[choose whom they fight](#captains-who-choose) it was this, when places paid a rival 40% on the easy level:

| Level | careful: won, lost, open | bold: won, lost, open |
|---|---|---|
| Easy | 179, 88, 133 | 230, 86, 84 |
| Normal | 71, 301, 28 | 91, 276, 33 |
| Hard | 26, 369, 5 | 31, 366, 3 |

All of these together made the game harder for beginners. With 40% the careful one won only 127 games on the easy level
now and lost 202, and the bold one 151 and 183. With 25% they lose 58 and 51. So places pay a rival 30% there, and the
careful one lost a quarter of the games again. On the normal level the careful one won only 33 games instead of 71,
and the bold one 43 instead of 91. That is where somebody has to play better than these rules do.

One reason is that the careful one only attacks guards who are up to half as strong as its army. Those of a temple are
worth a little more now, so it has to wait for the first recruits. Before captains chose whom they fight, it won 211 games
on the easy level and lost only 71 if it attacked guards up to 60%, so the temple at once, instead of 192 and 101. So
whoever follows their captains to the temple in the first turns does better there, and on the normal level no worse.

A careful beginner should lose no more than a third of the games on the easy level. With 65% of the income for the rival
they lost 127 of these 400 games, before guards grew stronger and before the computer kept its line in battle. With both
they lost 193, and with half of the income 108. Then rivals learned to [fill their army first](#the-computer-player),
and with half of the income they won 165 again. So places paid a rival 40% of what they pay a human there, until
December 2026. In 600 other worlds the careful one loses 147 games with that and the bold one 110.

## A broken army

A rival who loses at least half of a great army within one turn seldom comes back. One reason was that it went on buying
buildings. At first squads only came before them while its leading army was smaller than six squads, after turn 15. The
report `beginner 600 from=1000` let the beginners play 600 other random worlds on the easy level, without that rule and
with it. These are the rivals of the bold one who had lost such an army, with ten turns left:

| | came back with an attack in force | what the leading army was worth ten turns later | the beginner won and lost |
|---|---|---|---|
| without the rule | 51 of 143, 36% | 725 | 248 and 140 |
| with it | 66 of 162, 41% | 822 | 249 and 137 |

This was measured before guards grew and before the computer kept its line in battle, too. It is a small step, and both
differences could still be luck, though 400 other games said much the same, 37% and 42%.
Between two computer players on the normal level it does not show: of 600 games, 60% came back with the rule and 69%
without it, but two players with the same rules came out just as far apart, at 59% and 69%. Whoever had the rule won 257
of those games and lost 230, so there is no sign that it costs anything.

Eleven other rules were tried in 200 to 600 games each: more squads, earlier, first going to meet the others, waiting at
home, and buying whoever can come at once. The best of them brought back 41 of 77, or 53%. In the 600 other worlds it
was only 76 of 182, or 42%, and the beginner lost fewer games against it, 105 instead of 137. So none of them stayed.

Now squads [always come first](#the-computer-player) until the leading army has ten of them.

## How far levels reach

- **Decided.** Levels have no upper limit.
- **Decided.** A warrior of level 10 beats about three basic squads alone, but never a whole army.
- **Provisional.** Every level takes more experience than the one before: 150 for level 2, then 270, 390 and so on, always
  120 more. That makes 1,320 for level 5, 5,670 for level 10 and 53,070 for level 30. What the other side has lost is
  [shared by everybody who was on the field](battles.md#who-learns-from-a-battle). So those who often fight in small
  armies get [the farthest](#how-fast-armies-learn).
- **Provisional.** With every level, troops gain 10% of what they began with in health, damage and price, and champions
  12%.

The balance report lets a single squad fight more and more squads of level 1, until they have the better of it. This is
how many it is as strong as:

| Level | 1 | 2 | 5 | 10 | 20 | 30 |
|---|---|---|---|---|---|---|
| A champion, against light infantry | 2.3 | 2.6 | 3.4 | 4.9 | 8.0 | 11 |
| A rogue | 1.7 | 1.9 | 2.7 | 4.2 | 6.8 | 10 |
| A mage | 1.4 | 1.5 | 2.0 | 2.8 | 4.6 | 6.4 |
| Troops, against their own kind | 1 | 1.2 to 1.3 | 1.5 | 1.9 to 2.3 | 3.1 to 3.5 | 4.3 to 5.3 |

Light infantry is cheap. Squads of average price are about twice as strong, so at level 10 a champion can take on two or
three of those, and a whole army of them beats even a champion of level 30.

The table counts no [skills](#skills), and neither spells nor [abilities](#champions-with-abilities), which would help a
warrior and a rogue, too. Fighting makes a champion a good deal stronger alone, as the end of the report
`skills 400 duels` says. A captain is as strong as this many squads of light infantry, or, after the comma, of heavy
infantry, which cost two and a half times as much:

| Level | 1 | 3 | 5 | 10 |
|---|---|---|---|---|
| Without Fighting | 2.3, 0.6 | 2.9, 0.9 | 3.4, 1.2 | 4.9, 1.6 |
| Fighting 1 | 2.7, 0.8 | 3.5, 1.3 | 4.3, 1.4 | 6.2, 2.2 |
| Fighting 2 | 3.4, 1.2 | 4.2, 1.4 | 5.1, 1.6 | 7.2, 2.5 |
| Fighting 3 | 3.8, 1.4 | 4.9, 1.6 | 5.9, 2.1 | 8.2, 2.9 |

So whoever has Fighting as their specialization and learns all of it is worth almost twice as much alone at level 10:
about three squads of heavy infantry, but eight of light. An army of all types still beats them every time. The lords of
computer players are of level 4 on turn 40, so that is rare. The designer should decide if it is too much.

Parrying and dodging made champions and heroes about 12% stronger than without; a rogue at level 1 measured less than
that, but the numbers of a single row move by a tenth from run to run.

[Force and poise](battles.md#force-and-poise) made riders of a high level weaker against many riders of level 1, most
likely because charges interrupt riders now and levels add little poise. Light and heavy cavalry of level 30 match 4.7
and 4.6 squads instead of 5.5 and 5.4. Nobody else changed by more than a tenth of a squad.

Since [crowds do not push anybody around](battles.md#bodies-and-weight), champions of level 30 match 11.3 squads instead
of 12.0, and rogues 9.9 instead of 11.4, most likely because the crowd gets around them. Up to level 10 hardly anything
has changed.

The warrior of the warriors' guild fights like the champions of today. The rogue costs 250 instead of 300, and as a
fighter alone the mage would cost 225: what they lack in a fight is worth about 70 gold for the rogue, whose bow and
stealth do not count here, and for the mage about 100. What [spells](#spells) and [abilities](#champions-with-abilities)
are worth beyond that only counts in the price of the mage: about 135 gold and 40 for a mage without any library. It is
128 for a warrior and 40 for a rogue, and since then both 40 became 45. Now that champions learn [skills](#skills), too,
the designer may want to look at that again: five of the six help an army just as much whoever knows them, and only
Fighting depends on how well the champion fights. The next part says what all of them bring in a campaign.

## What heroes are worth in a campaign

**Provisional**. A mage costs 450 gold since December 2026, and cost 225 before. In one battle a mage is worth about 400.
But the mana is back every turn, a game has about 45 battles, and spells win from a distance, so whoever had mages early
hardly lost anybody. Points are games won and half of those that are open on turn 60, of 100, between two computers in
random worlds:

| Against somebody who plays as usual, one of the two | before | with dearer mages | since captains aim better, too |
|---|---|---|---|
| plays as usual, too | 52 | 52 | 50 |
| begins with the mages' tower and only recruits there | 83 | 59 | 60 |
| begins with the stables and only recruits there | 58 | 58 | 56 |
| begins with the archery range and only recruits there | 54 | 55 | 48 |
| begins with the barracks and only recruits there | 47 | 46 | 41 |
| builds nothing new | 47 | 55 | 55 |

These are 400 games for each number, all with the same worlds from number 0 on (`handicaps 400`). Two equal players would
stand at 50, and chance alone is good for 5 points up or down.

An army of nothing but heroes should not win more than that, because it lacks everything else. In a trial right before the
change, with other worlds from number 6000 on, one of the two recruited one kind of hero before everybody else whenever
the gold was there. In the last column one of the two pays for nobody else at all (`handicaps 400 only=pays`):

| One of the two | recruits them first, before | recruits them first, with dearer mages | pays for nobody else, now |
|---|---|---|---|
| mages | 96 | 74 | 74 |
| warriors | 84 | 85 | 87 |
| rogues | 80 | not measured | 84 |

- It is the mages and not the creatures: without any mage in the game, the same opening with the tower and its creatures
  stood at 43, and without any spells at 49.
- 600 gold would be too much. The tower stood at 52 then, but the usual computer had a third as many mages.
- **Open**: every hero is worth much more than the price. The main reason is that a hurt hero rests and is healthy again,
  while a beaten squad is gone. When nobody healed by resting, whoever recruited warriors before all others stood at 63
  instead of 86. With twice the price for all heroes it was 66, and many more games of beginners never ended. The best
  that was tried is a price that grows by half with every hero in the realm: 65 for warriors and 63 for mages. That is a
  new rule, so it waits for the designer.
- **Open**: whoever builds nothing new does better than before, because the cheap mages were what paid most for building.
  About 40 was wanted there.
- On the normal level a careful beginner loses 78 of 100 games that somebody wins, instead of 80, in 1,200 worlds. The
  easy level stays as it is, with 264 games won and 33 lost of 400 instead of 265 and 30.
- The [strength](#strength) of an army tells as much as before: whoever is stronger wins 91% of the battles. It does not
  matter there how much the mana counts on top of the new price.

Computers of a people with outsiders lost more often than others, although each outsider is worth the price. A computer
draws by lot whom it recruits, and goblins had lots of their own, so they came instead of heroes. Now they only come
instead of troops of the same building. Of 1,200 games between Chaos and Fire, Chaos won 43 of 100 that somebody won
before, and 50 since. Against Order it was 42 and is 50.

## How fast armies learn

```
dotnet run --project src/Covenant.Cli -c Release -- learning 200
```

sends a lord of level 1 alone and with 3, 6 and 12 squads through 200 random worlds. They only look for the closest
guards whom they can beat. They have all the food they need, nobody joins them, and their rival never moves, so only
bands of creatures may attack them. Since
[everybody who was on the field shares the experience](battles.md#who-learns-from-a-battle), a small army still learns
faster, but a champion alone is no longer the quickest way through a world. Before, those who had survived shared all that
the enemy had lost. The same 200 worlds with the old rule and with the new one:

| | level of the champion on turn 10, 20, 30, 40, before | now | strength on turn 40 | places beaten by then |
|---|---|---|---|---|
| alone | 6.8, 9.8, 13.0, 16.1 | 3.8, 5.3, 6.7, 8.0 | 1785, now 976 | 32.1, now 25.0 |
| with 3 squads | 3.8, 5.6, 7.4, 9.4 | 3.2, 4.7, 5.7, 7.0 | 1403, now 1164 | 26.5, now 25.2 |
| with 6 squads | 3.0, 4.7, 6.2, 8.0 | 2.9, 4.3, 5.6, 6.7 | 1426, now 1306 | 27.7, now 27.4 |
| with 12 squads | 2.0, 3.1, 4.1, 5.3 | 2.1, 3.3, 4.3, 5.4 | 2449, now 2595 | 30.1, now 30.2 |

- All together had learned 16,597 alone and 12,248 with twelve squads by turn 40. Now it is 4,215 and 13,958.
- Nobody replaces the fallen here. Of the three squads and their champion only two are left by turn 40, and of the six
  less than three. So these two learn almost equally fast.
- The number of absent squads decides how much it helps to be few. With three of them instead of two a champion alone
  reached level 6.7 by turn 40 and one with three squads 6.4, in 400 worlds, which is hardly a difference. With two it was
  7.9 and 6.8. With six a champion alone even learned more slowly than one with company, 5.2 and 5.9, and with one it was
  9.8 and 7.6, in 200 worlds.

A champion alone gained levels the fastest then, but no trick brings all of an army together more experience than to
lead an ordinary one into battle. With `only=trick` the report tries some, in the same 200 worlds with the new rule. The
cheapest squads are archers for 90 gold. What an army learns is what those know who are alive on turn 40, divided by the
40 turns:

| | level of the champion on turn 40 | experience of all together per turn | places beaten by then |
|---|---|---|---|
| a champion alone | 8.0 | 105 | 25.0 |
| with 12 ordinary squads | 5.4 | 349 | 30.2 |
| with one cheap squad | 6.7 | 120 | 23.1 |
| with 12 cheap squads who fight | 5.2 | 306 | 30.4 |
| with 12 cheap squads who only stand there | 1.6 | 53 | 9.7 |
| with 12 cheap squads who are sent away at once | 1.6 | 52 | 9.6 |
| alone, also against guards up to three times as strong, whenever captains expect the champion to get away | 5.6 | 87 | 12.3 |
| the same with 12 ordinary squads | 5.3 | 337 | 30.0 |

- Whoever only stands there takes a share all the same, so a champion who does all the work for twelve others stays weak
  and finds hardly anybody to beat.
- Guards heal, and then there is something to learn from them again. But whoever also goes for those who are too strong,
  again and again, learns less than by looking for weaker ones, and alone 80 of 200 champions did not live until turn 40.
- Captains lead all of these battles. A player may do better, but not by sharing in another way: however many there are,
  all together never learn more than a third more than the enemy has lost, and a lord a quarter more than others.

Whole games go on as before, because armies in them have about ten squads. The same 200 worlds again, up to turn 40.
About half of the games are over by turn 30, and those no longer count on the later turns:

| | levels on turn 10, 20, 30, 40, before | now | won and lost, before | now |
|---|---|---|---|---|
| the best champion of a computer player, against another | 2.6, 3.1, 3.0, 3.0 | 2.6, 3.0, 3.0, 3.0 | 91, 76 | 94, 75 |
| a careful beginner | 2.3, 2.5, 1.9, 1.6 | 2.4, 2.6, 1.9, 1.9 | 6, 154 | 4, 155 |
| a bold beginner | 2.5, 2.9, 2.0, 2.1 | 2.5, 2.9, 2.1, 1.9 | 10, 142 | 9, 143 |

Whoever has no champion left counts as level 0. The beginners play against the normal level.

On the easy level it changes nothing either. In 400 worlds of the report `beginner` a careful one won 120 games and lost
185, and a bold one 161 and 165. When everybody shared exactly what the enemy had lost (`absent=0,usual=1`), it was 119
and 199, and 161 and 169.

All of these numbers are from before large creatures, critical hits, armies without a largest size, trade on the road,
places where [only some fight at once](battles.md#battlefields) and people who [defend their
homes](#villages-and-towns). The same report in 200 worlds with all of that:

| | level of the champion on turn 10, 20, 30, 40 | strength on turn 40 | experience of all together per turn | places beaten by then | no champion left by then |
|---|---|---|---|---|---|
| alone | 2.6, 3.5, 4.3, 5.0 | 700 | 49 | 13.9 | 21 of 200 |
| with 3 squads | 3.3, 4.5, 5.5, 6.4 | 1039 | 127 | 19.6 | 16 |
| with 6 squads | 3.4, 4.7, 5.8, 6.9 | 1145 | 145 | 22.8 | 9 |
| with 12 squads | 3.2, 4.8, 6.0, 7.3 | 1814 | 266 | 28.6 | 4 |

- A champion alone now learns the slowest, and one with twelve squads the fastest, but for the first ten turns. With three
  or six squads one is hardly ahead then.
- Still no trick brings all of an army together more experience than an ordinary one gets: twelve cheap squads who fight
  bring 196 per turn, and raids with twelve squads 218.
- Which of the changes did how much of this was not measured.

## Known gaps

- An army has no largest size, and one of expensive squads is far stronger than one of as many cheap squads. The answer
  is what they need every turn, about a twentieth of their price. Computer players have about eleven squads on turn 21,
  all their armies together, and want no more than 14 in one, so larger armies have hardly been put to the test.
- Which faction wins more often between the computer players changes with every new unit or rule, because an edge of one
  percent in battle is enough for that. The newest numbers are under [Whole campaigns](#whole-campaigns).
- In 0 or 2 of 400 random worlds, and in 0 or 1 of 400 games on First Steps, the computer has not beaten a rival by turn
  60 who does nothing at all.
- In 32 of 400 games between computer players on First Steps, and in 24 of 400 in random worlds, nobody has won by turn
  60. Mostly they take each other's towns in turns, see [Rivals who finish](#rivals-who-finish).
- What a building is worth also depends on who builds. The computer knows what pays for itself, but draws everything else
  by lot.
- A worth holds for armies of the other types. Against an enemy who brings only riders, spears are worth more.
- The results describe the battle AI. If it plays a unit badly, the unit looks weak.
- Some spells are worth less than their mana allows, see [Spells](#spells).
- Light infantry with archers has hardly anything against riders who come around it, and an army of nobody but armoured
  archers has only light cavalry against it. See [Which army beats which](#which-army-beats-which).
- Nothing here measures fun.
