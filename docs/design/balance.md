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
  as long as it has shots, if that hurts more than its blows.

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
| The starting army against the guards of its temple | 6 | 17 |
| Two starting armies | 31 | 83 |
| Eight squads against eight, all types of troops | 25 | 64 |
| Twelve against twelve | 31 | 74 |

Half of all figures have fallen after a third of an even battle. More health makes a battle longer, but whoever loses it
still loses nearly everybody, unless they [flee in time](#what-a-retreat-saves).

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
whom somebody can recruit are within 8% of their price. The check leaves out those whom nobody recruits: outlaw archers,
who can only be hired, are worth 13% less than their price, and restless dead 13% more.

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

Since the computer keeps its line, three picks of humans, elves and dwarves are worth 3.9%, 3.5% and 3.0% in the 800
battles of the balance report, and Celtic, Norse and medieval European customs 2.8%, 2.3% and 1.2%. All of that is still
within the 2% that CI allows between any two of them. What follows was measured before.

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
- Both sides of a game have the same faith, so they also have the same spells.

## Shields and both hands

The [choice between shields and both hands](equipment.md#shields-or-both-hands) has no price either, so both have to be
worth the same. The balance report measures how much gold the infantry is worth with each of them:

| | Price | Both hands | Shields |
|---|---|---|---|
| Light infantry | 110 | 115 | 119 |
| Skirmishers | 150 | 146 | 155 |
| Heavy infantry | 310 | 323 | 329 |

- A whole army, drawn from all nine types, is 1.7% better if its infantry has shields. These numbers come from 800
  battles each. CI fails when it is more than 2%, or when troops with shields are worth 10% more or less than they cost.
- In whole campaigns both are even. `peoples 400` lets Order and Chaos take turns in who has shields, because nobody can
  meet their own people. Whoever has them wins 179 games and loses 185, and 36 stay open. Before the last changes of
  prices it was 753 and 717 in 1,600 games.
- One point more or less damage changes little. With 13% less damage of blows an army behind shields is 1.6% better,
  with 15% it is 1.2%, and with 17% still 0.9%, from 4,800 battles each. So there is no reason to change the 15%.
- The computer does not choose. A rival has whichever way to fight somebody picked for it, or chance.

## Better weapons

[Sets from lairs](equipment.md#sets-from-lairs) give 5% more damage and 5 more armour with every step. The strength of an
army counts half of what is added to the damage, and half of how much longer somebody lives with the armour. The balance
report checks that in 800 battles each. It lets whole armies in which everybody has the same step fight armies with plain
weapons, and then armies whose health and damage are higher by just what the strength counts:

| Everybody has | Counts for the strength | An army that much better leads by | They lead by |
|---|---|---|---|
| +1 | 4.6% | 6.0% | 5.8% |
| +2 | 9.1% | 9.5% | 9.3% |
| +3 | 13.7% | 11.7% | 11.4% |

A lead is measured against that of an army that is 10% better, and grows ever more slowly, because a small edge wins most
battles already. So only the last two columns can be compared. CI fails when they are more than 2% apart.

In campaigns one player finds 1.3 sets by turn 20 on First Steps and 1.7 in random worlds, and 1.5 and 1.9 in a whole
game, from 200 games each. Nobody wins more games because of them, as far as 200 games can tell. They would show a
difference of ten games in a hundred, but not one of five:

- A player who never finds any wins 96 and loses 84 of 200 games against one who finds 2.0.
- With sets, Order wins 99 and Chaos 79 of 200 games on First Steps, and without any it is 103 and 77. In random worlds
  it is 101 and 72 with them, and 102 and 71 without. The middle of the games ends on the same turn, give or take one.

The computer takes a set as it comes, like a player who changes nothing. It does not look for lairs because of them,
since nobody knows where they are.

[Smiths](equipment.md#smiths) and [merchants](equipment.md#sets-from-merchants) sell the same for gold. In 400 games for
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
weapons are one good use for gold among others. They are worth the most to an army with 12 squads, which has no room for
more: if all of them have +1, that counts like half a squad more, but needs nothing every turn.

## Spells

The mana of a spell is the gold that one cast of it is worth. The same report measures it: two equal armies fight, and
the champion of one side has the mana for one spell. The margin says what that is worth. CI fails unless

- every spell is worth its mana, give or take 20%,
- all that the faiths know with the same library is worth the same, give or take 20%.

The second spell of a battle is worth about two thirds of the first, because the fight is half decided by then, and it
goes on like that. So all the mana of a champion is worth less than the spells that it pays for: about 100 gold without
any library, and 130, 150 and 170 gold with the library, the larger and the great one. The faith that gets the least is
15 to 18% below the one that gets the most.

Most spells cost 60 mana, those of the great library 90 or more. That is on purpose: a champion has 120 mana, and 60
more from each library. A spell of 65 mana leaves over so much that a faith full of them gets a fifth less than the
others.

Order and Chaos kept their spells, but three of Chaos cost something else now. Since the computer hurries its squads
before they meet the enemy, and slows those who come, Rush and Panic are worth more: 75 mana instead of 65 and 70. Rust
costs 60 instead of 65.

When armies began to stay together, half of all spells were worth too much or too little by more than 20%. What
strengthens a squad for a time is worth more now, because everybody fights at once. All kept their mana, and 29 of them
do something else for it: Kindle, Frenzy and Swift Wind add 63%, 65% and 45% damage instead of 90%, 80% and 60%, Stand
Firm gives 28 armour instead of 55, Spring Rain heals 1,450 instead of 2,400, Storm hurts by 2,000 instead of 2,450, and
Fire Burst by 3,200 instead of 2,250. The numbers of all of them are in `content/base/spells.json`.

To stay within a few minutes, the report leaves out some things:

- Every spell is measured once, not again for each faith, and what a faith knows is measured with fewer battles than a
  unit. That is wrong by 2 or 3 gold.
- One champion of level 1 casts for all faiths, the captain of the starting army. Champions of other cultures, of higher
  levels, and two in one army are not measured.
- The computer casts on both sides. It rarely casts some spells while it has others, above all Gust, Stand Firm and
  Shelter, because at that moment another one does more for its mana. Alone each of them is
  worth its mana.

The armies of the report resist nothing. Since armour no longer helps against spells, those that hurt do a fifth less
than they did before, so that they are still worth their mana. Order and Chaos resist each other's spells 20% less, so
between them a spell that hurts does a fifth more than the report counts.

## Skills

```
dotnet run --project src/Covenant.Cli -c Release -- skills 400 duels
```

measures the [skills](world.md#heroes) of champions. No skill should always be the best choice, and none should never be
it. With `duels` two equal armies fight, and the captain of one side, who is of level 3, knows a skill. The numbers say
how much more army that is worth, in percent, with one, two and three ranks. 400 battles stand behind each:

| Squads, and how many of them can shoot | Archery | Fighting | Protection |
|---|---|---|---|
| 4, none | nothing | 5, 8, 10 | 7, 11, 13 |
| 4, two | 8, 11, 13 | 7, 12, 13 | 6, 10, 12 |
| 12, none | nothing | 2, 3, 5 | 7, 11, 13 |
| 12, four | 6, 9, 10 | 3, 5, 7 | 7, 10, 12 |
| 12, eight | 10, 13, 15 | 3, 7, 9 | 5, 8, 11 |

So Archery is best where many can shoot and Protection where few can. A single champion gets as much from Fighting only in
a small army. But Archery and Protection count once in an army, and Fighting helps every champion who knows it, so it is
what a second one learns.

The parts `levels`, `none`, `only`, `never` and `own` play whole games between two computer players in random worlds, up
to turn 60. **The next two tables are older** than shields, great weapons and today's Logistics, which had two tiles for
each rank then, and will be measured again after the next changes to battles. A lord is of level 2.7 on turn 10, 3.5 on
turn 20 and 4.0 on turn 40, and each player chooses 5 or 6 times in a game. With 400 games per row, one that is wrong by
5 of 100 is nothing unusual:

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

## Strength

The strength of an army is the price of its squads, raised by their level and by [better weapons](#better-weapons) as in
battle and lowered by their wounds, and what the mana that they have left, and the artifacts and [skills](#skills) of
their champions add to that. The computer decides by it, and the player sees it before a battle. **Provisional**:

- Every point of mana counts 0.7 gold, and more with the level of its caster, because spells grow with it. So all the
  mana of a champion of level 1 counts 84, about as much as another squad of light infantry, and with the library, the
  larger and the great one 126, 168 and 210. That is close to what the [spells](#spells) of a champion are worth.
- An artifact counts for what it does in battle: half of what it adds to the attack, and half of how much longer
  somebody lives with more armour, because prices are the root of both together. Faster blows count like harder ones.
  The War Banner makes its army 5% stronger and the Enchanted Armour its bearer about 20%. The Mana Crystal counts as
  mana. What only helps on the march counts nothing.
- Skills count half of that (`pricing.skills`), so a rank of Fighting makes a captain about 11% stronger, and one of
  Archery everybody who shoots 7%. In a whole army that is about what the duels under [Skills](#skills) say about three
  ranks, and less than they say about one. Armour above 100 counts nothing, because it helps nobody.
- What one side loses in a battle is experience for the other, and for that only the price counts, with level and wounds.

```
dotnet run --project src/Covenant.Cli -c Release -- strength 300 skills=2500 skills=10000
```

lets the computer play random worlds. Whoever fights a rival there, and every third turn both leading armies, fight each
other eight times more. In 300 games that made 2,957 pairs in which nobody was more than 2.2 times as strong. The
columns show how often the side with more mana, artifacts and skills won when it was so strong, in percent of the other
side. Close pairs are those in which nobody is more than 1.3 times as strong:

| What counts | 70 to 85% | 85 to 100% | 100 to 115% | 115 to 135% | the stronger wins | in close pairs |
|---|---|---|---|---|---|---|
| only level and wounds | 12% | 45% | 83% | 98% | 86.5% | 81.3% |
| mana and artifacts too | 5% | 29% | 74% | 94% | 87.9% | 80.7% |
| **skills by half, as it is** | 3% | 25% | 72% | 93% | 88.1% | 80.4% |
| skills in full | 4% | 22% | 71% | 91% | 87.8% | 79.7% |
| only level and wounds, if nobody had any of the three | 1% | 12% | 61% | 94% | 85.8% | 80.1% |

If only level and wounds counted, whoever has more magic would win nearly half of the battles in which they look up to
15% weaker, and the player would be wrong about them. Mana and artifacts put that right. Skills add nothing that shows
here, because the champions of both sides know about as many. They count so that a choice can be seen in the strength,
and for an army whose champions know far more than others. In full they would promise more than they keep.

An older run with 4,424 pairs compared prices for mana. With 0.5 or 0.9 gold for a point instead of 0.7 the number told
less by a trifle. It also helps the computer to choose its fights: of 600 games (`opponents 300 mana=0`), whoever left
out the mana won 216 and lost 274.

It says nothing about which troops beat which. It also leaves out shields, cultures and races. They make a usual army 2
to 5% better, and one of only elven infantry of the Norse 10%, while the computer attacks a rival when it is no more
than 10% weaker, and guards only when it is 1.6 times as strong.

## How often captains are right

```
dotnet run --project src/Covenant.Cli -c Release -- forecasts 60
```

lets the computer play campaigns. Every turn it asks the captains [what they expect](battles.md#what-captains-expect) of
two battles against somebody whom that player knows of, one of them against whoever is closest in strength, and then
really fights each of these battles eight times. In 60 games on First Steps and random worlds, up to turn 40, that made
8,569 battles:

| They expect | battles | won | lost | strength left, expected and real | squads left, expected and real |
|---|---|---|---|---|---|
| a victory | 7,393 | 98.8% | 1.2% | 86%, 84% | 8.6, 8.5 |
| probably a victory | 186 | 64% | 36% | 34%, 29% | 5.9, 5.1 |
| it can go either way | 195 | 35% | 65% | 19%, 22% | 3.0, 3.4 |
| probably a defeat | 100 | 17% | 83% | 19%, 19% | 2.6, 2.8 |
| a defeat | 695 | 1.1% | 98.9% | 27%, 28% | 3.0, 3.0 |

- They are least sure of guards of nobody who have [grown stronger](world.md#lairs-and-roaming-creatures) since the
  player saw them: 10% of the victories that they expect there are lost, and 0.2% of all others. The game says of such a
  place that its guards are probably stronger now, and an army stops when it sees that they are. These places are also
  why an open battle is lost more often than won. Without them it is 44% and 56%.
- The lord falls in 0.4% of the battles that they expect to win, and in 0.1% without those guards.
- More battles ahead would not help. In an earlier run with 15 instead of 9 hardly a row changed.

The strength alone, which the swords used to stand for, says less. It is much closer since it
[counts mana and artifacts](#strength). Before, an attacker who looked barely stronger won nearly always, because
their magic was missing from the number:

| Strength of the defenders | won, without magic | won, now | strength left, now |
|---|---|---|---|
| up to 66% | 99.4 to 100% | 98 to 100% | 70 to 96% |
| 66 to 80% | 98% | 90% | 54% |
| 80 to 95% | 89% | 58% | 36% |
| 95 to 110% | 66% | 22% | 28% |
| 110 to 150% | 20% | 4% | 25% |
| more | 5% | 1% | 28% |

Whoever attacks somebody of the same strength loses more often than not in this report. One reason are guards who have
grown since the player saw them. In even battles between two known armies nobody has such an edge.

It takes a thirtieth of a second for each place on the first turn and an eighth from turn 20 on. In a world of 16
players an army on turn 40 knows of 22 places with somebody to fight, and all of them take 2.6 seconds on one thread.
The game uses up to four in the background and begins with what the mouse points at, and asking takes the game itself
up to 4 thousandths of a second. On the first turn there are 10 places, and 0.3 seconds.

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
one by the computer. Both armies are drawn by lot and worth the same. The first champion comes with the starting army and
knows the spells of the first library, and an army of eight squads has two of them. Nobody gives up. Each army is led by
hand twice, once as the attacker and once as the defender, so whoever leads as well as the captains wins 50%. The numbers
are battles won out of 400, so they are off by less than 5.

| The player | 3 squads | 5 squads | 8 squads | before: 3 | 5 | 8 |
|---|---|---|---|---|---|---|
| uses "Automatic" | 50% | 50% | 50% | 50% | 50% | 50% |
| advances into the middle of the enemies | 53% | 45% | 48% | | | |
| sends each squad at the closest enemy | 30% | 17% | 16% | 32% | 24% | 19% |
| sends everybody at the same enemy | 50% | 47% | 32% | 30% | 19% | 12% |
| walks into the middle of the enemies | 0% | 1% | 1% | 0% | 0% | 0% |
| waits until they are close, then uses "Automatic" | 31% | 41% | 43% | 73% | 83% | 83% |
| gives no order at all | 18% | 22% | 20% | 43% | 44% | 26% |

"Before" is the same report before squads could advance, when the computer sent its squads in one after the other. Then
the best that a player could do was to wait for them. Now it keeps [its line](battles.md#how-the-computer-leads-squads),
and to advance is about as good as what the captains do. Who sends squads one by one still loses, because they arrive
one by one.

In both columns champions choose their spells alone. Without that a player who never casts wins at most 3% of these
battles whatever else they do, because the other side does cast. Before, champions cast nothing unless the player aimed
each spell, and without that the best was 31%, for five squads that waited first.

Whoever attacks and only waits rarely wins any more, because the defenders wait too. Of these battles 78% end undecided
with three squads, and about 45% with more, and then the attacker withdraws. Whoever waits as the defender wins as often
as the captains do.

## Whole campaigns

```
dotnet run --project src/Covenant.Cli -c Release -- campaigns 200
dotnet run --project src/Covenant.Cli -c Release -- handicaps 200
```

The first lets the computer play whole campaigns on every world and sums up how often the players meet, when, at what
odds, and who wins. It also plays against someone who only ends the turn. The computer should come for them in nearly
every game, but not in the first turns. It does in 95 to 100 of 100, around turn 32.

Since then the grid of the world became twice as fine, and everybody has half as much health again. Distances, travel
times and sight stayed the same, but no single game is the same as before, so the other numbers on this page are still
the older ones. Since the guards of nobody [grow stronger](#how-dangerous-the-wilderness-stays) and armies
[keep their line](battles.md#how-the-computer-leads-squads), 200 games for each row of the first report and 100 for each
of the second say:

- Between equals, with 400 games on each world, Order wins 409 of 800 games and Chaos 324, and 67 are still open on turn
  60. It is 206 to 155 on First Steps and 203 to 169 in random worlds. Half of these games end by turn 34 and 33. Whoever
  moves first wins 355 and loses 378.
- No single reason for that has turned up. When Order won 415 and lost 323, before the computer filled its army first, it
  still won 196 and lost 170 with the two sides exchanged on First Steps, 237 and 137 there with only their armies
  exchanged, 388 and 342 with the spells of the other, and 425 and 310 with their creatures. Their
  [cultures](#cultures-and-races) are nearly even since, 404 to 352, and Order still wins as often as before. So it is
  probably several small things together. Whoever plays First Steps begins as Order, so it makes the first game easier.
- The computer beats a rival who only ends the turn in 196 to 200 of 200 games.
- A player with the income of the hard level wins 64 of 100 and loses 25, and with all artifacts 76 and 23. The easy
  level has a [report of its own](#a-beginner-on-every-level).
- Whoever builds nothing new wins 161 of 400 games and loses 207, so buildings pay off, as they should.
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

Then one of the two begins with two other buildings that belong together, instead of the barracks and the archery range,
and its troops only ever come from there: from the barracks and the light armoury, from the stables and the coursers,
from the archery range and its armoury, or from the mages' tower and the summoning circle. If each of them wins about
half of the games, there is more than one good way to begin. Three of them do, 41 to 47 of 100, but the archery range
wins 59. The stables won 68 before mercenaries came. With 200 games per row they won 123 of 200 then and 98 now. Keeping
to one branch helps by itself, and a head start in it helps too, which is why the computer now buys its buildings for
troops in one branch only.

Mercenaries and merchants visit both players about equally often: 7.9 and 7.9 times in a game on First Steps, 8.6 and
8.9 times on random worlds, and with 200 games per row no row differs by more than 0.4. In a game between equals each
computer player hires 3 or 4 squads of mercenaries and recruits 5 or 6 squads fewer than before, and buys better trade
about once and an artifact about once. Games between equals end sooner: on First Steps a tenth of them by turn 17
instead of 26, and only 17 of 100 stay open instead of 32. With 200 games per row the second hundred stayed close to
before, 21 open instead of 23, so part of that is chance. Whoever moves first won 46 of the 83 decided games on First
Steps and 35 of 78 on random worlds, which is chance as well.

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

## How dangerous the wilderness stays

```
dotnet run --project src/Covenant.Cli -c Release -- wilderness 200 turnsPerLevel=10 squadsPerTier=3
```

lets the computer play whole campaigns. Every ten turns it takes the player with the strongest army and counts the
places of nobody that this army could reach within five turns of marching. A place is a match for it when its guards are
worth 60 to 90% of the army. Against that many an army wins [most battles](#how-often-captains-are-right), but loses a
third to a half of its strength. Without the last two words the report only measures the rules as they are.

Before, all guards stayed as they were on the first turn, and only newcomers in empty lairs gained levels. Now everybody
[grows stronger](world.md#lairs-and-roaming-creatures) after every 8 turns, and computers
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
- Something weaker is always there as well, above all hamlets, villages and lairs of the first tier. After 40 turns the
  strongest group in any of those is still worth no more than two thirds of the army that everybody begins with.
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
Before, the computer drew lots between buildings and squads from the first turn on. 300 games in each world against
that one, which called 3 to 4 creatures a game:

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

So building up first beats rushing. Whoever leaves out what pays for itself falls behind, and so does whoever is too
careful. But even more patience changes nothing any more. Neither does it matter for how many turns the gold should last,
or if a building may take 12 turns to pay for itself.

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
their battles. They build what soon pays for itself, recruit the dearest squads that they can feed, and keep everybody in
one army, which goes for the closest prey that is weak enough and defends places in danger. A careful one attacks guards
of free places that are up to half as strong, and rivals up to 60%. A bold one attacks guards up to 62%, places of
rivals up to 88%, and their armies up to 95%. Nobody has shown yet that people play like that. In 400 random worlds for
each row, up to turn 60:

| Level | careful: won, lost, open | bold: won, lost, open | half of the first attacks come by turn |
|---|---|---|---|
| Easy | 179, 102, 119 | 225, 84, 91 | 27 |
| Normal | 67, 292, 41 | 97, 266, 37 | 23 |
| Hard | 20, 371, 9 | 36, 359, 5 | 20 |

A careful beginner should lose no more than a third of the games on the easy level. With 65% of the income for the rival
they lost 127 of these 400 games, before guards grew stronger and before the computer kept its line in battle. With
both they lost 193, and with half of the income 108. Then rivals learned to
[fill their army first](#the-computer-player), and with half of the income they won 165 again. So places pay a rival 40%
of what they pay a human there. In 600 other worlds the careful one loses 147 games with that and the bold one 110.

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
  120 more. That makes 1,320 for level 5, 5,670 for level 10 and 53,070 for level 30. A battle brings as much as the
  other side has lost, shared by everyone who survives. So only those who often fight in small armies get far.
- **Provisional.** With every level, troops gain 10% of what they began with in health, damage and price, and champions
  12%.

The balance report lets a single squad fight more and more squads of level 1, until they have the better of it. This is
how many it is as strong as:

| Level | 1 | 2 | 5 | 10 | 20 | 30 |
|---|---|---|---|---|---|---|
| A champion, against light infantry | 2.4 | 2.6 | 3.5 | 5.2 | 8.1 | 11 |
| A rogue | 1.7 | 1.9 | 2.7 | 4.2 | 6.8 | 10 |
| A mage | 1.4 | 1.5 | 2.1 | 2.8 | 4.7 | 6.4 |
| Troops, against their own kind | 1 | 1.2 to 1.3 | 1.5 | 2.0 to 2.3 | 3.2 to 3.5 | 4.3 to 4.8 |

Light infantry is cheap. Squads of average price are about twice as strong, so at level 10 a champion can take on two or
three of those, and a whole army of them beats even a champion of level 30.

The table counts no [skills](#skills). Fighting makes a champion a good deal stronger alone, as the end of the report
`skills 400 duels` says. A captain is as strong as this many squads of light infantry, or, after the comma, of heavy
infantry, which cost two and a half times as much:

| Level | 1 | 3 | 5 | 10 |
|---|---|---|---|---|
| Without Fighting | 2.3, 0.6 | 2.8, 0.9 | 3.4, 1.3 | 5.2, 1.6 |
| Fighting 1 | 2.6, 0.8 | 3.5, 1.3 | 4.3, 1.4 | 6.5, 2.2 |
| Fighting 2 | 3.3, 1.2 | 4.3, 1.4 | 5.2, 1.6 | 8.0, 2.5 |
| Fighting 3 | 3.8, 1.4 | 4.9, 1.6 | 6.3, 2.0 | 9.3, 2.9 |

So whoever has Fighting as their specialization and learns all of it is worth almost twice as much alone at level 10:
about three squads of heavy infantry, but nine of light. An army of all types still beats them every time. The lords of
computer players are of level 4 on turn 40, so that is rare. The designer should decide if it is too much.

Parrying and dodging made champions and heroes about 12% stronger than without; a rogue at level 1 measured less than
that, but the numbers of a single row move by a tenth from run to run.

[Force and poise](battles.md#force-and-poise) made riders of a high level weaker against many riders of level 1, most
likely because charges interrupt riders now and levels add little poise. Light and heavy cavalry of level 30 match 4.7
and 4.6 squads instead of 5.5 and 5.4. Nobody else changed by more than a tenth of a squad.

Since [crowds do not push anybody around](battles.md#bodies-and-weight), champions of level 30 match 11.3 squads instead
of 12.0, and rogues 9.9 instead of 11.4, most likely because the crowd gets around them. Up to level 10 hardly anything
has changed.

The warrior of the warriors' guild fights like the champions of today. The rogue costs 250 and the mage 225 instead of
300: what they lack in a fight is worth about 70 gold for the rogue, whose bow and stealth do not count here, and for
the mage about 100, of which the 60 more mana give back about 15 (see [Spells](#spells)). Now that champions learn
[skills](#skills), the designer may want to look at that again: five of the six help an army just as much whoever knows
them, and only Fighting depends on how well the champion fights.

## Known gaps

- Twelve squads are the most an army can have, and a full army of expensive squads is far stronger than one of cheap
  squads. The answer is what they need every turn, about a twentieth of their price. Computer players have about eleven
  squads on turn 21, all their armies together, so a full army has hardly been put to the test.
- Which faction wins more often between the computer players changes with every new unit or rule, because an edge of one
  percent in battle is enough for that. The newest numbers are under [Whole campaigns](#whole-campaigns).
- In one of ten random worlds the computer has not beaten a rival by turn 60 who does nothing at all, mostly because it
  has not found them.
- In 17 of 200 games between computer players on First Steps, and in 20 of 200 in random worlds, nobody has won by turn
  60.
- What a building is worth also depends on who builds. The computer knows what pays for itself, but draws everything else
  by lot.
- A worth holds for armies of the other types. Against an enemy who brings only riders, spears are worth more.
- The results describe the battle AI. If it plays a unit badly, the unit looks weak.
- Nothing here measures fun.
