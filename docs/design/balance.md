# Balance

Balance should be calculated first, then measured, then judged by people. This page covers the first two.

## What a squad is worth

For a figure with damage per second `d` and effective health `E = health x (100 + armour) / 100`, a squad of `N` figures
is worth

```
value = sqrt(d x E x N x (M x N + 1) / (M + 1))        with M = 4 squads per side
```

This is Lanchester's square law for small numbers: a squad loses attackers as figures fall, so strength grows with the
square of its size. The root turns strength into a price, so that twice the gold buys about twice the army.
`M` is the battle size we price for, because a swarm is worth more in a large battle than in a duel.

Worked examples, which are also unit tests:

| | Goblins | Troopers | Ogre |
|---|---|---|---|
| Figures, health, armour | 6, 600, 0 | 4, 1100, 25 | 1, 6000, 50 |
| Attack, interval | 120, 1.0 s | 200, 1.25 s | 900, 2.0 s |
| `d`, `E` | 120, 600 | 160, 1375 | 450, 9000 |
| Value | 1469 | 1729 | 2012 |

## What the formula does not know

It assumes that everyone can reach an enemy. Swarms, range, speed and terrain break that. So we also measure:

```
dotnet run --project src/Covenant.Cli -c Release -- balance
```

prints a table of simulated battles between all units, three squads against three, half with the sides swapped. It
shows the **margin**, the share of health the winner keeps, because win rate hides how close a fight was: an edge of 5%
already wins nine battles in ten.

Read it like this: units of similar value should have small margins. A unit that loses to everything of its value is
too expensive, one that beats everything of its value is too cheap. Large margins against a role a unit is strong
against are intended.

## Whole campaigns

```
dotnet run --project src/Covenant.Cli -c Release -- campaigns
```

lets the computer play a hundred games on every world and sums up how often the players meet, when, at what odds, and
who wins. It also plays against someone who only ends the turn. The computer should come for them in nearly every game,
but not in the first turns. CI prints this table for every pull request.

## How far levels reach

- **Decided.** Levels have no upper limit. **Not built yet:** the prototype stops at 5 for troops and 10 for champions.
- **Decided.** A warrior of level 10 beats about three basic squads alone, but never a whole army.
- **Provisional.** Every level needs more experience than the one before.

## Known gaps

- Armies are limited by slots, so a cheap squad is worth less than its price in a full army. Keep the values of one tier
  close together.
- Archers are priced by their damage alone, without credit for range. That has to change before races differ in range.
- The results describe the battle AI. If it plays a unit badly, the unit looks weak.
- Nothing here measures fun.

Next steps: compare whole armies at equal gold instead of single units, and find units that are never worth choosing.
