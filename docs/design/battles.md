# Battles

**Decided**

- Speed from 0.5x to 10x in steps of 0.5, 2x by default. Pausing is always possible, and orders can be given while paused.
- Drag a box to select several squads.
- Shots are limited: about 60 on the ground, fewer for flyers.
- No unavoidable instant kills.
- An automatic battle is the same simulation with the computer on both sides, with the same experience.
- Riders gather momentum, trample through a formation, hurt what they hit, and knock fighters of human size back or
  down. Resistance uses up the momentum, until they fight on from the saddle.

**Decided, not built yet**

- Shooters and skirmishers have only so many shots, and can be told to shoot or to fight hand to hand.
- What squads carry decides little of their strength, see [Equipment](equipment.md).

**Provisional**

- You command whole squads. Each figure moves, fights and dies on its own.
- Damage beyond a kill carries over to the next figure of the squad.
- Archers without shots fight hand to hand.
- A squad without orders waits. It goes for enemies that come within 6 tiles, or that hurt it from farther away.
- A squad told to hold never leaves its place and fights only what is in reach. Only a charge can move it.
- A move ends when every living figure has reached its place. Then the squad waits.
- Until there is [poise](#force-and-poise), being hit does not interrupt an attack. Otherwise swarms could stop a strong
  single figure from ever acting.
- After 60 seconds without damage the battle ends undecided and the attacker withdraws. It also ends undecided when
  both sides lose their last squad at the same moment.
- At speeds above 2x, the battle pauses once when the first blow falls.
- With weapons, no faith has a built-in advantage over another. Against spells, each of them has its own small
  [resistances](#resistance).

## Blows and shots

**Decided**

- Every attack goes through three steps:
  1. Accuracy decides if it lands.
  2. Whoever is attacked can parry or dodge it. That never helps more than 60% of the time.
  3. Armour takes away a part of the damage that still gets through, but never more than half. It helps nobody to avoid an
     attack.
- These shares do not add up, and there is no third one on top. With the best of both, 40% of the attacks get through
  and do half of their damage, so a fifth is left. Hardly anyone comes close to that, not even the best heroes.
- Ordinary troops only hurt with their weapons. Their faith adds no damage.

**Decided, not built yet**

- Blows can miss as well. So far only shots do.
- Defence is something else. Large creatures above all take less damage because of what they are. Offence goes through
  it.
- Troops of human size all have the same reach. A longer reach, blows that hit several at once, and the force to throw
  somebody back belong to single attacks.

**Provisional**, and how it works until then

- Damage = attack x 100 / (100 + armour), times 1.25 against a role the unit is strong against, times a roll between
  80% and 120%. One hit in twenty is critical and does 175%. So each point of armour makes a figure last 1% longer, and
  100 points halve the damage. Armour counts up to 100, so that it never takes away more than half, also with spells
  and artifacts.
- Only shots can miss. How often depends on the shooter, and it is the same at every distance. A shot that misses does
  nothing.
- Champions and heroes parry or dodge 20% of the blows and shots that would land on them, the rogue 30% and the mage
  10%. Troops do not yet. Charges and spells can be neither parried nor dodged. The most is `mostAvoidance` in
  `content/base/rules.json`, and `avoidance` of each unit says how much it has.
- Light infantry reaches a little farther than the others. Later only its spears against a charge do that.

**Open**

- How defence and offence work together, and all their numbers.
- If armour is still counted in points. For now it is, and 100 is the most that helps. No unit has more than 60, but
  spells and artifacts can get there.
- If shots and charges can be dodged too. For now shots can and charges cannot.
- Who parries and dodges how well. Only champions and heroes do for now.
- Small improvements that a single squad buys or finds and keeps are an idea for later.

### Force and poise

All numbers here are examples to test. None of them is fixed yet, and neither is the way to roll.

**Decided, not built yet**

- Damage, force and interruptions are worked out apart from each other. A blow can hurt without making anyone react, and
  a weak blow from somebody massive can throw a smaller figure through the air. The rules about damage and about
  avoiding a blow stay as they are.
- The force of a blow comes above all from the mass of the attacker, then from the weapon, the attack itself and, when
  it matters, momentum. A war hammer staggers more than a dagger that does as much damage per second. Without a weapon
  the mass is still there: the bare fist of a giant is terrible all the same. The swipe of a dragon can throw farther
  than its bite, which hurts more.
- Poise keeps a figure on its feet. It comes above all from mass, then from full health and defence. Health and defence
  count less the more there is of them, so that no number of levels makes up for a much greater mass. Full health counts
  and not what is left, so that nobody who is wounded falls from one stagger into the next.
- Close to a limit, a little luck decides. A great difference decides alone, however the roll goes. A goblin never
  throws a dragon. A tough dwarf shrugs off the blows of goblins, but flies from the swipe of a dragon. Two who are just
  as massive, tough and well defended rarely stagger each other.
- An attack that misses, or is easily avoided, shows nothing and interrupts nothing. Only a dangerous attack that is
  narrowly avoided makes the defender parry or dodge where it can be seen, and that interrupts them. Massive defenders
  do not react to trifles. A hero who parries well does not attack weak enemies less often because of it.
- A hit compares force and poise. The more the force exceeds the poise, the worse it gets: a stagger, a heavy one, a
  throw back, a fall, and a flight through the air. Thrown back is not the same as knocked down. Whoever is immune to
  something is spared it. Dragons never fall or fly, and at worst stagger heavily.
- A flinch or a light stagger shows in a part of the body, and the attack goes on. A heavy stagger, a parry or dodge
  that can be seen, and a fall interrupt it.
- Interruptions cannot keep anybody from acting for good. All attackers together, parries and dodges included, can only
  interrupt a figure so often. After an interruption it resists the next ones for a while, and after several ordinary
  ones its next attack goes through to the end. Overwhelming force, like a charge, the swipe of a dragon or a stone from
  a siege engine, interrupts all the same. Protection from interruptions is no protection from damage.
- Four tests show if it works: a veteran among five goblins, two tough equals in a duel, a war hammer against a dagger
  that does as much damage per second, and a giant or a dragon against a veteran dwarf. They count the attacks that are
  completed and the time that someone cannot act, not only the damage.

**Provisional**, to begin the tests with

- Poise is 60% mass, 25% full health and 15% defence.
- A roll that is close to the middle most of the time, like three dice of six, changes the force by up to a fifth.
- Force as a share of poise:

  | Force | What happens |
  |---|---|
  | below 50% | nothing |
  | 50% to 85% | perhaps a light stagger |
  | 85% to 125% | perhaps a heavy stagger |
  | 125% to 175% | thrown back |
  | 175% to 250% | knocked down |
  | above 250% | thrown through the air |

**Open**

- All shares, limits and chances, the roll, how long the protection lasts, and how often interruptions may come.
- The mass of every unit.
- If a heavy stagger stops a spell, as a fall does.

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
- Until there is [poise](#force-and-poise), toughness stands in for it, and only charges throw anybody back or down.
- Below 30%, or when nobody new is ahead, the charge is over and riders fight from the saddle.
- A spearman who has stood still for half a second, and is not fighting anyone, stops a rider at the length of the
  spear. The rider takes up to ten times a normal blow. The spearman is then busy with this rider, so every spear stops
  only one.
- Spearmen without orders, or led by the computer, stand still while riders charge at them.
- An order to move also rides through enemies on the way.
- Mounted archers shoot as long as they can. They charge only when they have no shots left.

**Open**: if infantry with spears can brace against a charge. The designer has not decided that, and it works as above
until they do.

## Spells

**Decided**

- Every spell belongs to one of the eight [elements](factions.md#faith), whether it hurts or weakens. For now each
  belongs to an element of its faith.

**Provisional**. The numbers are in `content/base/spells.json`, and [Factions](factions.md#spells) says who knows what.

- Champions cast. They need mana, and their realm has to know the spell.
- A spell is an order to one squad: walk until the target is in range, stand still for a while, and it is done. Only then
  does it cost its mana. A new order ends the attempt, and whoever is knocked down starts again.
- Spells hurt, heal, or change speed, damage and armour for a while. Some of them reach everyone around their target, but
  never the other side.
- What damage from a spell does beyond a kill carries over to the next figure. A spell cannot miss. A waiting squad goes
  for a caster who hurts it.
- Armour helps only against weapons. Against spells, [resistance](#resistance) does.
- Healing helps the living, the worst wounds first. Nobody comes back to life.
- The same spell again only makes a change last longer. Different ones add up, but a fifth of the speed and the damage is
  always left, and armour stays between -50 and 100.
- [Artifacts](world.md#artifacts) can change the same numbers for a whole battle. They add up with spells.
- Damage, healing and mana grow with the level of the caster like health does. The mages' tower and the two larger
  libraries each give all casters of the realm 60 mana on top of the 120 that a champion has, about enough for one more
  spell.
- Mana returns at the start of every turn. Whoever fights twice before that has to make do with the rest.
- A spell costs as much mana as one cast of it is worth in gold, see [Balance](balance.md#spells). So none of them is
  better than the others, and the situation decides.

### Resistance

**Decided**

- Each element of a faith gives its people 10% against itself and takes 10% away against its opposite. A pure faith has
  20% against its element and 20% less against the opposite. Opposites in one faith cancel each other out.
- Whoever ends up below zero is hurt more than others.
- The sum ends at 80%.

**Decided, not built yet**, because nobody has any of it yet

- Everyone has one resistance for each of the eight elements. It is the sum of all that they have:

  | Resistance to | Helps against |
  |---|---|
  | magic | all eight |
  | the elemental forces | Fire, Water, Earth and Air |
  | the spiritual forces | Life, Death, Order and Chaos |
  | a single element | only this one |

- With 10% against magic, 15% against the elemental forces and 20% against Fire, somebody has 45% against Fire, 25%
  against Water, Earth and Air, and 10% against the others.
- Only somebody who is said to be immune, like a creature of fire against Fire, reaches 100%. That holds against
  everything harmful from this element.

**Provisional**. The numbers are in `resistance` of `content/base/rules.json`.

- Resistance takes its share away from the damage of a spell, and from the time that a spell which weakens lasts. A
  squad with 20% against Order takes 80% of the damage of a spell of Order, and one with -20% takes 120%. Healing and
  what helps the own side are never resisted.
- Everyone resists what the faction that they fight for resists, whoever they are: also creatures that joined. Wild
  creatures resist nothing. For recruits of another people, such as those of a captured town, that is decided: they take
  the faith of the faction that they serve, see [Equipment](equipment.md).
- So Order and Chaos, which are opposites, each hurt the other's squads a fifth more with their spells.

**Open**

- If somebody who resists half of a spell that weakens them has half the time of it, or half the chance to avoid it.
- Whose elements count for creatures and for mercenaries: their own, or those of the faction that they fight for.
- Which spells people with two different elements in their faith know.

## How the computer leads squads

**Provisional**. It plays its own side, and both sides of an automatic battle.

- At the start archers stand behind everyone else. In each line the slowest squads take the middle and the fastest the
  wings. The same goes for the squads of a player.
- It attacks whoever is near and easy to beat, and stays with a target once chosen.
- A caster picks the spell that does most for its mana. That is counted in gold: health that is hurt or healed, and what a
  change adds to the damage that the squad deals at that moment, or spares it. It keeps its mana when nothing is worth it.
- Mounted archers ride away from slower enemies who come within 4 tiles, turn, and shoot again. They stop doing that
  when there is no room, or when riders as fast as they are come after them.
