# World

**Decided**

- The camera looks down from 30 degrees above the ground, is turned by 45 degrees and has no perspective, so tiles are
  twice as wide as high. Battles are seen the same way.
- A left click selects an army or a place, and never sends anybody anywhere. A double click enters a town or a village of
  the player. A right-click shows the path of the selected army and how far this turn reaches. A second right-click on
  the same tile goes.
- The mouse at an edge of the screen moves the view. So it stays inside of the game, in a window as well as on a full
  screen, until a menu or a message opens or the player switches to another program. The options can turn that off.
- Space ends the turn. The game asks first while an army of yours can still move. An army that cannot get any closer to
  its marked goal does not count. The question can be turned off in the options.
- Nobody is ever locked in: a rested army can always take one step, however rough the ground.
- The camera follows what computer players do, as far as you can see it.
- Rough ground and shallow water are slow, not impassable. Only open sea is closed, until there are ships.
- A pack can give a starting faith a mix of painted surfaces. These follow the original homes across the wrap.
  Changing owners leaves the ground alone. The shallow coast has sand and the deep coast has a rock lip.
  See [ground sheets](../procedures/make-a-pack.md#ground-sheets).

**Provisional**

- Land, places and armies look like what they are: woods, hills, mountains, water and roads, houses and walls, and the
  leader of an army on a ring in the colour of its side. No tile shows where it ends. The flag of an army says how many
  squads it has, and a crown means its lord. Mercenaries and merchants have no ring.
- **Decided.** Leaders must not look like giants beside towns and villages. They are half as large as they were, which is
  still far larger than a man beside those houses, because nobody would find them on the map otherwise.
- Land that nobody has seen lies under banks of mist, and never shows what is there. Land that somebody has seen, but does
  not see now, is pale. What is drawn there is what was seen last.
- The land around a home may fit those who live there: only its look, in the colours that their culture names. It is that
  of whoever began there, also when somebody else rules there later. The land of two homes that are close goes over into
  each other without a line, and far away from all homes it is as everywhere. Whoever has seen such land can tell whose it
  is, like by the houses. The cultures of the open set have no land of their own.
- The name of a place stands on a banner in the colour of its owner. The banner is grey where nobody owns the place, and
  paler where nobody sees it at the moment. Swords at its left end stand for those who would have to be fought there,
  and for [what the captains of the player expect](battles.md#what-captains-expect) of that fight: one for a victory
  that costs little, two if it costs much or can go either way, and three for a defeat. It is about those of the
  selected army who march, or else about the strongest army of the player. While the captains are still weighing it up,
  without an army, and in the map editor, a single grey sword says that somebody is there.
  Names lie in front of everything that stands on the land. An army that stands behind one raises its flag above it.
- The path on show is a line of dots, in front of buildings and behind names: white as far as this turn reaches, and
  amber after that. A disc with the number of the turn stands where the army would end each one. A plate at the goal
  says how long the way takes or whom the army joins there, and that another right-click goes. Where there is a fight,
  it begins with [who should win](battles.md#what-captains-expect) and says what that costs. How strong both sides are
  comes after that, because the numbers alone can look like a victory where there is none. An army that has set out
  already needs none, except to begin a battle. Where nobody can go, a plate says so for two seconds, on the tile that
  was clicked. Nobody knows today who will stand in the way later, so the turns are what it takes if nobody does.
- Whatever the mouse points at lights up. Once the mouse has rested there for a moment, a plate says who holds it, how
  many defend a place, how strong they are, what the captains expect of an attack, and when the player saw them last.
  The pointer is a hand over armies and places, a cross over those whom the selected army would have to fight, and a
  barred circle where nobody can walk.
- A small map in the corner shows the whole world with places, armies and what is on the screen. What the player owns is
  larger there and has a white edge, and places that belong to nobody are only a frame. With large text the map is
  smaller, and so are its marks and lines. A click goes there. The place where the player began is in its middle, because
  a world without edges has no middle of its own.
- An army at a place is seen in its yard, and one beside it outside of its walls. Armies and travellers are always drawn
  in front of buildings. A click on any part of something that shows means it: names first, then armies, and of several
  things the one in front.
- An army is seen walking its way, about eight tiles in a second, and a long way takes little more than two seconds. The
  view goes with it when the player sends it, and stays where it is when the army marches on by itself at the end of the
  turn. That is only a picture. In the game it is there at once, and an army that joins another one is there without a
  walk.
- Nobody has to wait for that picture. A click or a key first shows every army where it is already, and then does what
  it always does. While others move, it goes on to their next move. Whoever only moves the view or zooms lets them walk.
- When an army meets something on its way, like a battle or an event, the window opens only after the army has been seen
  to arrive. A click or a key opens it at once, and does nothing else, unless it saves or loads. In a town nobody sees the
  army, so the window opens there at once.
- **Decided.** When an army that the player has sent comes to a place, it shows. Where somebody can be dealt with at a
  place of the player, like [merchants or mercenaries](settlements.md#travellers), their window opens at once. The same
  happens when the army has come to them on the road.
- **Provisional.** At every other place a plate on the map says for six seconds that the army has arrived, or that the
  place belongs to the player now, and what there is to do: build, recruit, have [workshops](equipment.md#workshops) and
  [Enchanter](equipment.md#enchanting) equip the army, have [healers](settlements.md#healers) heal it, or rest where
  wounds heal faster. Nothing happens there by itself, so it also says when nothing is left to do. It goes away with the
  next order. The list at the left tells which armies have come to a place by themselves at the end of the turn.
- **Decided.** An army has no largest size. What limits it is what its squads eat and cost. The slowest of them sets its
  pace.
- **Decided.** The squads of an army have an order, which the player can change at any time in their turn, for nothing.
  Whoever stands first comes first where not everybody finds room to [fight](battles.md#battlefields).
- **Provisional.** Whoever joins an army stands at its end: recruits, other armies in their own order, and squads who come
  back from an attack in vain. Computer players leave their armies in that order.
- **Provisional.** To change the order, the player drags the card of a squad to another place in the panel of the army.
  It takes the place of the card on which it is dropped, and the others make room at once. A right-click on a card and a
  click on the place do the same. Whoever drops it anywhere else, clicks anywhere else or presses a key changes nothing.
- **Provisional.** Wherever squads have cards, on the map and in the windows before and after a battle, two rows of them
  are in sight, and the rest scrolls. So a hundred squads hide no more of the map than twelve, and their cards are as
  large. A click with Shift leaves behind or takes along everybody up to the last squad that was clicked.
- A goal farther than one turn stays marked. When you end the turn, the army marches on by itself, but never into a
  battle. Squads that are told to stay do so, and if all of them are, the army waits and keeps its goal. If it meets
  something, it stops, and the turn does not end yet. Loading a game forgets the marks.
- S, or a right-click on the selected army, lets it stay where it is, and then nobody asks about it.
- The question before a turn ends names what is still open in it: who can march, and where the player can build and
  recruit.
- **Decided.** The selected army and the end of the turn are at the bottom right, with the end of the turn in the corner.
  The place that is selected is at the bottom left.
- A list at the left says, from top to bottom: which armies of rivals are in sight, what has happened, which champions
  can choose a [skill](#heroes), what is left to do in this turn, what is being built and how long it takes, and what is
  worth doing next. The building at which the player [aims](settlements.md#guilds) has a line there too: with the gold
  for its next step it is the first thing that is left to do, and without it right below how the game is won. A click on
  a line shows what it is about. In a small window it is folded into one button. Below it stand only an army of a rival,
  a skill to choose or else the first thing that is left to do, and how to win. A click on the button opens the whole
  list. It takes all the height that there is, and what does not fit scrolls. As long as it is open there and needs more
  room, the card of the place below it leaves out the pictures of the defenders and only says how many or how strong
  they are.
- The first goal in that list is always how the game is won, and it stays in sight when the list is folded, or too long
  before all of it is opened:
  - as long as the player knows no place of a rival, to find them. A click shows the way to where an army would see the
    most new land for its way, and never leads into a battle,
  - when only a hamlet, a village or a temple of theirs is known, to find their town. The click then leads to new land
    around that place,
  - after that, which town to take, with the strength of those who guard it and that of your army. It is a town that
    keeps its owner in the game: of the closest rival, the one with the most fame,
  - when the town where a rival began is theirs, and that rival still has an army or a town that they do not know, to beat
    the last of them. The click then leads to new land again,
  - and with several rivals, how many of them are left.
- An army of a rival in sight comes before everything else, with both strengths. The explanation of the line says which
  of your armies and places it could attack in its next turn, and what strength it will
  have again by then if it has spent mana.
- Places that the captains would take at little cost come after that. If they know of none, the next goal is to grow
  strong for the closest one with defenders, with both strengths. Until they have weighed up enough places, the list says
  nothing.
- Whoever has no village reads about the one with the weakest defenders of those that they know. The list only says that
  they should take it once their captains are sure to win there. Before that it is something to grow strong for. A hamlet
  comes first, because fewer defend it.
- All of that is only what the player knows. A strength is the one that they saw last, and the line says on which turn.
- The window before a battle says in its heading who attacks and where, then what the captains expect, and who fights.
  What the answers mean comes last, and in one line if the player can order a retreat during the fight and where the
  army would go. The panel at the lower left is about the place of the battle, too.
- The window after a battle says first what was won: the place that is theirs now with what it brings per turn, then who
  got away and with how much. After a defeat it says what is lost and one thing to do now. Below that each side shows
  how many were lost, and its strength before and after the battle, because a battle without losses can still cost most
  of an army. A place that was taken without a fight is told in the same words, and the end of a turn waits for them.
- A window that is about something on the map, like a battle, an event or an army that can still move, stands at one side
  of the screen, and the view moves until that place shows beside it. It begins below the top line, if there is enough
  room. The small map is away as long as the window is open. So are the list and the panel of the army: with large text
  always, otherwise before and after a battle and before a turn ends. All other windows stand in the middle, and the
  game is darker behind them.
- The explanation of a squad, or of anything else in the panel of an army or a place, opens beside that panel.
- The answer that the Enter key gives has a bright frame. Whatever leads back or out of the game is small and in the last
  row of a window.
- The first screen has no window. The name of the game and everything that the player can do stand on the left, in front
  of a world that drifts by. As soon as a game is saved, "Continue" comes first, says which one it is, and goes on with
  the newest save. Until then the first map says that it is the place to start. It
  [explains the game](events.md) and begins with one click. The next button leads to the window with every faction.
- A button at the upper right opens the menu, on the map, in a town and in a battle. Saving, loading, the options, help
  and the way out are behind it. Esc does the same, except in a town, which it leaves.
- F1 shows what every key and mouse button does, and from there one page explains how to play in a few short paragraphs:
  how to win, what to do in a turn, how to take places, towns, gold and goods, followers, creatures and battles.
- The game saves itself when a turn of the player begins and when it ends, and when they leave in the middle of one, for
  another game as well. It has a file of its own for that and never touches the one that F5 writes and F9 reads. A new
  game, or an old one that was loaded with F9, takes the place of another one in that file only from its next turn on, or
  when the player says so. A game that only tries a map from the editor never does. When a game is over, its file goes
  away.
- No save is lost without a copy. Whenever a game takes the place of another one, or of a save that this version cannot
  read, that one is copied into the folder `older` beside the saves. The first start of a new build copies both files
  as well. The last five copies of each stay.
- Nobody can save in the middle of a battle or while the others move. Whoever opens the menu then reads from which turn
  the last save is. If a save fails, the game goes on. Only whoever wants to save and quit is asked what to do.
- Armies join by moving onto each other.
- Part of an army can march off and leave the others behind. That way a lord can stay at home, riders can hurry ahead,
  and armies can exchange squads. Each squad has its own movement, so changing armies never gives any back.
- Two armies never stand on one tile, so nobody attacks from where a friend stands. Attackers go around their friends
  if that still works this turn. Otherwise they wait behind them.
- If squads march off to attack and do not win, the survivors return to those they left.
- An army takes every undefended place that it crosses.
- Squads heal 15% of their full health per turn, the guards of sites too. Living figures recover first, then fallen ones
  return. A squad that loses its last figure is gone, unless it was only [injured](battles.md#the-fallen).
  [Healers](settlements.md#healers) heal an army at their place on top of that, for gold.
- A mage tends the wounded with the mana that is left when the next turn of their side begins: each point heals 25
  health, and more at higher levels, like spells that heal. It comes on top of the usual healing, and not when the army
  goes hungry or unpaid. Whoever has the smallest part of their health left gets all of it back before the next one gets
  any, so whoever was only injured mostly comes first. Nobody who is dead comes back by it. So a spell of 60 mana today
  costs 1,500 health tomorrow.
- When a computer player attacks you, you lead the defence yourself or leave it to the computer, as with your own
  attacks.
- What one side loses in a battle is experience for the other, whoever won. [Everybody who was on the
  field](battles.md#who-learns-from-a-battle) has a share in it. Mana that somebody has cast is no loss.
- An army stops on its way when it sees another one that you did not know of, or that its goal is better guarded than
  you knew. The same order again means it.
- A beaten army that escaped flees to a free tile next to the battle, if it can step there. Otherwise it is lost. A
  beaten attacker stays where it was. [Captains order a retreat](battles.md#when-captains-give-up) from a battle that they
  cannot win, too.
- An army gets away only once between two turns of its own. If it is caught again, it has to win or it is lost. Leaving
  a battle at once costs nothing, so without this rule a lord could run for ever.
- An army that has driven another one away stands still until its next turn. Without this it would attack again at once,
  and the second time nobody gets away, so that a retreat would save nobody. Another army can still catch them.

## What you know

**Decided**

- Nobody sees what they should not, not even a computer player, however hard it is to beat.
- Villages give sight.
- Smaller groups are harder to see on the world map, and rangers are, too.

**Provisional**

- An army sees 12 tiles far, a village 14, a smaller town 16, and a capital or a temple 18. Lairs of your own have nobody
  who looks out for you.
- Everyone knows the land within 20 tiles of where they start, and so their first temple. All other land is unknown
  until you have seen it. From then on it stays on your map.
- You remember places as you last saw them, and the game tells you when that was, and whether their guards have probably
  [grown stronger](#lairs-and-roaming-creatures) since. Armies, mercenaries and merchants are only on your map while you
  see them.
- An army that stood in a place of its owner when you last saw it is probably still there. The panel of the place, the
  plate at the mouse and the one at the end of the way say how large it was and on which turn. It is a memory and not a
  promise: the army may have left, so neither the captains nor the colour of danger count it.
- Others can tell you what they know. Travellers who come to a [tavern](settlements.md#the-tavern) of yours tell what they
  saw on the way, and you remember it with the turn on which they saw it. The spies of
  [Intelligence](settlements.md#intelligence) warn of armies near their town, and later show the places around it. A
  [scrying chamber](settlements.md#scrying) lets you look at a spot of your choice for a turn. None of them ever sees
  somebody who hides from you.
- Whoever sees an army knows who is in it, how hurt they are, how much mana they have left and what artifacts they
  carry. All of that counts for the strength that the map shows.
- Whoever loses a place hears at once who has it now, and that a lair of theirs has new creatures.
- The smaller an army, the closer others have to be to see it: six tiles for a single squad, and two more for every
  further squad. Nobody sees an army from beyond their own sight, so from four squads on it makes no difference to other
  armies, but villages and temples still notice larger ones from farther away.
- Rangers and Elite Hunters do not count for that. So a lord with a guard of rangers is as hard to see as a lord alone,
  and an army of nobody but rangers and Elite Hunters is only seen from two tiles away.
- Rogues do not count for that either, and an army with a rogue is seen from half as far, but always from two tiles away.
  So one of four squads and a rogue is seen from six tiles instead of 12. A second rogue changes nothing.
- You can send an army into unknown land. It looks for a way around whatever it discovers, as far as it can still walk
  that turn.
- Nobody can tell from outside how much loot a lair holds, whether somebody is held captive there or better weapons lie
  there, or when it fills again.
- In a battle everyone sees everything.

The numbers are in `content/base/rules.json` and `content/base/places.json`. They are movement points: a step on open
ground costs 50 of them, and a diagonal one 71.

## The grid

**Provisional**

- A tile is small. An army crosses about 13 tiles of open ground in a turn, and a place or an army on the map is larger
  than the tile it stands on. The battlefield has a grid of its own, with larger tiles.
- How far somebody marches, sees or lives from somebody else is counted in movement points and not in tiles. So all of
  that stayed the same when the grid became twice as fine. Before, a tile was twice as wide and cost twice as much.
- Some things still go by tiles, and somebody has to think of them when the grid changes again:
  - what a step onto each kind of land costs,
  - how close an army has to come for an [event](events.md), and how much land an event shows,
  - from how close even the best hidden army is seen, and after how many tiles the computer thinks again,
  - in random worlds, how much land there is for each player and each lair, how far places are apart, and how large
    woods, hills and lakes are.
- One step is one step in every grid, so in this one it is half as long as before. That is how far a beaten army flees.
  In reports there were about as many battles as before.

## Victory and defeat

**Decided**

- You are in the game as long as you have an army, or own a town that would give you recruits. You have lost when you
  have neither.
- Only [faiths](settlements.md#captured-towns) decide if a town would. One with dearer recruits counts, whether you have
  the gold for them or not. One that nobody joins does not, even if it pays.
- Losing your [lord](#lords) is a blow, but not the end. Your armies and places stay yours.
- You win when nobody else is left. It is not enough to defeat every rival lord.

**Provisional**

- The places of a player who has lost keep their guards, but belong to nobody until someone takes them.
- Villages and temples do not count as towns, and guards do not count as an army. A town counts even if nothing in it
  can raise troops yet, because that can still be built, and even if no follower is left in it.
- If the last two players go down together, nobody wins. The game ends with your own defeat, even if several rivals are
  left.
- Everyone hears when a lord falls, or when a player is out of the game.

## What is left of a game

**Provisional**

- Every game writes a chronicle of what happened to the player, or where they saw it. It tells
  - towns and temples that they took or lost, and those that others took in their sight. Of a town that changes hands
    again and again, always within three turns, only the first time and the last time stay, for the player as well as for
    others,
  - villages and hamlets that they took or lost, but each only the first time, and all those of one turn in one line,
  - lords who fell, who followed your own, and rivals who are out of the game,
  - their own champions who fell, and whom a temple brought back,
  - the first champion that they recruited, creatures of a kind that never joined before, everybody whom they freed from
    a lair, better weapons that they found in one, and villages that became towns,
  - the five largest battles of the player, how strong both sides came and what they lost.
- A battle is as large as its weaker side. So a great army that meets a few wolves makes no history.
- It holds only what the player knew then. That a rival is out of the game is heard everywhere, but where their lord fell
  is only told to those who fought there. What others took out of sight is never told, not even after the game.
- It also counts battles won and lost, the most places at the same time, and the strongest army.
- Between three and five lines sum up a game: rather the end of a rival than a town, rather a town than a hamlet, and
  rather what came last. No more than two are of the same kind or from the same turn, and none tells twice that a town was
  taken, or lost. Only when that leaves fewer than three, more of them are from the same turn.
- What decided a lost game is the loss of your first town, or else of the last one that you never took back, of your
  largest battle, or of your lord. A player who still stands when a
  rival reaches the goal of a map has not lost by any of that.
- No rule reads the chronicle, so every game goes on as it would without it. Computers do not write one.
- The journal in the menu shows it by turns, the last one first, beside what the [events](events.md) of the map told. A
  click on a line shows on the map where it was.
- The last window shows the ruler among their people, the turns, the battles won and lost, the most places, the strongest
  army and the lines that sum up the game. After a defeat it says what decided it.
- After the end the player can look at the whole world, with nothing hidden any more. Nothing can be done there.

## Lords

**Decided**

- Lord is a position. Any hero who belongs to your faction can be promoted to it, whatever their own culture, race, class
  or faith. A hero of another faction never can.
- The culture and the faith that a faction was founded with never change. They still decide who can be recruited and
  which magic the faction has, whoever leads it.
- A faction whose lord has fallen has none until the player promotes a hero. If there is none left, they have to recruit
  one first.
- Whoever is lord learns faster, needs nothing for themselves, and their troops need 15% less. All of that comes with the
  position, so it goes to the next lord too.
- There are no specializations only for lords.
- Whoever falls in battle [is dead](battles.md#the-fallen), whoever wins, unless they are lucky after a victory. Any
  temple of a hero's own religion [brings them back](settlements.md#temples-bring-back-the-dead), as a hero and not as a
  lord. Nobody has to carry a body there.

**Built**

- The game remembers every hero whom a player loses, with their level, skills and equipment, and the turn. That goes for
  those who fall on the field and for those whose beaten army had nowhere to go. Rivals do not learn of it, and whoever is
  out of the game is forgotten. A temple can bring every one of them back.
- Whoever comes back is a hero like any other, also if they were the lord. If there is none, the player can promote them
  again.

**Provisional**

- A lord gains a quarter more experience. Their troops are those who march with them in the same army.
- The first champion of the army that a faction starts with is its lord. Without a champion it has none.
- You can promote a champion whenever it is your turn, for nothing, but only while there is no lord.
- Without a lord the list at the left begins with what leads to one: to choose a champion, or to recruit one first.
  After a battle that has cost the lord, won or lost, the window says so too.
- An army whose champion is dead goes on without one, or with another champion of the army.
- The [chronicle](#what-is-left-of-a-game) tells which champions of the player fell and which came back.

**Open**

- How much faster a lord learns, and if their other armies need less as well.
- If a lord who still lives can be replaced, and if a promotion costs something or takes time.
- If a faction without a lord has any other disadvantage. None is agreed.

Heroes join through the [guilds](settlements.md#guilds) of a town, and now and then out of a strong lair, see
[Captives](#captives).

The numbers are in `lord` of `content/base/rules.json`.

## Heroes

**Decided**

- Heroes have secondary skills, and a specialization of their own. They help in battle or on the way. Examples are
  faster marches, better scouting, or archery.
- Endurance decides how far someone can march in a turn. That is not built yet. What is built is something else: in a
  pack the troops of a race can [march farther](factions.md#race) than others.
- What a hero can do in battle beside fighting belongs to their class: mages cast spells, and warriors and rogues have
  [abilities](battles.md#abilities).

**Provisional**: which skills there are, and how a hero learns them

- With every new level a champion learns a skill, which you choose. Of each skill, only the best in an army counts.
- There are six skills to choose from. Fighting, Archery and Protection help in battle. Logistics, Scouting and Healing
  help on the way. A seventh one is taught only at a school.
- Each has two ranks. A champion who chooses the same skill again gets its next rank.
- Every champion has a specialization, one of the six skills. They know its first rank from the day they join, and can
  choose it once more often than any other, up to its third. Only the last step of a school teaches others that much.
- A choice can wait as long as you like. A line in the list at the left and a plus on the card of the champion say that
  there is one, and the end of a turn does not ask about it. What has been learned stays. Skills that would bring the
  army nothing now are less bright, and can be chosen all the same.
- Whoever sees a champion sees their skills.

| Skill | What each rank does | What it is good for |
|---|---|---|
| Fighting | 30% more damage and 20 more armour for the champion alone, and for each champion who knows it | small armies, and a champion who leads from the front |
| Archery | 30% more damage of every squad that can shoot, also hand to hand | an army of bows |
| Protection | 15 more armour for every squad that cannot shoot, champions included. It never gets above 100, and does not help against spells | light troops, and long fights |
| Logistics | the army goes one tile farther every turn, from the next turn on | a large realm, and slow squads |
| Scouting | the army sees four tiles farther and finds 20% more gold in places that it takes | the first turns, while there is much to find |
| Healing | the army heals another 20% of its health every turn, more than it does without | one fight after the other, far from home |

- Different skills add up with each other and with [artifacts](#artifacts), which work the same way.
- The specialization of a champion is drawn when they join, among the skills that the fewest champions of the same player
  have as theirs. So the first six of a player are all different. You see it when they join, and not before you hire
  them.
- Champions who join at a higher level, like recruits of a good guild and captives, bring all their choices with them.
- At a [school](settlements.md#schools) champions learn more ranks for gold and time, on top of those that they choose.
  Only there can a mage learn Concentration, which gives them 60 more mana for each rank. It is a working title.
- The strength of an army counts half of what skills do for a squad in battle, because a whole army gets
  [less out of them](balance.md#strength). What only helps on the way does not make it stronger.

The skills are in `content/base/skills.json`, and how many ranks there are in `skills` of `content/base/rules.json`. How
much each is worth is told under [Balance](balance.md#skills).

**Open**

- How the endurance of heroes goes together with the rule that the slowest squad sets the pace, and with Logistics. For
  a race that marches farther nothing about both is different.
- If you should see the specialization of a champion before you hire them.
- If all skills stay, what they are called, and if there should be more, like one for the abilities of a class. If
  Concentration should also be a choice at a new level.

### Deeds of rogues

**Decided**: rogues are above all good at hiding, stealing and sabotage.

**Provisional**: everything else here. The numbers are in `deeds` of `content/base/rules.json`.

- A rogue steals from a town, a village or a temple of a rival, or damages it. From a lair they can only steal. They have
  to stand within two tiles of the place, alone or with their army. Nobody does that at hamlets, at places that belong
  to nobody, or at their own.
- It takes six tiles of their march, and then all that is left of it. They also need more than half of their health. So
  somebody alone can walk eleven tiles over open ground, do it, and then stands two tiles from the place until their next
  turn, where its owner sees them. That is the danger in it.
- It works in 9 of 10 cases, 3 of 4, half of them, or 1 of 4. They begin with the best odds, and each of these makes it a
  step harder:
  - The place is a town, or a lair of the third tier or above.
  - Somebody who is hard to notice guards it: rangers, Elite Hunters, ghosts, or another rogue. People who
    [defend their homes](settlements.md#home-defence) count like guards, but none of them walks that quietly.
  - Somebody is with them in their army whom others notice.
- It gets a step easier at level 3, and one more at level 5. It never gets better than the best odds or worse than the
  worst. How many guard the place makes no difference, and neither does how many defend their homes there. A rogue who
  goes alone should be of use where an army cannot win yet.
- Whoever steals from a rival takes what the place itself makes in two turns, with goods at one gold each: 130 gold from
  the town where somebody began, 60 from any other, 50 from a village and 40 from a temple. The owner loses as much of
  that as they have. The thief gets all of it, even if the owner has less.
- From a lair they take a third of the gold in it, but never more than 60 gold, and only once until creatures move in
  again. Nobody can tell from outside how much that is. The rest stays for whoever fights for it. A strong lair can hold
  2,000 gold, and nobody should be able to [live from emptying lairs](balance.md#abilities-on-the-map) without an army.
- A place that they damage makes nothing but food for the next two turns of its owner, whoever works there. Nobody joins
  there and nothing begins to be built. Healers and temples there help nobody, and nobody is equipped or gets anything
  enchanted there. What is under way there stands still, so it is done two turns later, and the town says so at once.
  Its workers make nothing but food out of the raw goods of hamlets either, so the rest is sold raw. People who have
  fallen for their homes come back all the same. Whoever takes the place begins anew, and goes on building at once.
- Whoever is caught loses half of their full health, and nothing happens to the place. Nobody ever dies of it, and nobody
  learns anything from a deed.
- Afterwards everybody in that realm is on watch for three turns, whether it worked or not: until then nobody can do
  anything of the kind anywhere in it, no rival at all. Everybody sees that. At a lair only those who live there are on
  watch.
- The owner hears of it when their next turn begins, but learns who it was only if they caught somebody.
- The dice belong to the turn, the place and the rogue, so nobody gets others by loading a game.
- When a rogue is close enough, the panel of the place has a button that sends them. A window tells how likely it is and
  why, and what they can do there. A line in the list at the left says so too, while it works in at least half of the
  cases.
- A lord can do it if you want that. The computer never sends its own.
- What can be stolen where hangs on a single function, `StealableAt`. Once every town has gold and goods of its own, only
  that has to change.

**Open**

- What the abilities and the deeds are called, and what they look like on the map.
- If somebody who is caught could be held captive, or die.
- If a thief should get no more than what the owner has.
- If riders can do any of this, once a rogue can ride.
- If the owner should have other ways to protect a place, like a building that makes it harder.

## Towns, temples, villages and gold

**Decided**

- Every player has a capital, where they build. Other towns can be conquered, but do not grow as far. See
  [Towns](settlements.md#towns).
- What everyone starts with can be [chosen](starts.md), and a temple can be part of it. Until that is built, every player
  starts close to an occupied one and has to free it.
- Villages are worth owning. They give gold, healing, recruits and sight.
- You can use your own places wherever your armies are. Nobody is locked out of one because an army has no movement left.
- Places that were taken can have defenders. [Followers](settlements.md#garrisons) will guard them.
- Villages and hamlets belong to nobody at first. Hostile guards hold them until somebody takes them.
- Whoever frees a village or hamlet in the region of an ally's settlement can hand it to that ally, which counts in
  diplomacy.

**Not built yet**: handing places to allies, which waits for diplomacy.

**Provisional**

- Everyone starts with 200 gold. What places pay and what troops need is told under [Economy](economy.md). Losing the
  capital or the temple hurts, but does not end the game.
- Each town and village recruits one squad per turn for its price: one of the nine types, or a creature or outsider that
  follows the faction, as far as the [guilds](settlements.md#guilds) unlock them. A temple recruits one squad per turn
  too, but only magical creatures. [Captured towns](settlements.md#captured-towns) have their own people. The squad
  joins the army at that place or forms a new one.
  Every squad and hero takes one of the [followers](settlements.md#followers) who live there, except magical creatures.
  A guard who joins the army there instead counts as that squad.
- Squads heal 30% instead of 15% per turn at all of these places, if they are their own.
- The people of villages, smaller towns and capitals [defend their homes](settlements.md#home-defence): 9, 10 and 12
  squads, whoever rules there. That is why a village is no prey for the first army any more, but a fight that it can
  lose, and a capital one for a large army.
- [Followers](settlements.md#garrisons) guard these places too, one squad each, as far as there is room: 4 squads in a
  capital and at a temple, 3 in a smaller town and 2 in a village. Whoever starts in a capital finds two squads of light
  infantry and two of archers on guard there. Guards leave their place only to join an army there, so those who flee
  from a battle are gone.
- An army at its own place and the garrison there fight side by side.
- Nobody pays or earns in the first turn, so whoever moves first gets no gold for it.

CI plays games in which the villages of one side pay nothing, and games in which one side has no villages at all. That
side wins clearly less often, so villages do matter.

## Buildings

**Decided**

- Garrisons grow with the buildings.
- What you buy stands in the [districts](settlements.md#districts) of towns, and [guilds](settlements.md#guilds) unlock
  troops.

- Every building [takes some turns](settlements.md#building-takes-time), and any number can be under way at once.

**Provisional**: towns have all of them, and villages only the first of every industry. All the rest is told under
[Settlements](settlements.md#districts).

## Lairs and roaming creatures

**Decided**

- Lairs stay for the whole game, and no new ones appear. Some are empty at first, so that there is not too much to fear.
- Whoever beats the creatures in a lair gets its loot.
- Loot is gold, artifacts for heroes, and sets of weapons and gear for the nine troop types, see
  [Sets from lairs](equipment.md#sets-from-lairs). Gold is the only resource that can be looted, see
  [Plunder](economy.md#plunder). Now and then such a set is [enchanted](equipment.md#enchanting).
- Now and then a hero or a squad joins as the reward of a lair, see [Captives](#captives).
- Creatures move into an empty lair on a random day. If an army of a player is there on that day, they stay away and try
  again on another one. Nobody has to wait there all the time, and owning a lair does not keep them out.
- Creatures are weaker near the starts and stronger farther out. All who come later in the game are stronger, too.
- Now and then, creatures set out from a lair in a band. Every start has to fear about as many of them, however many
  lairs there are around it, and a large world does not fill up with them.
- Lairs have a theme, and a band has that of its lair. Every lair, every band and everybody whom one can recruit comes
  with a short text.

**Provisional**

- It takes between 1 and 40 turns until creatures move in, and follows a bell curve, so about 20 turns is most common.
- Their levels depend on how far it is from their lair to the closest start, as the crow flies:

  | Tiles to the closest start | Levels at first |
  |---|---|
  | fewer than 18 | 1 |
  | 18 to 27 | 1 or 2 |
  | 28 to 39 | 2 or 3 |
  | 40 and more | 3 or 4 |

- Loot is drawn anew for them. They guard as much more gold as their levels make them worth.
- Bandits and creatures who hold a place that belongs to nobody, and those in lairs, grow stronger until somebody beats
  them. After every 6 turns all of them gain a level. The people of a town of nobody are its [home
  defence](settlements.md#home-defence), which has a rule of its own. In lairs above the first tier another squad of
  their kind joins them on the same day, until 4 live together in a lair of the second tier, 8 in one of the third and
  12 in one of the fourth. Their gold grows with what they are worth. That way a large army should still find a match
  for itself late in a game, and an army that is small or late should still find somebody whom it can beat close to
  where it began.
- A kind of lair can have less room than that, for creatures who live alone or in small groups. Then nobody joins them
  once it is full. With room for a single squad nobody joins it at all, and no band sets out from there, because nobody
  would be left at home. They only gain levels, so other lairs of their tier leave them behind as the turns go by. No lair
  of the open set is like that.
- Creatures who move into a lair later are as strong as those who were never beaten: they have the levels, and others
  have joined them. A band has the levels, too, but nobody joins it.
- That happens everywhere on the same day, and the same creatures join in all lairs of a kind, so that no start becomes
  better than others.
- No news tell of it. Only whoever sees the place knows how strong they are. The panel of a place says that its guards
  grow, and its explanation how fast. If they have grown since the player last saw them, the panel and the plate at the
  mouse say that they are probably stronger now.
- Fifteen kinds of lairs stand in until the designer has decided them. Chance picks one of a few groups of about the
  same strength for most of them, whenever creatures move in, and also for the places that wait to be freed in a random
  world. There every start finds the same groups. So no two games begin with the same fights:

  | Tier | Lairs, and who can live there |
  |---|---|
  | 1 | bandit camp: bandits, or bandits with archers |
  | | wolf den: wolves |
  | | goblin camp: goblins, or goblins with a wolf |
  | | boar wood: a boar |
  | 2 | outlaw post: bandits or goblins with archers, or bandits, archers and a wolf rider |
  | | old barrow: the restless dead, alone, with skeletons or with a ghost |
  | | wolf rider camp: wolf riders and goblins |
  | | haunted ruins: a ghost with others of the dead |
  | 3 | raider fort: bandits and archers, some with a wolf rider and one with a goblin, too |
  | | troll cave: a troll with goblins and archers, or with wolves |
  | | ogre den: two ogres and a goblin, or one with goblins and archers |
  | | goblin fort: goblins with wolf riders or with archers |
  | 4 | sunken crypt: the dead with trolls, or the dead alone |
  | | giants' ring: giants and an ogre, or a giant with boars |
  | | cursed keep: living armour and skeletons, or one with ghosts |

- Whoever lives in a lair of the second tier is worth about half of the army that everybody begins with, and in one of the
  third 60 to 75% before they gain levels. Every group mixes those who hold the line with archers, riders or something
  large, or has somebody whom blows hardly hurt. A captain knows an answer to that, and whoever just runs at them loses
  far more, see [First fights](balance.md#first-fights).
- Every turn there is a chance of 10% for each start that a band sets out from one of the guarded lairs around it. A
  lair of the first tier does so from turn 5, and each further tier 5 turns later. Nobody sets out around a start while
  two bands are there, nor anywhere while there are two for every start.
- Bands move after everyone else. They attack the closest army or place that they expect to beat, if it is within two or
  three days' march, and wander about otherwise.
- Creatures that take any other place stay there as its guards. Its owner has to free it again.
- The first squad of a group says who all of them are, and that is their theme. It gives them a name, like "Wolf pack",
  and a line for what one sees or hears of them: in their lair, once they are gone from it, on the road, and at any
  other place that they hold. Packs have the words, see [Words for whom one
  meets](../procedures/make-a-pack.md#words-for-whom-one-meets), and those of the open set are plain.
- A lair remembers its theme until others move in, also while it is empty. A band keeps the one of its lair wherever it
  goes. It is one of the groups who can live there, but never one with another theme than whoever lives there now. A map
  can put others into a lair than those who usually live there. A band from it then has a theme for its own squads.
  Whoever joins a lair later changes nothing about its theme. Nothing else depends on it, neither strength nor chance.
- When a turn begins, the message and the list at the left tell of bands that have come into sight: of the closest two,
  and of each only once. A click on them leads there. An army that stops because it sees one says who it is, too.
- The panel of a place that nobody owns has the name and the line of those who hold it. For an empty lair it has the
  line about what they have left behind, and so has the window after the battle. The plate at the mouse and the window
  before a battle have the name, and for a band the line as well.
- Squads keep the names of their units, and reports and the journal call everybody who belongs to nobody "Creatures".
- With the largest text there is less room. Then the plate, the message when a turn begins and the explanations of
  recruits go without the line, and the plate does not count who defends a place. A click on a band still tells it. The
  panel of a place that somebody holds has it in the explanation of its name, together with who they are, so that the
  list above the panel stays in sight.

So clearing the lairs near your villages keeps them safer, for a while.

### Captives

That somebody joins as the reward of a lair is decided. All of this is **provisional**, a stand-in until the designer
says who can join and whether a place may hint at it:

- The creatures of some strong lairs hold somebody captive: a squad in one of three lairs of the third tier, a champion
  in every second one of the fourth tier. They join whoever beats the creatures. Where an artifact lies, nobody is.
- Nobody knows of them before. Neither the place nor the window before the battle says anything, and computer players do
  not know either. The window after the battle tells who has joined, and so does the list at the left until the turn
  ends. The journal remembers them.
- The squad is of one of the better [conventional types](factions.md#troops), as any of the races has it. The champion
  is a warrior, a rogue or a mage, like those of the guild, and leads nobody until the player chooses them as a lord.
- They have the level of the strongest creature there. So they are worth more the farther out the lair is, and gain
  levels while the creatures [grow stronger](#lairs-and-roaming-creatures).
- They cost no gold and no follower, but need goods every turn like everybody else.
- They join the army that has won.
- Who is there depends on the lair and on the creatures that moved in, not on the turn or on who comes. It stays the same
  while more creatures join them. When others have moved in, they may hold somebody again.

The numbers and the types are `captives` in `content/base/rules.json`.

## Castles

**Decided**

- Castles stand out in the country, apart from towns and villages. They are the seats of lords, and protect the land around
  them. Nobody farms or trades there.
- Two to four of them are in the vicinity of every capital, depending on the size of the world. Lords live there in peace,
  and nobody can attack them. Eight to sixteen others lie farther out, and hostile creatures hold them.
- A lord at peace joins a player by themselves once the land around is safe: all lairs there cleared, and all hamlets and
  villages there in the hands of that player.
- When somebody frees a castle, its lord takes up their duties again.
- Troops ride out of the castles of a player by themselves when they see an enemy in their land, to stop the attack or to
  win back what was lost. The garrison stays.
- Whoever holds a castle keeps hold of the land around it.
- Marauders send parties from their castles to raid hamlets and villages. They usually pillage them, and may raze them when
  little is left to take.
- Whoever takes a place chooses to keep, pillage or raze it.
- Castles can be improved with time. Lords give random rewards to whoever comes back from the lairs in their land.
- A castle is hard to take. That needs a siege, with siege equipment.

**Provisional**

- The land of a castle is everything up to 15 tiles away as the crow flies. It ends halfway to the next castle.
- Nobody can enter a castle at peace, so armies go around it. One that is sent there stops beside it. Whoever sees one
  hears from its lord of every place in its land. The panel of the castle and the list of what to do say what is left.
- Towns and temples in that land do not count. A lair counts once somebody has beaten those who live there, also when
  others move in later. Nobody has to do anything about a lair where nobody lives.
- The lord comes with everybody who defends the castle. If a player who holds a castle is out of the game, its lord lives in
  peace again.
- Every castle has a [home defence](settlements.md#home-defence) of twelve squads, for free. It has no room for followers,
  recruits or buildings, but armies heal there.
- Castles of marauders are far from every start and hold ten to twelve squads, with levels that grow with the distance like
  those of [lairs](#lairs-and-roaming-creatures).
- Computer players do the same for the lords as you, and leave castles at peace alone.
- Six mounted squads ride out of every castle of a player, for free and on top of its home defence, which always stays.
  They are `riders` in `content/base/places.json`. Nobody commands them. When all players have had their turn, they ride
  against every enemy whom they see in the land of their castle, if they are at least a tenth stronger, and win back what its
  owner has lost there. Then they go home. Until they are back, they fight as an army of their owner that nobody can order
  or join.
- Those who have fallen come back one after the other, every 2 turns. When somebody else takes the castle, the riders are
  gone, and the new owner gets the first of their own after 5 turns.
- Marauders raid from their castles from turn 12 on. Every turn the chance is 1 in 20 for each castle that at most six
  squads set out, as long as no others from there are outside. They go to the closest hamlet or village of any player that
  they can beat, if there is one within five days' march, and leave those alone that have been razed. The garrison of the
  castle stays there.
- Raiders pillage a place and go home. They take what it brings its owner in five turns, if the owner has that much, and
  for eight turns it brings nothing more than its food, and a hamlet nothing at all. It stays with its owner. Where there is
  less than half as much to take as usual, because that has been done already or the owner is poor, they raze it instead in
  one of four cases: that takes 20 turns to repair, and those who live there flee as from a conquered place.
- They carry the gold to their castle, where it lies until somebody takes the castle. Whoever beats them before gets it.
- Whoever conquers a hamlet, village, town or castle can keep, pillage or raze it, but only in the same turn. It is the
  same as what raiders do, and brings the same gold. A castle brings 300 gold, its `plunder`. The place still belongs to
  whoever has done it. Until it is repaired, nobody comes to defend it. So pillaging costs more than it brings, unless the
  place would be lost again soon. Computers keep what they conquer, and nobody touches a temple.
- Nobody can attack a castle that somebody defends without siege equipment, neither one of marauders nor one of a player.
  An army that goes there stops beside it. For 400 gold it can have the equipment built, which takes three turns. It lasts
  as long as any army of the same player stays beside the castle, and is lost with the last one. Only one player at a time
  can besiege a castle.
- While somebody besieges a castle, nobody who has fallen comes back to it, and no raiders set out from it. Its riders can
  still ride against the besiegers.
- Creatures never build anything, so they cannot attack a castle. Where nobody defends one, anybody can walk in.
- A lord at peace, and one who serves you, has a reward for every lair in their land where you have beaten somebody. An
  army of yours has to come beside the castle for it, or into it. It is 150 to 350 gold, or in one of three cases
  weapons and armour for a squad, as good as those in such a lair. When others move into the lair, you can earn it
  again. The dice are cast when the lair is cleared, so waiting changes nothing.
- A castle of yours can become larger twice, for gold and time. A strong castle takes 1,500 gold and 10 turns, and has
  16 squads of home defence and 8 of riders. A great castle takes 4,000 gold and 15 turns more, and has 20 and 10. More
  squads of both sides fight there at once as well, 24 and 28 instead of 20. The new squads come one after the other.
  Whoever takes the castle has it as it is.
- Computer players fetch rewards that are at most a day's march away, and improve one castle after the other when they
  have a strong army and twice the gold for it.
- The numbers are `raids`, `sieges` and `rewards` in `content/base/rules.json`, and `grows` in
  `content/base/places.json`.

Open: what a larger castle looks like, and what else lords could give or ask for. Which siege equipment there is, who
builds it and what it does in the battle, because so far it only opens the way to one. Whether the number of castles of
marauders is for the whole world, as now, or for each player, and what else it means to hold a castle.

## Artifacts

All of this is **provisional**, and the names are working titles.

- Every world has each artifact only once. [Merchants](settlements.md#travellers) set out with up to half of them, one
  each. The others lie in lairs of the third and fourth tier, one in each, as long as there are any left. The seed
  decides which one is where, and nobody can tell from outside.
- Whoever clears such a lair with a champion takes the artifact. Without one it stays there until a champion comes.
- A merchant sells theirs for its price. On the road, a champion in the army that buys it takes it at once. At a place,
  it waits where it was bought until a champion of the buyer comes there, or joins an army there. It goes with the
  place: whoever takes the place before that with a champion carries it off, like the artifact of a bearer who falls.
- When its bearer falls and the enemy holds the field, a champion of the victor takes it. If they have none it is lost,
  until the next merchant who has nothing to sell takes it along, or it turns up in the next dangerous lair that fills
  again.
- When the side of its bearer holds the field, nothing is lost. The artifact belongs to the dead champion, helps nobody
  until then, and comes back with them.
- One champion can carry all of them. With many more artifacts there should be a limit.

| Artifact | What it does | Price at a merchant |
|---|---|---|
| War Banner | 10% more damage for the whole army | 400 |
| Enchanted Armour | 60 more armour for its bearer | 250 |
| Light Boots | 200 more movement for the army, which is four tiles of open ground | 300 |
| Seeing Stone | the army sees six tiles farther | 200 |
| Healing Cup | the army heals another 10% of its health every turn | 300 |
| Mana Crystal | 80 more mana for its bearer | 250 |

Each of them does something else, so that finding one is never just more of the same. The numbers are in
`content/base/artifacts.json`. The banner that helps the whole army in every battle costs the most. What helps only
one champion, or only on the march, costs about one squad.

## The computer player

All of this is **provisional**. The numbers are in `content/base/rules.json`.

- It follows the same rules as a human player, and knows only what its armies and places have seen.
- Before a game you choose how hard it is to beat. The level changes what the same places pay it, and how many of the
  people who [defend their homes](settlements.md#home-defence) elsewhere do so at its places. The choice says so:

  | Level | its places pay | defend their homes |
  |---|---|---|
  | Easy | 30% of what they pay you | three tenths |
  | Normal, for whoever has never chosen | 55% | eight tenths |
  | Even | as much | all |
  | Hard | twice as much | all |

  When it is easy, rivals also only attack who is clearly weaker, with 1.4 times their strength, wherever they are.
  "Even" is a working title. On it everybody has the same, so it is the measure for everything else.
- First it builds what earns its price within ten turns, in any town: counting houses, markets, breweries, smithies,
  temples and what extends them, the best bargain before the others. The turns until it stands count, so of these ten a
  counting house has seven to pay for itself. It leaves out those that would take longer, and those for which its gold
  would not last until they stand. Once its leading army has ten squads, twenty turns are soon enough, so then it builds
  the largest ones, too. It counts how much more its realm would have every turn with the followers that it has now,
  less what they would no longer make in their old work, and as if everything under way stood already, because nobody
  can work in two places. Followers with nothing to do at its other places count as well, each of them once, because
  they would come to work wherever they bring the most. So it builds in its villages when its towns are full. Then
  squads come first until its leading army has ten of them, as long as somebody can join. After that it draws lots: in
  seven of ten cases it wants another building and otherwise a squad. Whenever it wants creatures, as told below, and
  none can come yet, it draws lots before that, too. For both, its gold has to last for ten more turns. Any number of
  buildings can be under way, but with a smaller army it begins one that brings no gold only if enough is left for
  whoever can join in the next turn. It makes more room for guards only where all of it is taken. New squads march to
  the army of their lord when the way is safe, as long as it has no more than 14 squads with them. That is all
  that a computer wants in one army, and it calls such an army full. Those whom it does not want any more, or who find
  no way to it, take whatever nobody defends, gather in its town with the most fame, and set out as an army of their
  own once they are three. While its leading army is full, nobody joins at a place where an artifact lies, because
  they would stand in its way.
- At the end of its turn it sends a follower to guard each town, village and temple of its own that nobody defends, not
  even its own people, from the closest town and even from their work. Hamlets only get those who have nothing to do.
  Against each other, computers win as often without that, but a human could walk into place after place.
- It buys buildings for troops in only one branch for the whole campaign, chosen at random: the barracks, the stables,
  the archery range or the mages' tower, what extends them, and the guildhall that they need if it does not stand yet.
  Workshops, the Enchanter and the higher ranks that only they need are no part of a branch. It never buys a guildhall
  only for the hero of the guild. A district that two guilds build together can be drawn as well. The way there is long,
  so whoever draws it also draws a branch of one of these guilds, and begins with that one. A branch that the customs of
  its culture are made for is three times as likely as any other: the barracks for Norse people, and the stables for
  medieval Europeans. In half of its purchases it wants troops of that branch whom nobody has from the beginning, first
  the building for them and then them, so armies of rivals differ. Otherwise it still recruits whoever else it can. Once
  three buildings of that branch stand, it wants nothing but the creatures of its people in four of five purchases, and
  builds what calls them. Then they come before mercenaries, too.
- Whom it recruits at a place is drawn by lot, first the race and then the squad or hero. Outsiders of its people, like
  the goblins of Chaos, have no lots of their own. They come instead of troops of the same building every other time, so
  they [never cost a hero](balance.md#what-heroes-are-worth-in-a-campaign).
- It recruits only where a follower is left to join, unless magical creatures come there. When no place has one, it buys
  a building instead, unless mercenaries stay at one of its places. It goes where recruits cost the least, and then to
  the place closest to its leading army. Temples come after all other places that cost as much, because only creatures
  join there.
- It has [workshops](equipment.md#workshops) equip its leading army when that stands with them and has eight squads, or
  when nobody could join it anyway. The dearest squads come first, everybody goes on fighting as before and gets only
  what is worth its price for them, so archers get no better knives, and its gold has to last for ten more turns. The
  army stays for that, so it only begins when there is gold for half of those who could get something, or when it has no
  march left. On the same terms it also comes back to its workshops, but only if at least half of its squads would get
  something better and it can be there in the same turn. Before it turns to them, it buys the
  [sets](equipment.md#sets-from-merchants) of a merchant at the same place, unless they cost more than one and a half
  times what they would add to the strength of whoever takes them. On the same terms the
  [Enchanter](equipment.md#enchanting) enchants what they carry, after the workshops have done their work and in the same
  visit, one kind after the other and only what is worth its price for them.
- Because its leading army is seldom at home, it equips others on the same day on which they join, if they still have
  all of their march. An army in which somebody could march and would get nothing does not wait for the rest, and nobody
  waits as long as the leading army has fewer than three squads.
- Once its leading army has eight squads, it works out which [workshop](equipment.md#workshops) would help it the most:
  what its squads would be worth more with it, against its price, what it uses up in 15 turns, and a part of the halls
  that it still needs. Once there is one, the [Enchanter](equipment.md#enchanting) is another choice among them. The
  gain counts two and a half times, because better squads need no more followers and goods than others. If that is worth
  it, it builds the hall first and then the workshop, one after the other. If the gold for the next of them is there
  within two turns, it buys nothing else until then. Luck has no say in it.
- It has [healers](settlements.md#healers) heal an army that stands with them and has lost a third of what it is worth to
  wounds, or that cannot march on anyway. An army that is hurt so badly also comes back to them if it can be there in the
  same turn. It only builds healers where a tower stands already, with gold to spare: once its largest army has enough
  squads, and there is enough for the dearest recruit as well.
- Its champions study at [schools](settlements.md#schools). Whoever stands at one begins there, if there is something
  to study that is worth its price to the leading army and that it does without them for so long: each of those turns
  costs 1.5% of their own strength. Nobody goes to a school for it, because the way there and back would cost the army
  [more than the lesson brings](balance.md#schools). So most who study have just joined. The leading army must have ten
  squads, and whoever comes to it from the school is one of them, because a small army needs squads more than lessons.
  For the same reason one champion studies after the other, and never two at once. Nobody does so while an enemy could
  reach the town, and nobody whose army could attack somebody today. The lord never does, because the lord leads
  everything. What they study is drawn by lot, with more lots for what is worth more. The leading army keeps room for
  them until they are back.
- It builds a school once its leading army has ten squads, in the town in which it builds everything else for its
  realm. It goes for the step that brings the most, and only if that is worth more than all that is new on the way there
  costs. What counts are the best three lessons for its champions and for one more of each guild who could join, because
  there is no time for more of them within 15 turns. One school is built after the other, and none
  together with a larger hall. It hires a champion beside a school when it has the gold for the first lesson as well.
- It builds a [tavern](settlements.md#the-tavern), and later its next step, when none of its followers is left who could
  join and nobody can be hired, because mercenaries need no follower. It needs gold to spare for that: enough for the
  dearest mercenary as well. It never builds a guildhall for it. It has no use for
  [Intelligence](settlements.md#intelligence) and [scrying](settlements.md#scrying) yet, and builds neither.
- In a [temple](settlements.md#temples-bring-back-the-dead) it brings back the fallen hero who adds the most strength to
  its leading army for the gold, if they cost no more than 1.6 times what that strength is worth
  (`opponent.heroPremium`). That comes before a mage for hire. When a hero of level 3 or more has fallen and none of its
  places can bring them back, it builds a temple where that is cheapest, before any workshop. Until then its strongest
  champion is the lord.
- From [travellers](settlements.md#travellers) it buys better trade like a building that pays, when that earns its price
  within ten turns and before it ends. Then it buys the dearest artifact on offer, once it has a champion and its gold
  lasts for ten more turns. Whenever it wants a squad, mercenaries at its places come before recruits. It counts their
  needs as if all its armies were away from home, because a whole band can join at once and march. An army with a
  champion first fetches any artifact that waits at a place of its own. With travellers on the road it deals on the same
  terms when one of its armies happens to stand with them. It buys sets only for its leading army, there as well.
- What it builds otherwise goes to a single town, because much of it helps the whole realm only once: the town whose
  people join it most readily, and of those the one with the most buildings. It trains only troops that it can recruit
  there already. If nobody joins it anywhere, it saves for a guild that unlocks somebody. Only towers and libraries can
  have a town of their own, because they [teach nobody else](settlements.md#who-learns-in-a-library): the one where
  mages can join that teaches the most already, and of those the one that most of its mages come from. It recruits its
  mages there, and builds no second set of libraries anywhere. Where all its towns hate it, that is whatever calls
  creatures to a temple or troops to a village, even if it belongs to another branch.
- Its champions choose a [skill](#heroes) as soon as they can. It draws lots, and a skill has as many of them as its next
  rank is worth to the army of that champion in gold, more or less: Archery more the more squads there can shoot, Scouting
  more in the first twenty turns, and nothing at all what another champion in that army knows as well already.
- Its rogues [steal and damage](#deeds-of-rogues) what is within their reach when it works in at least 3 of 4 cases.
  Somebody alone does it at once, unless an enemy could attack them there, and an army only when it does not march any
  more. It steals, unless an army of its own could take the place within two turns. Then it damages it, so that nobody
  joins the guards. It never sends its lord. It never robs a place that nobody guards, because it takes that instead, or a
  lair that an army of its own can clear within two turns, because then all the gold there is its own.
- Such a rogue also goes ahead alone to a place where they can still do it on the same day, and to a place of a rival
  also when they get there on the next one. They stay with an army that goes to a fight, and go nowhere where an enemy
  could attack them. Then they come back.
- When its lord falls, it promotes its strongest champion at once. Without any champion its strongest army leads, and
  without any army it buys nothing but a new one. Whenever it recruits without a lord, it takes a hero if a guild has
  one, and promotes them.
- An army goes for the closest fight worth taking: creatures and the guards of free places when it is 1.6 times as
  strong, villages and towns of nobody when it is 1.25 times as strong, because they are worth more than what a fight
  costs, and armies and hamlets of rivals when it is at least as strong. Closer fights with creatures cost more squads
  than they bring. Whoever waited until it was twice as strong lost more games.
  [Strength](balance.md#strength) is what squads are worth with their wounds, and what the mana that they have left and
  the artifacts of their champions add to that. Of others the computer only counts what it has seen, like the player. It
  counts all who defend a place, also those who come in only when others have fallen. But it knows how many squads
  [fight at once](battles.md#battlefields) there, so those who would have to wait count for less, on both sides. In its
  own armies the strongest squads stand first.
- To the towns, villages and temples of rivals it comes with more than they have there, 1.2 times their strength, because
  whoever loses that battle gives the war away. But somebody who only stays at home gets no weaker by themselves. So once
  its patience has ended, see below, it asks for 2% less in every turn, until it only has to be as strong.
- When its gold would not last for ten more turns, it looks for places that pay first. A full army looks for its rivals
  first, and some time every army does. It goes for their towns and the army of their lord before their villages and
  hamlets, because only those keep them in the game. Each player has a patience of their own for that, from 20 to 35
  turns. An army that it cannot reach on the same day has to wait until it knows no such town that it could take, because
  others march as far as it does, and it would follow them for ever.
- It remembers for ten turns which army stood in a town, a village or a temple of a rival when it last saw that place,
  and counts it with those who defend it. As long as it is too weak for all the towns that it knows, it goes for
  creatures and free places first, and comes back when it is stronger. Only when it knows no town at all does it look
  around before that.
- It finds out early where its rivals live. Once its leading army has six squads, and as long as it knows no town of any
  rival, the smallest of its other armies does not join the leading one but looks for such a town. It goes where it sees
  the most land that nobody has seen yet, close to whatever is known of rivals and not too far away. A town that belonged
  to nobody when somebody last looked, more than five turns ago, is worth a look as well. When the player has taken that
  town, the search begins again.
- No army ends its turn where an enemy could attack it who is at least a tenth stronger, as long as it has seen them
  since its turn began. Guards and friends on the same tile count for its own strength. The enemy counts with all of its
  mana, because it is back when that enemy moves, while its own army defends itself with what it has left. If it is in
  such danger already, it withdraws to a town, village or temple of its own, and without one it goes on.
- Whoever has lost the town where they began, and has no other whose people would join them, goes for the closest one of
  those, however strong its rivals are there. A town of nobody only counts when the army is as strong as its guards. If
  there is no such town, it attacks the towns and the largest army of its rivals. Without a town they would only run
  away until the end, and the last battle comes to you.
- An enemy who could be at one of its places on the next turn comes first, if it can be beaten.
- It marches two tiles at a time and thinks again after that, so whatever it meets can change its plan.
- These numbers won the most games against others, see [Balance](balance.md#the-computer-player).
- Whoever looks for something goes where they learn the most for the way: to land that nobody has seen yet, and then to
  land where nobody has looked for long. So the computer also finds a rival who hides. A lord only goes when none of
  their own troops is less than two days behind.

## Random worlds

- **Decided.** The same seed gives the same world. Random and hand-made maps use one format.
- **Decided.** Random worlds and scenarios come first, for any number of players and any choice of factions. A world with
  all factions at once could become a mode of its own one day.
- **Decided.** There is no limit to the size of a world or the number of players without a good reason. What the game can
  do is measured before anybody promises it.
- **Provisional.** In a random world you can fight one, two, three, five or seven rivals. It grows with their number, so
  everyone has as much land as in a duel, which takes 192 tiles in both directions. Who you did not choose yourself joins
  by chance: first the ready-made factions, then others, each of another faith.
- **Provisional.** Every random world has one of six kinds of land: mixed land, open plains, deep woods, highlands, coasts
  or wetlands. You choose it, or leave it to luck. It says how much of the world is sea, hills, mountains, forest and
  marsh, so it changes how fast armies are, which creatures live there and which hamlets there are. The first line of the
  game names it. The numbers are in `content/base/landscapes.json`, and a pack can add others.
- **Provisional.** In a duel the two of you begin between two thirds and all of the longest distance apart that the
  world allows, so in some worlds rivals meet much sooner. With more players everyone begins as far from all others as
  possible, because nothing else would be fair.
- **Provisional.** The hand-made map is the same for both sides: after half a turn its one half lies on the other. Before
  that, the southern start won 9 of 10 games between computer players, whoever it belonged to.
- **Provisional.** Every player gets a capital, a temple, a smaller town, a village of each kind and seven lairs, with
  the same guards and loot, at travel costs that differ by at most 25%. Danger and loot grow with distance. The closest
  village is held by three fifths of the group that holds the others of its kind, so that everybody can take one early.
  The temple can be freed on the first turn, but its guards are worth about half of the first army. One lair of the
  third tier lies close to every start, about a day's march away: dangerous, and worth it, and nobody has to go there
  first.
- **Provisional.** Each start also gets up to five [hamlets](economy.md#hamlets), the same for everybody, on land that
  suits them. Where none of them is close, as in some deep woods, each start has a third weak lair instead, so that a
  first army always finds [three weak places](balance.md#first-fights).
- **Provisional.** Where every start has at least 16,000 tiles, as in all worlds of the usual sizes, there are
  [castles](#castles), and each start gets one more village and up to three more hamlets. The two castles at peace of a duel
  lie one to three days' march from the capital, three of them in worlds from 224 tiles on, and four from 320 on. Of the
  castles of marauders there are 8 in a duel and 12 to 16 in larger worlds. All starts get the same.
- **Provisional.** The rest of the land gets more lairs in the same way, until there is one for every 480 tiles of land.
  Every second one of these is empty at first.
- **Provisional.** Lairs lie on land that suits their creatures if there is some, like trolls in the hills.
- **Provisional.** Nothing stands in water that does not belong there, like a sunken crypt, and nothing right at a shore
  if there is other land for it as far away. Fishing huts need the shore, and no other hamlet ever lies there.
- **Provisional.** Roads join all starts, so every world can be crossed on foot.
- **Decided.** Roads link up with the entrances of places. A pack can say where the gate of a capital is, and the roads of
  random worlds come to it from there. Whether roads lead to other places too is open.
- **Decided.** A river is water one tile wide, and it costs more movement to cross than the land beside it.
  **Provisional.** Rivers cost as much as other shallow water, three times as much as grass, and a road goes through them
  at a ford for the same. In random worlds they run from the hills along low ground to the next water, one for every 2,000
  tiles at most, and never right beside a capital. Bridges, and pictures of their own, are open.

`dotnet run --project src/Covenant.Cli -c Release -- mapcheck 1000` tests a thousand seeds, `mapcheck 100 8` a hundred
worlds for eight players, and `mapcheck 100 2 base:coasts` a hundred with that kind of land.

**Decided, not built yet**: land that is not native to an army costs it up to 50% more movement, and slows its squads in
battle by up to 25%. Open: what makes land native to somebody, and what decides how much of that it is.

**Wanted, not built yet** (decided): legendary creatures that can join an army.
