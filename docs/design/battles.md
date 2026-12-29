# Battles

**Decided**

- Speed from 0.5x to 10x in steps of 0.5, 1x by default. Pausing is always possible, and orders can be given while paused.
- Battles are seen from the same angle as the world map, with figures that stand on the ground. The camera looks down from
  30 degrees above the ground, is turned by 45 degrees and has no perspective, so tiles are twice as wide as high.
- Battles are slow enough to follow and to give orders in, and fighters have enough health that they do not all fall at
  once. See [how long they last](balance.md#how-long-battles-last).
- Drag a box to select several squads.
- Shots are limited: about 60 on the ground, fewer for flyers.
- No unavoidable instant kills.
- An automatic battle is the same simulation with the computer on both sides, with the same experience.
- Riders gather momentum, trample through a formation, hurt what they hit, and knock fighters of human size back or
  down. Resistance uses up the momentum, until they fight on from the saddle.
- Shooters and skirmishers have only so many shots, and can be told to shoot or to fight hand to hand, see
  [Shooting or hand to hand](#shooting-or-hand-to-hand).
- Giants and creatures as large swing at several enemies at once and knock them around. It takes many units to bring one
  down, and it is good against smaller, weaker units. When they group up and surround it, it can crash through them like
  cavalry, or swing and hit many of them, and knock them everywhere, see [Large creatures](#large-creatures).
- Only those who were on the field learn from a battle, see [Who learns from a battle](#who-learns-from-a-battle).
- The player always stands at the bottom of the field, close to the enemy, and the field is as large as the armies need,
  see [Battlefields](#battlefields).
- The dead stay where they fell. No body disappears from a battlefield for as long as the field can be seen.
- When a rider is killed by somebody of about normal size, the mount lives in about half of the cases. It wanders off
  without aim, towards the edge of the field, and is gone there. When the rider was knocked down or thrown, or was
  killed by a massive creature, the mount dies with them. This is only for the eye: a mount without a rider fights
  nobody, cannot be chosen or hit, is in nobody's way and changes no number.

**Decided, not built yet**

- What squads carry decides little of their strength, see [Equipment](equipment.md).

**Provisional**

- The view shows everybody by itself. It gives way at once when somebody would leave it, and slowly closes in when they
  come together, so that the fight fills the screen. It keeps still while the battle is paused and while the player
  selects squads or aims a spell. The wheel, the arrow keys, the middle mouse button and an edge of the screen move it,
  and it stays there until Home shows everybody again.
- One can see who strikes whom. A pale trail follows the weapon, and blood or sparks fly where a blow hurts somebody,
  sparks if they wear armour. A narrow parry flashes white. Dust rolls away from whoever is thrown back, and rises where
  somebody falls. An attack that misses, or is easily avoided, shows nothing. In a fast battle all of this still passes
  at most three times as fast as usual.
- Arrows, bolts and javelins are light, with a trail and a shadow. Those that hit nobody stay in the ground, up to 80 of
  them.
- After the last blow the field stays for two and a half seconds. Whoever falls gets to the ground, the winners raise
  their arms, and large letters say how it ended. Once they stand there, a click, Enter or Esc goes on at once.
- The field is open ground like that where the armies met on the map, with a few rocks that nobody can cross. Around it
  lies what the map shows there. The place that is attacked stands behind its defenders. When those are the player, who
  begins at the lower end, it stands beside the field instead, as close to them as it can without hiding anybody. Only
  the rocks change the fight.
- The ground of the field shows where it is. Tilled land lies before a village, paving with gaps before a temple, a road
  and cobbles before a town, bare earth and bones before a lair, and rails before a mine. Leaves, puddles, stones and
  sand lie where the map shows woods, marshes, hills and water. All of it is flat, hides nobody and stops nobody. Behind
  the two far edges, where nobody stands, there are houses, tents, fences, columns or trees, whatever belongs there. Two
  places of the same kind look a little different, and each of them always the same.
- Everybody has a ring under their feet in the colour of their side, and a second white one while they are selected. The
  rings of creatures and bandits that belong to nobody are broken. Rest the mouse on somebody to read who it is.
- The dead are a fifth darker than the living and have no ring, so one can tell them apart and still see who they were.
  They lie flat, so whoever stands or walks there covers them for that long.
- A mount can outlive its rider whether a blow, a shot or a spell has killed them, as long as it did not come from a
  large creature. The breath of a creature burns both of them. A rider counts as thrown if they lay on the ground or
  were in the air, or if the force of that hit would have thrown them. `mountsLive` in the rules is the chance. A pack
  can say with `mountFalls` that a mount never goes on alone. It walks to the closest edge at an easy pace, in wide
  bends that no other mount takes, around rocks and through everybody, with a shadow and no ring. It wears the colours
  of its side for as long as it can be seen. Where a pack has pictures of a rider and none of the mount alone, the two
  fall together.
- Every squad has a small banner above it in the colour of its side. Each culture cuts the cloth in its own way, and
  whoever belongs to nobody has a torn one. A crown stands on that of a lord, and a star on that of every other champion.
  The banner of a selected squad has a white edge, and a click on a banner means its squad. Below it is one bar if the
  squad has lost health. Everybody in the squad under the mouse has a bar of their own. No banner hides another one:
  where squads stand close together, the poles of those behind are longer, and at the upper edge of the field they lean.
- Whatever is written above a squad stands on a dark plate, so that it can be read on any ground. Where it would lie on
  other words or on the banner of another squad, it moves up a few lines, or down at the upper edge.
- No words ever lie on others. In a crowd there is not room for all of them, so these come first: the squad under the
  mouse, who is dead or injured, the selected squads, the champions, and what was just done to somebody. Squads of one
  side that stand right beside each other share a word that says the same about them. Whatever finds no place after that
  is not written until there is room or the mouse rests on that squad. That somebody is dead or injured is always
  written, if need be in one small word and a little farther away. Only where the field is full of such words do some of
  them share one or wait. The damage of a critical hit stands beside all words, and moves aside when they get there.
- People who fight each other are drawn a little farther apart than they stand, mostly sideways, so that one does not
  hide the other. Nobody is drawn more than half a tile from where they are. That only shifts while they walk, so whoever
  stands still never slides, and no rule knows about it.
- Every squad has a card, those of the player at the left of the orders and the others at the right. The cards are as
  large as there is room, and many squads stand in two rows. Of a side with more than 16 squads as many are in sight,
  those who can still fight first, and the wheel or a bar shows the others. With large text, when there is no room
  beside the orders, they stand above them. A card shows how many are left, their health and mana, and for squads of the
  player a sign for what they have been told. Whoever is dead lies under a cross, whoever is only [injured](#the-fallen)
  has the word for it across the card, and whoever has left the field is pale. A click on a card selects, with Shift in
  addition to the others, a right-click on the card of an enemy attacks, and an aimed spell can be cast there. Two
  clicks move the view to the squad. The mouse on a card lights up the squad on the field, and the other way round.
- A right-click on the ground towards an enemy tells the selected squads to advance: they go there, fight whoever is
  closest on the way, and choose again all the time. Away from the enemy it tells them to walk, and then they fight
  nobody until they are there. It is towards an enemy if that point is closer to the enemy beside it than the squads are
  now. With Ctrl they always only walk. A small sign beside the mouse shows before the click what it will mean.
- What the selected squads have been told shows on the ground: a white line of dashes to where they walk, an orange row
  of arrowheads to where they advance, a red line to those whom they attack, a golden one to the target of a spell, and
  a grey one to the edge where they leave. The rings of those whom they go for are orange, red or golden. A shield
  stands right above the banner of a squad that holds its place, and no other banner is in its way. While the battle is
  paused, the orders of the other squads show too, only paler. While the captains lead, none do.
- Every order is answered where it was given: four wedges close in on that point or on the squad, and it can be heard.
  Rest the mouse on an enemy while squads are selected, and that whole squad lights up red. When nobody is selected, a
  right-click says so.
- What lights up is what the click means. While squads are selected, the mouse means the enemy whom a right-click attacks,
  also where one of your own stands in front of them. A left-click at the same spot selects your own squad. While nobody
  is selected, the mouse means the squad that a left-click selects.
- While the battle is paused, there is a frame around the field and a line at its top that says so. Another one says when
  the battle has stopped by itself.
- You command whole squads. Each figure moves, fights and dies on its own.
- Damage beyond a kill carries over to the next figure of the squad, but not from a charge or from a
  [large creature](#large-creatures), who hit everybody in their way by themselves.
- Archers without shots fight hand to hand.
- A squad without orders waits. It goes for enemies that come within 6 tiles, or that hurt it from farther away.
- A squad told to hold never leaves its place and fights only what is in reach. Only a charge, or a blow that throws
  its figures back, can move it.
- A move or an advance ends when every living figure has reached its place. Then the squad waits.
- On an advance squads go for enemies within 6 tiles, and archers also shoot at everybody in range. Spearmen stop for a
  charge. Where the ground is open, everybody walks beside the others of their squad all the way. Whoever only walks goes
  one behind the other and lines up at the end.
- Nobody runs past somebody who fights them. A squad that was told to attack somebody first fights whoever strikes at it
  on the way, and whoever stands within one and a half tiles of it while its target is still more than three tiles away.
  Then it goes on. Riders in the middle of a charge do not stop.
- Squads that are sent out together to advance or to attack stay together: they go as fast as the slowest of them who
  fights hand to hand, until an enemy is within 8 tiles. Spells do not count for that. Whoever goes alone or only walks
  goes as fast as they can.
- After 60 seconds without damage the battle ends undecided and the attacker withdraws. A line over the field warns the
  player for the last 20 of them, and the window after the battle says why nobody has won. It also ends undecided when
  both sides lose their last squad at the same moment.
- At speeds above 2x, the battle pauses once when the first blow falls.
- With weapons, no faith has a built-in advantage over another. Against spells, each of them has its own small
  [resistances](#resistance).

## Battlefields

**Decided**

- An army can be as large as its player can feed and pay.
- The player arranges the order in which the squads of an army stand, see [The world](world.md).

- The player always begins at the bottom of the field as they see it, whoever attacks whom. The field is a diamond, and
  their army stands in one of three ways: at the lowest corner, along the lower right side, or along the lower left side.
  The enemy stands opposite.
- Both armies begin close to each other, so that a battle begins soon.
- In the open, everybody fights, and the size of the field depends on the size of the armies.
- A battle at a temple, city, town, village or lair has a field of a set size, with a set number of **slots** for each
  side. One squad or one champion takes one slot. The smallest lairs, like caves, have 4, and nothing has fewer. A city
  has the most, about 30.
- When a slot is free because everybody in it has fallen, the next of the army comes in as a reinforcement, over the edge
  of the field on its own side. They come in the order in which the army is arranged.

**Provisional**

- Which of the three ways it is follows from where the armies stand on the map just before the battle. If the map shows
  one straight above the other, the player begins at the lowest corner. If the enemy is farther to the right, the player
  begins along the lower left side, and the enemy stands along the upper right one. If the enemy is farther to the left,
  it is the other way round.
- A battle from corner to corner has the same rules as one from side to side. The lines stand across the way to the enemy,
  and whoever retreats leaves over the edges that meet in their own corner. No rule knows who watches: only the picture
  is turned.
- From one first line to the other it is 16 tiles, however large the armies are. Up to six squads stand side by side, 4
  tiles apart. In a larger army the lines are longer and there are more of them, 3 tiles behind each other: about three
  times as many squads stand side by side as one behind the other.
- The larger army decides how large the field is, so that its lines have room for riders on both wings and behind them.
  For one squad it is 25 by 13 tiles, for eight 37 by 33, and for forty 49 by 53.
- A field has about one tile with a rock for every hundred tiles, never where somebody lines up, and never so that a part
  of the field is shut off.
- At a place, the field is as large as one in the open for as many squads as the place has slots, whoever comes.
- Both sides have the same number of slots, also those who defend a place. Where an army stands in a place, its squads
  come first, then the guards, and last the people who [defend their homes](settlements.md#home-defence). Whoever does
  not fit in comes in as a reinforcement like everybody else, over the edge on the side of the defenders. A capital with
  its people, some guards and an army inside can have more defenders than slots, and whoever attacks it has to beat all
  of them.
- Whoever has left the field alive frees their slot, too, but does not come back in the same battle.
- The next squad comes in 1.5 seconds after a slot is free. It comes over the own edge, as close to its fighting friends
  as possible, but at least 8 tiles away from every enemy and 3 from other friends. If enemies are everywhere, it comes
  in where they are farthest away.
- Without an order a new squad follows its closest friends who fight, or else the closest who are there, and takes on
  whoever is in the way. If nobody is there, it waits at the edge. If all others of the player are selected at that
  moment, it is selected too.
- A side has lost when it has nobody on the field and nobody waiting. Whoever tells everybody on the field to retreat
  gives the battle up, and nobody else comes in. That ends when one of them is told something else. If all others fall
  while one squad is on the way out, nobody has given up, and the next ones come in.
- Captains count those who wait when they judge whether a battle is lost. A wounded champion does not leave the field as
  the last one while others wait.
- When a battle is lost, those who never came in go with those who got away: attackers are still with their army, and an
  army that defended a place leaves with it if it has a way out, and is lost otherwise. Guards of the place and the
  people who defend their homes there are lost with it.
- What champions do for their whole army counts from the beginning, even while they wait.
- In the armies of computer players the strongest squads stand first. Creatures and guards keep the order in which they
  came. How strong an army is at a place, for whoever decides whether to go there, counts those who wait
  [for less](balance.md#where-only-some-fight-at-once).
- Slots of each place, `slots` in `content/base/places.json`:

  | Place | Slots |
  |---|---|
  | Dens, caves and other lairs of tier 1 | 4 |
  | Lairs of tier 2 | 6 |
  | Hamlets | 6 |
  | Lairs of tier 3 | 8 |
  | Villages | 10 |
  | Lairs of tier 4 | 12 |
  | Great Temples | 12 |
  | Smaller towns | 20 |
  | Capitals and cities | 30 |

**Open**

- Walls and gates to fight for in a siege.

## Who learns from a battle

**Decided**

- Only squads and champions who were on the field learn from a battle. It does not matter what they did there, and
  whether they killed anybody.
- Experience is shared among them. So a small army learns faster than a large one.
- But all of them together learn more, the more of them there were. A champion who beats somebody alone gets more than
  each of twelve squads would, and less than all twelve and the champion together.

**Provisional**

- All get the same share, except that a lord, factions of several races, and [races](factions.md#race) of a pack that
  learn more slowly do so at their own pace. What somebody misses because of that goes to nobody.
- Whoever is dead learns nothing, and their share is lost. Whoever was only [injured](#the-fallen) lives and learns like
  the others.
- Whoever has left the field alive was there, and learns too. They still count, so nobody learns faster by sending others
  away before the end.
- What the enemy has lost is counted in gold, with levels and wounds. Everybody gets a share as if two more squads had
  been there, whose shares nobody gets, and all shares are a third larger again. So six squads together learn exactly
  as much as the enemy has lost, fewer less, and more of them more. The two numbers, two and six, are `sharing` in
  `content/base/rules.json`:

  | Squads on the field | 1 | 2 | 4 | 6 | 8 | 10 | 13 | 30 |
  |---|---|---|---|---|---|---|---|---|
  | each of them learns, of what the enemy has lost | 44% | 33% | 22% | 17% | 13% | 11% | 9% | 4% |
  | all of them together | 44% | 67% | 89% | 100% | 107% | 111% | 116% | 125% |

- The window after a battle says how many shared the experience, how much each of them has learned, and which shares were
  lost. It names everybody who has learned another amount than most: a lord, champions, and the troops of a race that
  learns more slowly. The mouse on a card says how much this squad still needs for its next level.
- [How fast armies learn](balance.md#how-fast-armies-learn) is measured.

## The fallen

**Decided**

- Heroes who go down are dead, also when their side wins. A [temple](settlements.md#temples-bring-back-the-dead) can bring
  them back.
- After a victory there is a chance that whoever went down was only injured and survives. It is there for any unit. The
  designer:

  > I think it's an interesting idea that maybe there's a chance any unit that dies if you win only gets injured and can
  > survive. If this happens, there should be an indicator during battle. What stats play into their chance to survive?
  > I'm thinking mainly level.
- For heroes the chance begins at 25%, grows by 1% with every level and never gets above 75%.
- For other units it is a bit higher, because they gain levels more slowly.

**Provisional**

- On level 1 a champion has a chance of 25%, on level 5 of 29% and on level 10 of 34%. It is 75% from level 51 on.
- An ordinary squad begins at 30% and gains 2% with every level, up to 75% as well. It counts for a whole squad, when the
  last of its figures falls. Single soldiers of a squad that still stands come back with rest, as always.
- Nothing but the level counts. The numbers are `injuries` in `content/base/rules.json`. With 0 everywhere, whoever goes
  down is dead.
- It is decided in the moment when somebody goes down: they are dead, or they are injured. **Injured** means that they
  live if their side wins, and die if it does not. When nobody wins, they die too.
- The dice for it are their own. They come from the battle and the squad, so the same battle always has the same end, and
  loading a game changes nothing.
- An injured squad is out of the fight. Nobody attacks it, it is in nobody's way, and no spell brings it up again.
- Whoever survives has one figure left with one point of health. They stay with the army and heal like everybody else.
- The rule is the same for everybody: players, computers, guards, those who defend their homes, and the creatures of the
  wild. A lair that has beaten its attackers gets some of its creatures back like a village does its people. One rule for
  all is easier to understand than two, and what one sees on the field is always true.
- Whoever leaves the field alive lives.

**How the player sees it**

- When a squad goes down, a word over it says what has become of it: "Dead", or "Injured: lives if you win". Of an enemy
  it is "Injured: lives if they win". Over champions and whoever is injured the word stays until the end. Over a dead
  squad it goes away again, so that the field stays easy to read.
- The card of the squad says the same with its cross, or with the word "Injured" across it.
- When a champion goes down, the line at the top of the field says so for five seconds: "Your lord is dead." or "Your
  Captain is injured, and lives if you win."
- The explanation of every card says the chance and where it comes from, in battle and outside: "Survives a fall in a
  victory: 29% at level 5", or for a squad "Lives if all fall in a victory: 32% at level 2".
- The window after the battle begins with the heroes who are dead, also after a victory. Its title says it as well:
  "Victory, but your lord is dead". Below stands [what brings them back](settlements.md#temples-bring-back-the-dead), and
  then who went down and was only injured.
- Forecasts play whole battles with the same rule. "Your lord could die" means that they would be dead after at least one
  of them.
- [How often that happens](balance.md#the-fallen) is measured.

## Blows and shots

**Decided**

- Every attack goes through three steps:
  1. Accuracy decides if it lands.
  2. Whoever is attacked can parry or dodge it. That never helps more than 60% of the time.
  3. Armour takes away a part of the damage that still gets through, but never more than half. It helps nobody to avoid an
     attack.
- These shares do not add up, and there is no third one on top. With the best of both, 40% of the attacks get through
  and do half of their damage, so a fifth is left. Hardly anyone comes close to that, not even the best heroes.
- Ordinary troops only hurt with their weapons. Their faith adds no damage. A pack can have a race that is
  [an exception](factions.md#race), and the open set has none.
- Troops of human size all have the same reach.
- Defence is something else. Large creatures above all take less damage because of what they are. Offence goes through
  it: the damage that gets through armour is multiplied by 100 / (100 + the defence above the offence of the weapon). So
  offence as high as the defence, or higher, does full damage, and only the defence above it counts.
- Every unit has a chance of its own to land a critical hit, with blows and with shots. A critical hit does several times
  the damage. It is as plain as that: it does not matter how healthy the victim is, and nobody has to press anything.
  Everybody sees and hears it.

**Decided, not built yet**

- A longer reach, blows that hit several at once, and the force to throw somebody back belong to single attacks. So far
  every unit has only one. For [large creatures](#large-creatures) that one hits several.

**Provisional**, and how it works until then

- Damage = attack x 100 / (100 + armour) x 100 / (100 + defence above the offence), times 1.25 against a role the unit
  is strong against, times a roll between 80% and 120%. So each point of armour makes a figure last 1% longer, and 100
  points halve the damage. Armour counts up to 100, so that it never takes away more than half, also with spells,
  artifacts and skills.
- A critical hit does three times the damage, without the roll. `criticalDamage` in `content/base/rules.json` says so,
  and `criticalChance` of each unit how many of its hits that land are critical. Whose file says nothing has the usual
  chance, the `criticalChance` of the rules.

  | Critical hits | Who |
  |---|---|
  | 25% | rogue |
  | 15% | ranger, bandit, wolf, lion, wild hunter, valkyrie, Light Magic Rider, Elite Hunter |
  | 10% | captain, warlord, warrior, skirmisher, light cavalry, outlaw archer, goblin, wolf rider, ghost, demon, unicorn, boar, fire hound, Elite Axeman, Medium Magic Rider, Elite Archer |
  | 5% | light and heavy infantry, ordinary archers of all kinds, heavy cavalry, mage, and all other elite squads and creatures |
  | 2% | ogre, cave troll, giant, fire giant, marble guardian, walking tree, whose blows are heavy enough |

- Whoever lands many of them does less with each other hit, so that on average everybody hurts as much as with the few
  critical hits of 175% that all had before. So critical hits change how sure anybody can be, not who is stronger, see
  [Balance](balance.md#critical-hits). They can fell a soldier in one blow, but no champion with full health: the worst
  of them, a shot of a dwarven Elite Marksman, takes 65% of the health of a mage, and two thirds are the most.
- A critical hit throws nobody farther than the same blow without it, because force comes from the weight of who strikes.
  Charges, spears against a charge and spells are never critical. Before, they could be, so charges and spells do 3.75%
  more now, and on average as much as then.
- The damage in gold letters above the victim and a louder blow show a critical hit, a stand-in until its look is
  designed. The window of a unit says how often it lands one, and its card says "often critical" from 20% on.
- Blows land 90% of the time, for everyone so far. They do a ninth more damage than when they always landed, so that on
  average they hurt as much as before. How often a shot lands depends on the shooter, and it is the same at every
  distance. A blow or a shot that misses does nothing. `accuracy` of `melee` and of `ranged` of each unit says how often
  it lands. Charges, spears against a charge and spells always land.
- Champions and heroes parry or dodge 20% of the blows and shots that would land on them, the rogue 30% and the mage
  10%. Troops do not yet, and of all creatures only ghosts, through whom half of the blows and shots go. Charges and
  spells can be neither parried nor dodged. The most is `mostAvoidance` in `content/base/rules.json`, and `avoidance` of
  each unit says how much it has.
- Troops of human size reach 0.45 tiles, measured edge to edge. The spears of light infantry and of valkyries reach 0.7,
  and all of their blows do, because they have only one. Later only their spears against a charge will.
- Defence and offence are counted in points, from 0 to 100, like armour. So defence alone never takes away more than
  half of the damage either, and each point that a weapon does not go through makes a figure last 1% longer against it.
  `defence` of each unit and `offence` of its `melee` and `ranged` hold them. Nobody has any who is not said to.
- The large creatures have defence by their size and toughness: the unicorn, swift rather than tough, and the demon 20,
  the ogre and the fire giant 30, the cave troll and the giant 40, and the marble guardian and the walking tree, the
  heaviest of them, 50. Lions, boars and wolves are not large enough, and troops, riders, champions, heroes and all
  other creatures have none. Against weapons without offence the guardian takes two thirds of the damage that gets
  through its armour, and the unicorn five sixths.
- Heavy infantry and heavy cavalry, whose weapons are made to break tough hides, have 30 offence, and so do valkyries,
  sun riders and living armour, who are armed like them, elite infantry and elite riders, and the large creatures, whose
  blows are heavy enough for it.
  So against them only 10 points of the defence of the troll and the giant count and 20 of the guardian and the tree,
  and nothing of the others. An Elite Hunter has 20 hand to hand. The shots of an Elite Marksman have 60, more than
  anybody has defence, and they are the only ones with any.
- Riders charge, and spearmen meet a charge, with the offence of their blows. Spells ignore defence, as they ignore
  armour. Against them resistance counts instead.

**Open**

- If armour is still counted in points. For now it is, and 100 is the most that helps. Living armour has 90 and nobody
  else more than 60, but spells, artifacts and skills can get there.
- If champions and heroes should go through defence. For now nobody does but those named above.
- If defence counts towards the toughness that slows a charge down. For now that is health and armour alone.
- If shots and charges can be dodged too. For now shots can and charges cannot.
- Who parries and dodges how well. Only champions, heroes and ghosts do for now.
- Small improvements that a single squad buys or finds and keeps are an idea for later.

### Force and poise

All numbers here are examples to test. None of them is fixed yet, and neither is the way to roll.

**Decided**

- Damage, force and interruptions are worked out apart from each other. A blow can hurt without making anyone react, and
  a weak blow from somebody massive can throw a smaller figure through the air. The rules about damage and about
  avoiding a blow stay as they are.
- The force of a blow comes above all from the mass of the attacker, then from the weapon, the attack itself and, when
  it matters, momentum. A war hammer staggers more than a dagger that does as much damage per second. Without a weapon
  the mass is still there: the bare fist of a giant is terrible all the same.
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

**Decided, not built yet**

- A light stagger shows in a part of the body. So far the whole figure leans back for a moment.

**Provisional**. The numbers are in `poise` in `content/base/rules.json`, and in `mass`, `melee.force` and
`ranged.force` of the units.

- Mass is the weight of one figure with all that it carries, in kilograms, and with its mount for riders. Figures of
  human size weigh 75 to 100, goblins 40, wolves 50, lions 190, ogres 300, cave trolls and unicorns 450 and the marble
  guardian 900. Riders weigh 300 on wolves and 480 to 700 on horses. Of the other creatures ghosts weigh 20, skeletons
  45, fire hounds 70, demons 180, water spirits 200, boars 240, fire giants 450, water horses 480, giants 700 and
  walking trees 1,200.
- Poise is 60% mass, 25% full health and 15% [defence](#blows-and-shots), measured against an ordinary human of 80 kg
  with 1,500 health and no defence. Such a human has a poise of 80: 48 from mass, 20 from health and 12 from defence.
  Three times as much health gives half as much again, and no amount of it twice as much. Defence counts the same way,
  with 100 + defence against the 100 of the human, as it multiplies what a figure can take: 50 points give 14.4 instead
  of 12, and 100 points 16. So whoever has no defence keeps the poise that everyone had before, levels add a little
  poise, and an ogre has almost three times as much as a human.
- A blow carries 45% of the mass of the attacker, a shot 20%, and a charge 70% at full momentum and less with less. Some
  units differ. A blow from the saddle carries the rider and not the mount, 8% to 15% of the two together, and riders
  put 3% to 5% into a shot. Water spirits put 75% of their mass into a blow, giants and the warlord 60%, ogres 50%, cave
  trolls 40%, demons 35%, lions, boars, fire giants and the rogue 30%, walking trees 25%, the marble guardian 15%, the
  unicorn 12% and water horses 10%.
- Three dice of six change the force by up to a fifth, up or down. Nobody rolls when the dice could not change what
  happens.
- Force as a share of poise:

  | Force | What happens |
  |---|---|
  | below 50% | nothing |
  | 50% to 85% | a light stagger |
  | 85% to 125% | a heavy stagger |
  | 125% to 175% | thrown back |
  | 175% to 250% | knocked down |
  | above 250% | thrown through the air |

- A heavy stagger or a parry that can be seen interrupts for half a second, a throw back for 0.8 seconds. Whoever falls
  or flies lies on the ground for 1.5 seconds and cannot fall again for another 4. A hit that would throw them down in
  that time throws them back. A flight throws a figure 0.6 tiles at its lower limit, and at most twice as far.
- An interrupted attack waits: it neither starts over nor gets done in the meantime. A heavy stagger only holds up a
  spell, a fall makes the caster begin again.
- An attack was narrowly avoided when the roll came within 5% of letting it land. It is dangerous when it would
  interrupt the defender with an average roll.
- After an interruption a figure resists ordinary ones for another 1.5 seconds. After three of them it resists them
  until it has attacked. A charge, and a hit that would throw it through the air, are not ordinary.
- `worstStagger` of a unit says what is the worst that can happen to it. Demons fear nothing and at worst stagger
  lightly, so nothing interrupts them, and there is nothing of a ghost that could be pushed. Nobody else is immune to
  anything yet.
- With these numbers equals stagger each other lightly once in twenty blows, and troops of human size never interrupt
  each other. Ogres, cave trolls and water spirits throw back or knock down figures of human size, and the warlord and
  lions stagger goblins heavily.

**Open**

- All shares, limits and chances, the roll, how long the protection lasts, and how often interruptions may come.
- The mass of every unit.
- If a heavy stagger stops a spell, as a fall does. For now it only holds it up.

### Bodies and weight

**Provisional**. The numbers are in `Battle.Bodies.cs`. `covenant crowds` measures what they do.

- Whoever comes has to stand elsewhere. Walking into somebody who stands and fights does not move them, however many
  press on from behind. Before, every body pushed every other one the same way, and a crowd carried a lone warrior
  across the field.
- Mass decides between two who are not about as heavy: whoever weighs half as much again as the other does not move for
  them, and the lighter one makes all of the room. So an ogre shoulders a man aside, a man a goblin, and no man moves an
  ogre.
- Friends who stand and fight make a little room for those who come, and whoever comes makes more of it. Whoever wants to
  join a fight and finds no room does not press into them, but walks around them, or waits behind them until there is
  room. Nobody pushes a friend into an enemy, so a crowd cannot push the enemy through its own front rank.
- Nobody who fights is pushed out of reach of their enemy, so nobody runs back and forth between two blows.
- Whoever is swarmed gives ground, but by steps. With three enemies in reach for everybody of their own side there,
  themselves included, they step back every two seconds, 0.3 tiles for a man, with the face to the enemy, and strike on.
  Nobody does that for enemies who are much lighter, or when told to hold, and nobody can who is surrounded or has
  somebody behind them. Three or four squads take up to about a tile from a lone warrior in ten seconds.
- Bodies only slow whoever was sent somewhere and never stop them. So squads never jam, friends pass each other,
  everybody arrives, and whoever is surrounded can still retreat.
- Charges and whatever [force](#force-and-poise) does to somebody stay as they are: riders ride people down, and giants
  throw them and [crash through them](#large-creatures). Riders who wait behind friends gather no momentum, so they do
  not begin a charge on the spot.

### Large creatures

**Decided**

- One swing hits everybody of the enemy within an arc in front of the creature and within its reach: the one that it
  aims at in full, and the others for a part of it. Each of them has a roll and a force of their own, so small ones fly
  and heavy ones stagger. They are thrown away from the creature, and not all in one direction or onto one heap. Friends
  are not hit.
- When several lighter enemies hem it in, it gathers itself and crashes through them as cavalry does: a short run to
  where it hits the most and comes free, or towards the enemy that it is after. Whoever stands in the way and is light
  enough is knocked aside or down and hurt. Then it turns and fights on.
- It does not do that all the time, and everybody can see it coming. What stops cavalry stops it, too: spears set
  against a charge, and bodies as heavy as its own.
- It does not leave a squad that was told to hold its place. With an order to go somewhere it breaks out that way.
- It takes many units to bring one down, and it is good against smaller, weaker units. But its blows are heavy and not
  floaty, and nobody lies on the ground for good.

**Provisional**. `covenant giants` measures what all of this does, see [Balance](balance.md#large-creatures).

- The numbers are `sweep` in `melee`, and `crash`, of the units. A club sweeps widest, and a guardian of stone hits fewer,
  but harder. What the others get is a share of the damage and of the force:

  | | Arc | One swing hits at most | The others get | A run hurts by | Length of a run | Pause | Enemies who hem it in |
  |---|---|---|---|---|---|---|---|
  | Giants | 200° | 6 | 50% | 400 | 3.5 tiles | 15 s | 4 |
  | Fire giants | 130° | 4 | 50% | 300 | 3 tiles | 16 s | 4 |
  | Cave trolls | 140° | 4 | 50% | 300 | 3 tiles | 16 s | 4 |
  | Ogres | 130° | 4 | 50% | 300 | 3 tiles | 15 s | 4 |
  | Marble guardians | 90° | 3 | 80% | 300 | 2.5 tiles | 18 s | 4 |
  | Walking trees | 180° | 5 | 50% | 300 | 2 tiles | 20 s | 5 |

- Swings and runs belong to creatures of 300 kg and more who go on foot. Riders, and beasts who charge, keep their
  charge.
- Whoever swings reaches as far as the longest spear, 0.7 tiles. Otherwise spearmen could kill one that holds its place
  from where it cannot hit them.
- The arc is as wide on both sides of the one that the creature aims at. Whoever is closest is hit first, until the most
  that one swing can hit are.
- Nothing is left of a blow for somebody who was not hit, however much more it does than was needed. So troops who stand
  far apart lose one with a swing, and those who press together several.
- Whoever a swing or a run kills flies as far as somebody who lives would, and is in nobody's way.
- It has had enough after a second and a half in which so many enemies who weigh less than two thirds of it can strike
  at it. Then it leans forward for a moment, strikes nobody and stays where it is. Whatever throws it back in that
  moment stops it.
- It looks in 16 directions. Everybody in the way counts two, and everybody who stands around the place where the run
  would end one less. Of two that are as good it takes the one towards the enemy that it is after. It never runs for
  fewer than two enemies, into a rock, over the edge of the field, over its own friends, or where somebody stands who
  is not much lighter.
- It hits everybody whom it touches on the way once, with the damage in the table and the force of a full charge. They
  go to the sides, and everybody takes some of the way that is left, as from the
  [momentum of riders](#charges). However the run ends, it cannot do it again for the pause in the table.
- With an order to walk somewhere or to retreat, from the player or from a captain, it does not wait until it has had
  enough, and one enemy in the way is enough. It goes there, or a little to one side of it, or not at all. It does not
  run past the place, and for less than half a run it walks. An advance is different: on it, as always, it fights
  whoever is near.
- It strikes as soon as it is through, so a crash costs it one blow at the most.

### Blows in turn

Everybody in the open set has one blow. A creature of a [content
pack](../procedures/make-a-pack.md#a-creature-with-a-breath) can have several.

**Decided**

- The swipe of a dragon can throw farther than its bite, which hurts more.

**Provisional**

- There are two to six of them. They come in turn, always in the same order, and one that misses counts as well. All of
  them take as long as `intervalMs` says.
- Each has its share of the damage of the unit, a force of its own, and sweeps or hits one. The shares are the whole on
  average, so the damage on the card is right, and so is the price.
- Captains and prices only count those that sweep as swings.

### The breath of a creature

Nobody in the open set has one, but a creature of a [content pack](../procedures/make-a-pack.md#a-creature-with-a-breath)
can, like a toad of a marsh that breathes hot steam.

**Decided**: it hurts friends as well.

**Provisional**. The numbers are the nine fields of `breath` of the unit. `covenant giants` tries them, see
[Balance](balance.md#a-breath).

- It decides by itself when to breathe, as large creatures do about their swings and runs. When its pause is over, it
  looks in five directions: towards the one that it is after, or else the closest enemy, and 22.5 and 45 degrees to both
  sides of that.
- It needs three enemies in the way, or as many as `enemies` says, or everybody whom it can see on the field if they are
  fewer. A friend counts against two enemies, and it never begins with a champion of its own side in the way. Of two
  directions that are as good it takes the one that is closer to the middle.
- First it draws breath, which everybody can see. It stands still, strikes nobody and does not turn any more. Whoever
  leaves the strip in that time is not hurt.
- Then everybody whom the breath touches is hurt once: at once, or in the moment in which they step into it. The strip
  begins at its body and is as wide at the end as at the beginning. Nobody is hurt behind a rock.
- Friends are hurt as much as enemies. Nobody warns them, so they can still run into it, but they do not turn against
  the creature for it.
- It cannot miss, be avoided or be critical. Armour and defence do not help. [Resistance](#resistance) to its element and
  a [ward](#abilities) do, as against a spell. The usual roll stays, and it grows with the level of the creature. What is
  left of it after a kill hurts nobody else, and enchanted weapons add nothing to it.
- It comes out over a long strip in front of the creature, and it takes longer than a blow. It pushes nobody and
  interrupts nobody. Whoever hides in the strip is hurt and seen, but the creature did not count them.
- Whoever goes down from it is dead or [injured](#the-fallen) in that moment, like from everything else. A mount falls
  together with a rider whom it kills.
- A heavy stagger or worse ends it. After every breath, also one that was stopped, comes the pause.
- An order to walk or to retreat ends it as well, and nobody breathes on the way. Everybody else does, also whoever holds
  a place. All other orders wait until it is over.
- Nobody breathes and crashes through a crowd at the same time. Whatever has begun first goes on. When the breath is over,
  the next blow comes no sooner than it would have come without it.

**What one sees and reads** is plain and provisional as well, until somebody designs it:

- A creature that draws breath looks where it will breathe, and does not turn any more. Small signs of the element gather
  at its mouth, and the words above it say what will come in a moment.
- Then it burns, like after a spell of that element, on the ground of the strip and only there. It is seen for just as
  long as it hurts, and not behind a rock. If something stops the creature, it is gone at once.
- When it is over, a text above those of whom it has hurt the most says how many have fallen and how many are hurt, and
  how many of them were on the side of the creature.
- The card names the breath before anything else, and its explanation says how to avoid it: to spread out, to step
  aside while it draws breath, or to stay behind rocks. It also says that a very heavy blow stops it and that a ward and
  resistance help. With large text, the explanation leaves out how such a creature swings, breaks out and strikes in
  turn, because all of it has to fit the screen.

**Open**: if a breath hurts friends in full, as it does now, or less. If the player says when a creature breathes. If a
mount can outlive a rider who died of a breath. If a sign on the ground shows where it will burn while the creature still
draws breath.

### Shots of an element, and shots that burst

Nobody in the open set throws any. A [content pack](../procedures/make-a-pack.md#somebody-who-throws-at-crowds) can have
somebody who does, like an ogre of a marsh who throws a few pots of hot water and then fights with his club.

**Provisional**

- Against a shot of an element only [resistance](#resistance) helps, as against a spell. Armour, defence and an
  advantage over a role do not count. In everything else it is a shot: it can miss, the victim can avoid it, it can be
  critical, and skills, artifacts and spells that help shots help it. Enchanted [bows and
  arrows](equipment.md#enchanting) add their share for whoever has any.
- A shot that bursts hits the one whom it was meant for like any other shot. Then everybody of the enemy around the place
  where it comes down gets a part of the damage and of the force. They cannot avoid that and it is never critical, but a
  rock between them and the place protects them. They are thrown away from the place, and not from the thrower.
- Whoever avoids the shot itself gets nothing of it, and those around them still do.
- One that misses comes down 1.5 tiles beside the one whom it was meant for, on any side, and bursts there.
- If the one whom it was meant for falls or leaves the field while it flies, it bursts where they were last. It bursts all
  the same if whoever has thrown it is gone.
- Nothing of it is left for anybody else after a kill, because it has hit those around already.
- Whoever throws such shots throws them where most enemies stand together, and at somebody alone only if there is nobody
  else. Told to attack a squad, it throws only at that one, but still where most enemies stand. Of two crowds that are as
  large it stays with the one that it threw at before.
- It neither aims at somebody who [hides](#abilities) nor counts them, and captains do not either. But such a shot hits
  whoever hides around the place, and then everybody sees them.
- A [ward](#abilities) spares its share of all of it, also for those around the place. Stand Together helps against
  steel, and not against an element. Nobody who stands together is thrown by it.
- Whoever goes down from it, also beside the one whom it was meant for, is dead or [injured](#the-fallen) in that moment.
- For the rest it is [as with all shots](#shooting-or-hand-to-hand): it stands while it throws, strikes at whoever has
  come into reach, and goes in when it has none left.

**Open**: if such a shot hurts friends around the place. It does not now, like the swing of a large creature and every
spell. And if [better bows and arrows](equipment.md#workshops) help shots of an element. They do not now.

## Charges

**Provisional**. The numbers are in `content/base/rules.json` and in the units.

- Momentum grows with every step of a straight run. A full charge takes 4 to 5 tiles. A turn keeps only the part that
  points in the new direction: a wide curve costs little, turning back costs everything, and so does stopping.
- Riders get faster with momentum, up to half again as fast.
- With at least 30% of a full charge, riders do not stop for a fight. Everyone they touch takes their impact once, less
  when there is less momentum left. A victim as tough as the rider uses up 40% of a full charge, a tougher one more.
  Toughness is health and armour together.
- What a collision does to the victim follows from [force and poise](#force-and-poise). It carries 70% of the mass of
  rider and mount at full momentum, less with less. Light riders at full speed throw a human through the air, at half
  of it they still knock one down, and an ogre they only throw back. A charge interrupts even whoever resists
  interruptions for the moment.
- Below 30%, or when nobody new is ahead, the charge is over and riders fight from the saddle.
- A spearman who has stood still for half a second, and is not fighting anyone, stops a rider at the length of the
  spear. The rider takes up to ten times a normal blow, and the spear never misses. The spearman is then busy with this
  rider, so every spear stops only one.
- Spearmen without orders, or led by the computer, stand still while riders charge at them.
- An order to move also rides through enemies on the way.
- Mounted archers shoot as long as they can. They charge only when they have no shots left, or when they are told to
  fight hand to hand.

**Open**: if infantry with spears can brace against a charge. The designer has not decided that, and it works as above
until they do.

## Shooting or hand to hand

**Decided**: shooters and skirmishers have only so many shots, and can be told to shoot or to fight hand to hand.

**Built**: the order, for the player, called Swap Weapons. Its square button in the row of actions right above the
orders, and the key F, give it to the selected squads that still have shots. The computer does not give it yet, so
automatic battles, and the prices that they measure, stay as they were.

**Provisional**

- It is a standing order of the squad, not a part of each order. Whoever is told to fight hand to hand does so until it
  is told to shoot again, whatever else it is told in the meantime: to wait, hold, walk, advance or attack.
- Whoever fights hand to hand keeps its shots and fights with its blows, like a squad that has none left: it closes in
  on the squad that it attacks, goes for enemies within 6 tiles or for those who shoot at it while it waits, and hits
  only what comes into reach while it holds. While it only walks, it fights nobody, as always.
- Told to shoot again, it shoots for as long as it has shots. Archers without shots fight hand to hand whatever they
  were told.
- Only a squad that still has shots can be given the order. The button only shows when one of the selected squads has
  shots, and its picture shows what they do: shoot, fight hand to hand, or some of each. When some do each, the order
  tells all of them to fight hand to hand.
- Mounted archers told to fight hand to hand charge like other riders, and keep their shots.
- When the computer takes over the squads of a player, it leaves the order as it is. It does not lead mounted archers
  who fight hand to hand away to shoot.

## Spells

**Decided**

- Every spell belongs to one of the eight [elements](factions.md#faith), whether it hurts or weakens. For now it is an
  element of every faith that knows it.

**Provisional**. The numbers are in `content/base/spells.json`, and [Factions](factions.md#spells) says who knows what.

- [Mages cast](#abilities). They need mana, and [their town](settlements.md#who-learns-in-a-library) has to have taught
  them the spell. Two mages in one army can know different spells, and the spells on show are those of the one who is
  selected.
- The player casts with a selected champion. Its spells are square buttons in the row of actions above the orders, and
  the keys 1 to 9 choose them in the same order.
- Champions also cast alone, and choose [as the captains do](#how-the-computer-leads-squads). What the player tells them
  comes first: while they walk, retreat or cast a spell of the player, they choose none. Without an order, and on an
  advance, they go up to 3 tiles closer for a spell. Whoever holds a place or attacks somebody only casts on those in
  reach. Afterwards they go on with what they were told.
- The switch Act Alone beside the spells, and the key C, turn that off and on for the selected champions, for their
  spells and for their [abilities](#abilities). It shines while it is on, and says On or Off. Captains respect it too
  when they take over, if the player chose it in this battle. The next battle begins with what the player chose last,
  and the first one with On. Captains who take over then use everything all the same, because that is what they [counted
  on](#what-captains-expect) before the battle.
- While a spell is aimed, a ring shows how far it reaches from where the caster stands, and the rings of exactly those
  squads light up that it would reach. If the target is too far away, a line shows the way that the caster has to go
  first.
- Every spell looks like its element, and has the colour of it. What hurts strikes everybody whom it reaches: light falls
  from the sky for Order, wild lightning leaps from one to the next for Chaos, thorns grow for Life, smoke rises for
  Death, and flames, rocks, ice and a thunderstorm come for Fire, Earth, Water and Air. Small signs of the element rise
  from those whom a spell helps, and sink onto those whom it weakens. Healing shows crosses. **Provisional**, like
  everything that is drawn.
- The button of a spell shows the sign of its element on gold if it helps, and on violet if it hurts or weakens. The key
  stands beside the sign and the name below it, so that nothing lies across the letters.
- For two seconds a line above the target says what a spell has done, like "Smite: 1 fallen, 2 hurt". What others do to
  them at the same moment does not count.
- A spell is an order to one squad: walk until the target is in range, stand still for a while, and it is done. Only then
  does it cost its mana. A new order ends the attempt, and whoever is knocked down starts again. Afterwards the squad goes
  on with what it was told before the spell.
- Spells hurt, heal, or change speed, damage and armour for a while. Some of them reach everyone around their target, but
  never the other side.
- What damage from a spell does beyond a kill carries over to the next figure. A spell cannot miss. A waiting squad goes
  for a caster who hurts it.
- Armour and [defence](#blows-and-shots) help only against weapons. Against spells, [resistance](#resistance) does.
- Healing helps the living, the worst wounds first. Nobody comes back to life.
- The same spell again only makes a change last longer. Different ones add up, but a fifth of the speed and the damage is
  always left, and armour stays between -50 and 100.
- [Artifacts](world.md#artifacts), the [skills](world.md#heroes) of champions, [cultures](factions.md#culture),
  [races](factions.md#race) and [better weapons and armour](equipment.md#workshops) can change the same numbers for a
  whole battle, and also the time between two attacks, how far a shot goes, how often it hits and how many somebody
  brings. All of it adds up with spells and [abilities](#abilities), each of them once: infantry whose weapons do 45%
  more damage does 185% of the usual damage beside a warrior who leads from the front.
- Damage, healing and mana grow with the level of the caster like health does. The mages' tower and the two larger
  libraries each give 60 mana to the casters who come from their town, on top of the 180 that a mage has, about enough for
  one more spell.
- Mana returns at the start of every turn. Whoever fights twice before that has to make do with the rest.
- A spell costs as much mana as one cast of it is worth in gold, see [Balance](balance.md#spells). So none of them is
  better than the others, and the situation decides.

### Resistance

**Decided**

- Each element of a faith gives its people 10% against itself and takes 10% away against its opposite. A pure faith has
  20% against its element and 20% less against the opposite. Opposites in one faith cancel each other out.
- Whoever ends up below zero is hurt more than others.
- The sum ends at 80%.

**Decided.** Faith and [enchanted armour](equipment.md#enchanting) are what gives any of it now, and the armour gives
it against magic. In a pack a race can resist single elements by nature, one or several. In the open set none does, and
nobody is immune.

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
  what helps the own side are never resisted. All the damage of a shot of
  [an element](#shots-of-an-element-and-shots-that-burst) counts like that of a spell, and so does that of
  [a breath](#the-breath-of-a-creature).
- Everyone resists what the faction that they fight for resists, whoever they are: also creatures that joined. Wild
  creatures resist nothing. For recruits of another people, such as those of a captured town, that is decided: they take
  the faith of the faction that they serve, see [Equipment](equipment.md).
- So Order and Chaos, which are opposites, each hurt the other's squads a fifth more with their spells.
- What a [race](factions.md#race) of a pack resists by nature comes on top of its faith, also for those who serve
  nobody. Only the sum of everything ends at 80%.
- [Enchanted weapons, bows and arrows](equipment.md#enchanting) also do damage of an element, and so does whoever
  carries the elements of their faith by nature, like a [race](factions.md#race) of a pack. Resistance takes its share
  of that part of a blow, a throw or a shot. The rest of it is steel, against which only armour helps.

**Open**

- If somebody who resists half of a spell that weakens them has half the time of it, or half the chance to avoid it.
- Whose elements count for creatures and for mercenaries: their own, or those of the faction that they fight for.
- Which spells people with two different elements in their faith know. For now three of each element, see
  [Factions](factions.md#spells).

## Abilities

**Decided**

- Warriors and rogues cast no spells. They have abilities instead. Those of a warrior are about their own strength, and
  about leadership and tactics that help the army. A rogue can offer some of that too, but is above all good at hiding,
  stealing and sabotage. Mages have magical abilities that can help troops, but help mainly with spells.

**Provisional**: which abilities there are, what they are called, and all numbers. They are in
`content/base/abilities.json`. This page tells about those for battle. On the map, rogues lead an army
[quietly](world.md#what-you-know) and [steal and damage](world.md#deeds-of-rogues) at places of others, and mages
[tend the wounded](world.md) with the mana that they have left.

- A captain and a warlord are warriors.
- A champion who has taken a [path](settlements.md#paths) can have abilities of another class as well, or do more with
  their own. In battle those work like everybody else's.
- What a champion does when told to is there once in every battle. It has a button in the row of actions above the
  orders, and the keys 1 to 9 count through the abilities and then through the spells. It costs nothing, works at once,
  and changes no order. Other abilities work by themselves.

  | Ability | Whose | When | What it does |
  |---|---|---|---|
  | Heavy Blows | warriors | once, for 12 s | Every blow does twice the damage, hits up to 3 enemies in front, all but the first for 60% of it, and has twice the force |
  | Stand Together | warriors | once, for 15 s | The champion and all own squads within 8 tiles have 40 more armour and are half as fast, and nothing throws them back or knocks them down |
  | Leads From the Front | warriors | by itself | While they fight hand to hand, and 3 s longer, all other own squads within 4 tiles do 40% more damage, with blows and with shots |
  | Hide | rogues | once, for up to 12 s | No enemy sees them, and the blows out of hiding are critical |
  | Ward | mages | by itself | They and all own squads within 5 tiles take 30% less damage from shots, spells and the breath of creatures |

- Two champions with the same ability do not add up. The second one only makes it last longer. If one of them does more
  with it, that counts.
- Stand Together belongs to those who are there when it is called, wherever they go afterwards. It ends for whoever
  retreats, because they would be too slow to get away.
- What the first blow of Heavy Blows does beyond a kill goes on to the next enemy as always. What it does to the others
  beyond a kill is lost.
- Whoever has fallen or left the field helps nobody any more. Whoever only retreats still does.
  [An injured](#the-fallen) champion counts like a dead one. Only what they have called for goes on until its time is up.
- Nobody uses an ability while they lie on the ground, fly or reel.

Hiding:

- A rogue can hide while no enemy whom they see is within 3 tiles, and once nobody has hurt them for 2 s.
- Nobody can attack, shoot at or cast on somebody who hides. Whoever was after them does something else. The captains
  know no more than a player does.
- On the field, an enemy who hides is gone, with their banner. A line above the field says that somebody has hidden, and
  their card says so as long as it lasts. The player still sees who of their own side hides, and reads above them for how
  long.
- They do not shoot or cast then, and whoever is casting when they hide breaks it off. They strike only at the squad
  that they were told to attack. With any other order they walk past everybody without a blow. So captains let no mage
  hide who still has mana for a spell.
- Their body is still there. Whatever hits them all the same, like a spell on somebody beside them, a shot that bursts
  there or an arrow that is already on its way, ends it.
- So does their own first blow. This one and all others in the next 5 s are [critical](#blows-and-shots), and until then
  they do not shoot.
- All of these blows together never fell a champion of the same level who was in full health. A test sees to that.
- Whoever goes down while they hide is seen again, and with them what has become of them.
- When the last one of a side hides, the battle goes on.

What the screen shows:

- While the mouse rests on the button of an ability that helps others, a ring shows how far it reaches, and those whom it
  would help now light up. The explanation counts them.
- Above a champion a line says for two seconds what they have done, and above everybody whom it helps stands its name as
  long as it lasts. In a crowd, squads beside each other share that name.
- The card of a squad says what helps it now because somebody is near.
- All of that, and the name on the button, only stands in for pictures and signs that the designer makes.

**Open**

- What an ability looks like, for whoever uses it and for those around.
- Everybody in a battle is seen by both sides, but for a rogue who hides. If others should be able to hide, or if a side
  should see only what is close to its own people.
- If a rogue who hides could do more than walk and strike.
- Schools of the guilds that teach better abilities.

## What captains expect

**Provisional**. The swords on the world map, the plates there and the window before a battle say how it should end.

- The captains play the battle ahead, nine times, with captains on both sides, and say what came of it. So they count
  everything that counts in a battle: who beats whom, wounds, levels, spells, artifacts, skills, peoples and what
  squads carry. With more than 60 squads on both sides together they play it five times, and with more than 120 three
  times, because such a battle takes a computer longer. Everything below then holds for five or three instead of nine.
- They know what the player knows, and no more. Guards are those that the player saw last, even if they have
  [grown stronger](world.md#lairs-and-roaming-creatures) since, and spells that a rival has learned somewhere out of
  sight are missing. Their battlefields and dice are not those of the real battle, so nobody can find out beforehand how
  that one goes.
- If a side wins all nine battles, they expect a victory. If it wins seven or eight, they expect one "probably", and the
  same goes for defeats. Everything between that can go either way.
- Behind it stands what the end that came most often costs. No battle costs the same as the last one, so of a victory
  they say what can go wrong too: "some losses, with bad luck a whole squad", or "1 to 3 of 5 squads lost". That is the
  worst of the nine. Of a defeat they say how many get away. If the lord of the player [died](#the-fallen) in any of the
  nine, they say that they could die, and in most of them, that they would.
- One sword is a victory that leaves at least 70% of the strength of the army, even in the worst of the nine. Two swords
  are one that can cost more, or nothing certain, three a defeat. Swords and words come from the same nine battles, so
  they always agree.
- If at least a quarter of the strength of the enemy hardly ever gets hit, like ghosts, the window before a battle and
  the panel of the place say so in one line, and that spells do not miss.
- The captains think in the background, and first about what the mouse points at. They remember what they have found out
  until somebody is hurt, comes or goes. If the same two sides are still there, the old swords stay until then.
- They do not know how the player leads. Whoever leads well does better than they say. [How far simple orders
  get](balance.md#leading-by-hand) is measured.
- [How often they are right](balance.md#how-often-captains-are-right) is measured.

## When captains give up

**Provisional**. What becomes of whoever leaves the field is a rule of [the world](world.md), and an order like any other
one of the player. Captains give this order too, in automatic battles and against the player.

- They give up a battle that is as good as lost: once everybody who still fights for them is worth less than half of what
  the enemy has left. From there hardly anybody ever wins, one side in a hundred, but about a third of an army is still
  alive.
- Champions stand in front, and everybody goes for them. A champion who has lost half of their health leaves as soon as
  the side is worth less than three quarters of the enemy.
- Nobody leaves before the battle has cost their side a third of its strength. An army that is far too weak would
  otherwise run away turn after turn without a blow, and nobody could ever catch it.
- They only order it for squads that really get away. Guards, creatures, and an army that has fled before in the same turn
  or has no free tile beside it fight to the end, because whoever leaves would be lost all the same.
- While the player leads their own side, nobody orders a retreat for them. They have a button for it.
- A line over the field says when a side gives up, because one who only sees backs would not know why.
- [What it changes](balance.md#what-a-retreat-saves) is measured, in battles and in whole campaigns.

**Open**

- If a beaten army should lose nearly everybody. As it is now, a retreat saves about a quarter of an army that has lost an
  even battle, and half of its champions.

## How the computer leads squads

**Provisional**. It plays its own side, and both sides of an automatic battle.

- At the start archers stand behind everyone else. In each line the slowest squads take the middle and the fastest the
  wings. The same goes for the squads of a player.
- Each squad goes for whoever does the most harm and is the soonest gone, with the way to them. So a hurt squad comes
  before a fresh one, a weak and dangerous one before a tough one, and a close one before a far one. Somebody who has
  others beside them counts less than somebody alone.
- Nobody runs after somebody whom they cannot catch: whoever is more than a quarter faster, unless that one comes
  straight at them, stands, stands in a fight, or has nowhere to go. Riders who only ride around before an army neither
  stop its line nor break it, not even when somebody strikes at them as they pass. Archers shoot at them, and riders of
  its own drive them away. Whoever can catch nobody goes for shooters all the same, because those cannot shoot while
  they ride away, and otherwise waits.
- **Riders go around the wings at the archers** behind a wall, half of them on each side, and stay 5 tiles away from
  everybody on the way. That is for riders who fight hand to hand, and only when it
  [pays](balance.md#when-the-ride-around-pays): nobody among the enemies who fights hand to hand can catch them, at
  least a quarter of the enemies are archers, who stand behind others, at least a quarter do not shoot, and at most
  three fifths of the own side ride like that, so that the others keep the wall busy. Champions do not count for that. A
  side that is one and a half times as strong as the enemy, with its champions, wins anyway and stays together, because
  it loses less like that. Meanwhile archers count four times as much for mounted archers of the side. Who came to the
  battle decides all of this, and not who is left, so a captain who takes over in the middle goes on with it.
- **The other side answers.** Once enemy riders for whom this pays are 2 tiles ahead of all their friends, squads who
  fight hand to hand go back to the archers, the closest first and from up to 12 tiles away, until they are worth as much
  as the riders. The same happens for archers at whom riders strike. Whoever can catch nobody waits beside the archers
  instead of running after shooters. So the riders of the enemy may come around your wings in any battle, and archers
  whom nobody stands beside are lost then.
- Archers cannot shoot while they walk. So they take somebody whom they already reach, even when somebody farther away
  would be better, and if they reach nobody, nearly always the closest. Everybody else walks farther for a better one.
- Several squads go for the same enemy together, but not everybody after the same one. Nobody sets out for an enemy who
  will have fallen before they arrive, as long as there is anybody else.
- Fast squads ride around whoever stands in the way of somebody better, when there is room. Slow ones fight what is
  before them.
- While enemy riders within 8 tiles of its archers are free to come for them, one squad stays with those.
- Light troops only feed a [large creature](#large-creatures) that swings at several of them, so they go for its friends
  while there are any. Archers and heavy troops go for it sooner than they do, but everybody takes it last, because it
  takes so long to bring one down. Once it is alone, all of them come together. Its own large creatures go where many
  light enemies stand close to each other.
- A squad changes its target only for one that is twice as good. Who has set out around one side of somebody stays on
  that side as long as it is free, and nobody walks out of a fight hand to hand to go around somebody else.
- Not all captains are the same. The seed of the battle says which of three sorts leads a side: one likes to go for
  shooters, one finishes one squad after the other, and one takes the closest first, and goes to meet an attacker
  instead of waiting. It also says whether the line goes straight at the enemy or 2 tiles to one side, and which enemies
  a captain likes a little more or less than others. All sorts are about equally good, and the same battle always has
  the same captains. A forecast is made of battles with all sorts of them.
- It keeps its squads together until one of them has an enemy within 12 tiles, or within 8 if one side is worth more than
  one and a half times as much as the other. Then everybody fights. Most archers shoot 7 to 10 tiles far, so whoever stays
  in line for longer against an equal enemy is shot at and ridden down on the march. But whoever is far stronger wins
  together at the least cost, and whoever is far weaker would only lose those who could still get away. Until then they go
  side by side as they stand, as fast as the slowest of those who fight hand to hand, and whoever is more than 4 tiles
  closer to the enemy than that squad waits for it. As long as somebody waits, those behind take the shortest way to the
  enemy, because beside a squad that stands still they would march past them. Archers go with the others, on foot and
  mounted: alone in front they would have the whole enemy army after them.
- Most defenders let the attacker come, because whoever walks arrives one after the other. They go to meet them once
  somebody is within 14 tiles, which is soon, so that their riders are not caught standing, and at once if the archers
  of the attacker shoot farther or do more damage in the same time. Shots that burst count for all whom they usually hit.
- A large creature with a few shots does not run from slower enemies as archers do. It goes with those on foot, throws
  until somebody has reached it, and fights them. What it has left it throws once nobody is in reach any more. Others go
  for it while it stands and throws, as for everybody who does not run away.
- A caster picks the spell that does most for its mana. That is counted in gold: health that is hurt or healed, and what
  a change adds to the damage that the squad deals at that moment, or spares it, as far as the limits of a change let
  it. It keeps its mana when nothing is worth it.
- Champions use an [ability](#abilities) once it is worth half as much as it is on average, also counted in gold, and
  never before the squads leave their line. For that the captain looks at whom it would help, how hard they fight and
  are hit at that moment, and how many enemies a heavy blow would reach. That nobody is thrown down any more is not
  counted. A rogue hides as soon as the squads leave their line, for the enemy whom the blows out of hiding hurt most
  among those whom they can reach in time, mostly somebody dear and soft like a champion or an archer. In a battle that
  a player leads, a rogue only hides without being told to on the way to somebody whom the player has chosen.
- A change of speed only counts for squads on their way: what they gain or lose in time, as a part of what they are
  worth. So the computer hurries its own before they meet the enemy, slows those who come, and leaves those who stand or
  fight.
- Mounted archers ride away from slower enemies who come for them and are within 4 tiles, turn once nobody follows them
  and nobody is within 6 tiles, and shoot again. They stop doing that when there is no room, or when riders as fast as
  they are come after them, and they do not ride away from enemies who fight somebody else or leave the field.
- A champion with less than a third of their health goes back 6 tiles behind the others, because everybody goes for
  champions, and whoever falls [is dead](#the-fallen). There they still cast, shoot, and strike at whoever comes. They
  only do it while the others are worth at least a tenth more than the enemy: whoever is needed to win stays in front.
  On the way back and there they still use every ability that helps others, but none that is only for their own blows, and
  a rogue does not hide any more. For the squads of a player all of this only counts under "Automatic". Whoever leads
  their champion by hand decides alone.
- It [gives up](#when-captains-give-up) a battle that is as good as lost.
- It does not tell shooters to [fight hand to hand](#shooting-or-hand-to-hand) yet.
