# World

**Decided**

- One click shows the path and how far this turn reaches. A second click on the same tile goes.
- Nobody is ever locked in: a rested army can always take one step, however rough the ground.
- The camera follows what computer players do.
- Rough ground and shallow water are slow, not impassable. Only open sea is closed, until there are ships.

**Provisional**

- The slowest squad sets the pace of an army. An army has at most 12 squads.
- Armies join by moving onto each other, up to that limit.
- Squads heal 15% of their full health per turn, the guards of sites too. Living figures recover first, then fallen ones
  return. A squad that loses its last figure is gone.
- A computer army rests until it has at least 95% of its strength. Then it goes for the closest fight worth taking:
  guards when it is twice as strong, a rival when it has at least 90% of their strength. Closer fights with guards cost
  more squads than they bring. The numbers are in `content/base/rules.json`.
- When a computer player attacks you, you lead the defence yourself or leave it to the computer, as with your own
  attacks.
- What one side loses in a battle is experience for the other, shared equally by its surviving squads, whoever won.
- A beaten army that escaped flees to a free tile next to the battle, if it can step there. Otherwise it is lost. A
  beaten attacker stays where it was.
- A player without armies is defeated. This changes once there are towns.
- The last player standing wins. If the last two armies destroy each other, nobody does. The game ends with your own
  defeat, even if several rivals are left.

## Random worlds

- **Decided.** The same seed gives the same world. Random and hand-made maps use one format.
- **Provisional.** Every player gets the same kinds of sites with the same guards and loot, at travel costs that differ
  by at most 25%. Danger and loot grow with distance.
- **Provisional.** Roads join all starts, so every world can be crossed on foot.

`dotnet run --project src/Covenant.Cli -c Release -- mapcheck 1000` tests a thousand seeds.

**Wanted, not built yet** (decided): villages worth owning, garrisons that grow with their buildings, guards at captured
sites, lairs that fill again, legendary creatures that can join an army.
