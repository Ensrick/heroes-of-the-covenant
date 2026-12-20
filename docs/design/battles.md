# Battles

**Decided**

- Speed from 0.5x to 10x in steps of 0.5, 2x by default. Pausing is always possible, and orders can be given while paused.
- Drag a box to select several squads.
- Shots are limited: about 60 on the ground, fewer for flyers.
- No unavoidable instant kills.
- An automatic battle is the same simulation with the computer on both sides, with the same experience.
- Riders gather momentum, trample through a formation, hurt what they hit, and knock fighters of human size back or
  down. Resistance uses up the momentum, until they fight on from the saddle. Infantry with spears can brace against a
  charge.
- A shot can miss. How often depends on the shooter.

**Provisional**

- You command whole squads. Each figure moves, fights and dies on its own.
- Damage = attack x 100 / (100 + armour), times 1.25 against a role the unit is strong against, times a roll between
  80% and 120%. One hit in twenty is critical and does 175%.
- Damage beyond a kill carries over to the next figure of the squad.
- Archers without shots fight hand to hand. A shot that misses does nothing, and the chance is the same at every
  distance.
- A squad without orders waits. It goes for enemies that come within 6 tiles, or that hurt it from farther away.
- A squad told to hold never leaves its place and fights only what is in reach. Only a charge can move it.
- A move ends when every living figure has reached its place. Then the squad waits.
- Being hit does not interrupt an attack. Otherwise swarms could stop a strong single figure from ever acting.
- After 60 seconds without damage the battle ends undecided and the attacker withdraws. It also ends undecided when
  both sides lose their last squad at the same moment.
- At speeds above 2x, the battle pauses once when the first blow falls.
- Faiths have no built-in advantage over each other. Their units, spells and resistances make the difference.

## Charges

**Provisional**. The numbers are in `content/base/rules.json` and in the units.

- Momentum grows with every step of a straight run. A full charge takes 4 to 5 tiles. A turn keeps only the part that
  points in the new direction: a wide curve costs little, turning back costs everything, and so does stopping.
- Riders get faster with momentum, up to half again as fast.
- With at least 30% of a full charge, riders do not stop for a fight. Everyone they touch takes their impact once, less
  when there is less momentum left. A victim as tough as the rider uses up 40% of a full charge, a tougher one more.
  Toughness is health and armour together.
- The victim is thrown back, the farther the lighter it is. At half a charge or more, fighters of human size also fall.
  They lie there for 1.5 seconds and cannot be knocked down again for another 4.
- Below 30%, or when nobody new is ahead, the charge is over and riders fight from the saddle.
- A spearman who has stood still for half a second, and is not fighting anyone, stops a rider at the length of the
  spear. The rider takes up to ten times a normal blow. The spearman is then busy with this rider, so every spear stops
  only one.
- Spearmen without orders, or led by the computer, stand still while riders charge at them.
- An order to move also rides through enemies on the way.
- Mounted archers shoot as long as they can. They charge only when they have no shots left.

## Spells

**Provisional**. The numbers are in `content/base/spells.json`, and [Factions](factions.md#spells) says who knows what.

- Champions cast. They need mana, and the realm needs enough magic for the spell.
- A spell is an order to one squad: walk until the target is in range, stand still for a while, and it is done. Only then
  does it cost its mana. A new order ends the attempt, and whoever is knocked down starts again.
- Spells hurt, heal, or change speed, damage and armour for a while. Some of them reach everyone around their target, but
  never the other side.
- Damage from a spell follows the rules for blows: armour helps against it, and what is beyond a kill carries over to the
  next figure. It cannot miss. A waiting squad goes for a caster who hurts it.
- Healing helps the living, the worst wounds first. Nobody comes back to life.
- The same spell again only makes a change last longer. Different ones add up, but a fifth of the speed and the damage is
  always left, and armour never falls below -50.
- [Artifacts](world.md#artifacts) can change the same numbers for a whole battle. They add up with spells.
- Damage, healing and mana grow with the level of the caster like health does. Every level of magic gives all casters of
  the realm 60 mana on top of the 120 that a champion has, about enough for one more spell.
- Mana returns at the start of every turn. Whoever fights twice before that has to make do with the rest.
- A spell costs as much mana as one cast of it is worth in gold, see [Balance](balance.md#spells). So none of them is
  better than the others, and the situation decides.

## How the computer leads squads

**Provisional**. It plays its own side, and both sides of an automatic battle.

- At the start archers stand behind everyone else. In each line the slowest squads take the middle and the fastest the
  wings. The same goes for the squads of a player.
- It attacks whoever is near and easy to beat, and stays with a target once chosen.
- A caster picks the spell that does most for its mana. That is counted in gold: health that is hurt or healed, and what a
  change adds to the damage that the squad deals at that moment, or spares it. It keeps its mana when nothing is worth it.
- Mounted archers ride away from slower enemies who come within 4 tiles, turn, and shoot again. They stop doing that
  when there is no room, or when riders as fast as they are come after them.
