# World

**Decided**

- One click shows the path and how far this turn reaches. A second click on the same tile goes.
- Nobody is ever locked in: a rested army can always take one step, however rough the ground.
- The camera follows what computer players do, as far as you can see it.
- Rough ground and shallow water are slow, not impassable. Only open sea is closed, until there are ships.

**Provisional**

- An army has at most 12 squads, and the slowest of them sets its pace.
- Armies join by moving onto each other, if there is room for everyone.
- Part of an army can march off and leave the others behind. That way a lord can stay at home, riders can hurry ahead,
  and armies can exchange squads. Each squad has its own movement, so changing armies never gives any back.
- Two armies never stand on one tile, so nobody attacks from where a friend stands. Attackers go around their friends
  if that still works this turn. Otherwise they wait behind them.
- If squads march off to attack and do not win, the survivors return to those they left.
- An army takes every undefended place that it crosses.
- Squads heal 15% of their full health per turn, the guards of sites too. Living figures recover first, then fallen ones
  return. A squad that loses its last figure is gone.
- When a computer player attacks you, you lead the defence yourself or leave it to the computer, as with your own
  attacks.
- What one side loses in a battle is experience for the other, shared equally by its surviving squads, whoever won.
- An army stops on its way when it sees another one that you did not know of, or that its goal is better guarded than
  you knew. The same order again means it.
- A beaten army that escaped flees to a free tile next to the battle, if it can step there. Otherwise it is lost. A
  beaten attacker stays where it was.
- An army gets away only once between two turns of its own. If it is caught again, it has to win or it is lost. Leaving
  a battle at once costs nothing, so without this rule a lord could run for ever.

## What you know

**Decided**

- Nobody sees what they should not, not even a computer player, however hard it is to beat.
- Villages give sight.
- Smaller groups are harder to see on the world map, and rangers are, too.

**Provisional**

- An army sees six tiles far, a village seven, a smaller town eight, and a capital or a temple nine. Lairs of your own
  have nobody who looks out for you.
- Everyone knows the land within ten tiles of where they start, and so their first temple. All other land is unknown
  until you have seen it. From then on it stays on your map.
- You remember places as you last saw them, and the game tells you when that was. Armies are only
  on your map while you see them.
- Whoever loses a place hears at once who has it now, and that a lair of theirs has new creatures.
- The smaller an army, the closer others have to be to see it: three tiles for a single squad, and one more for every
  further squad. Nobody sees an army from beyond their own sight, so from four squads on it makes no difference to other
  armies, but villages and temples still notice larger ones from farther away.
- Rangers do not count for that. So a lord with a guard of rangers is as hard to see as a lord alone, and an army of
  nobody but rangers is only seen from the next tile.
- You can send an army into unknown land. It looks for a way around whatever it discovers, as far as it can still walk
  that turn.
- Nobody can tell from outside how much loot a lair holds, or when it fills again.
- In a battle everyone sees everything.

The numbers are in `content/base/rules.json` and `content/base/places.json`. On open ground a tile is 100 of them, and a
diagonal step 141.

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
  can raise troops yet, because that can still be built.
- If the last two players go down together, nobody wins. The game ends with your own defeat, even if several rivals are
  left.
- Everyone hears when a lord falls, or when a player is out of the game.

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

**Provisional**

- A lord gains a quarter more experience. Their troops are those who march with them in the same army. What barracks
  save is taken from the rest.
- The first champion of the army that a faction starts with is its lord. Without a champion it has none.
- You can promote a champion whenever it is your turn, for nothing, but only while there is no lord.
- A champion who falls is carried off the field, barely alive, unless their side loses the battle or nobody is left. So
  a lord is only lost together with a battle.

**Open**

- How much faster a lord learns, and if their other armies need less as well.
- If a lord who still lives can be replaced, and if a promotion costs something or takes time.
- If a faction without a lord has any other disadvantage. None is agreed.

**Not built yet**: nobody can recruit a hero before there are [guilds](settlements.md#guilds). Until then only a second
champion can follow a lord, and only some maps have one.

The numbers are in `lord` of `content/base/rules.json`.

## Heroes

**Decided, not built yet**

- Endurance decides how far someone can march in a turn.
- Heroes have secondary skills, and a specialization of their own. They help in battle or on the way. Examples are
  faster marches, better scouting, or archery.

**Open**

- How endurance goes together with the rule that the slowest squad sets the pace.
- Which skills there are, and how a hero learns them.

## Towns, temples, villages and gold

**Decided**

- Every player has a capital, where they build. Other towns can be conquered, but do not grow as far. See
  [Towns](settlements.md#towns).
- What everyone starts with can be [chosen](starts.md), and a temple can be part of it. Until that is built, every player
  starts close to an occupied one and has to free it.
- Villages are worth owning. They give gold, healing, recruits and sight.
- You can use your own places wherever your armies are. Nobody is locked out of one because an army has no movement left.
- Places that were taken can have defenders. [Followers](settlements.md#garrisons) will guard them.

**Provisional**

- Everyone starts with 200 gold. What places pay and what troops need is told under [Economy](economy.md). Losing the
  capital or the temple hurts, but does not end the game.
- Each town, temple and village recruits one squad per turn for its price: one of the nine types, or a creature or
  outsider that follows the faction. [Captured towns](settlements.md#captured-towns) have their own people. The squad
  joins the army at that place or forms a new one. If the army there is full, it forms the new one on the next tile.
- Squads heal 30% instead of 15% per turn at all of these places, if they are their own.
- A garrison gathers at each of them when someone owns it, one squad per turn and for free: two squads of light infantry
  and two of archers in a capital and at a temple, one squad of archers less in a smaller town, and one of each at a
  village. It comes back after losses. It never leaves, so guards who flee from a battle are gone. All of that is only a
  stand-in until followers guard these places.
- An army at its own place and the garrison there fight side by side, even if that is more than twelve squads.
- Nobody pays or earns in the first turn, so whoever moves first gets no gold for it.

CI plays games in which the villages of one side pay nothing. That side wins clearly less often, so villages do matter.

## Buildings

**Decided**

- Garrisons grow with the buildings.
- What you buy will stand in the [districts](settlements.md#districts) of towns, and [guilds](settlements.md#guilds) will
  unlock troops. Until that is built, all nine types are open to everyone from the start.

**Provisional**

- Only towns have buildings. A town builds one level per turn, for gold, and it stands at once. Nothing destroys it:
  whoever takes the town gets its buildings too.
- There are eight buildings with three levels each, for 75, 150 and 225 gold. Walls cost 50, 100 and 150. A smaller town
  has no room for the third levels.

| Building | What every level adds |
|---|---|
| Market | 10, 15 and 20 gold per turn |
| Brewery | 10, 15 and 20 drink per turn |
| Smithy | 10, 15 and 20 armaments per turn |
| Crystal mine | 10, 15 and 20 crystal per turn |
| Barracks | one more squad that this town recruits per turn, and all squads need 15% less |
| Training ground | one level for all new squads |
| Walls | heavy infantry and armoured archers for the garrison, one squad of each |
| Mages' tower | magic that calls stronger [creatures](factions.md#troops), teaches [spells](factions.md#spells) and gives every champion 60 mana. It needs 5 crystal per turn |

- What squads save, their training and magic follow the best town of a player. A second barracks does not save anything
  again.
- The numbers are in `content/base/buildings.json`. Everyone should be able to do without one of them, but not without
  noticing. [Balance](balance.md) says how that is measured.

## Lairs and roaming creatures

**Decided**

- Lairs stay for the whole game, and no new ones appear. Some are empty at first, so that there is not too much to fear.
- Whoever beats the creatures in a lair gets its loot.
- Creatures move into an empty lair on a random day. If an army of a player is there on that day, they stay away and try
  again on another one. Nobody has to wait there all the time, and owning a lair does not keep them out.
- Creatures are weaker near the starts and stronger farther out. All who come later in the game are stronger, too.
- Now and then, creatures set out from a lair in a band. Every start has to fear about as many of them, however many
  lairs there are around it, and a large world does not fill up with them.

**Provisional**

- It takes between 1 and 40 turns until creatures move in, and follows a bell curve, so about 20 turns is most common.
- Their levels depend on how far it is from their lair to the closest start, as the crow flies. After every 10 turns,
  newcomers have one level more:

  | Tiles to the closest start | Levels at first |
  |---|---|
  | fewer than 8 | 1 |
  | 8 to 14 | 1 or 2 |
  | 15 to 21 | 2 or 3 |
  | 22 and more | 2 to 4 |

- Loot is drawn anew for them. They guard as much more gold as their levels make them worth.
- Every turn there is a chance of 10% for each start that a band sets out from one of the guarded lairs around it. A
  lair of the first tier does so from turn 5, and each further tier 5 turns later. Nobody sets out around a start while
  two bands are there, nor anywhere while there are two for every start.
- Bands move after everyone else. They attack the closest army or place that they expect to beat, if it is within two or
  three days' march, and wander about otherwise.
- Creatures that take any other place stay there as its guards. Its owner has to free it again.

So clearing the lairs near your villages keeps them safer, for a while.

## Artifacts

All of this is **provisional**, and the names are working titles.

- Every world has each artifact only once. They lie in lairs of the third and fourth tier, one in each, as long as there
  are any left. The seed decides which one is where, and nobody can tell from outside.
- Whoever clears such a lair with a champion takes the artifact. Without one it stays there until a champion comes.
- When its bearer falls, a champion of the victor takes it. If they have none it is lost, until it turns up in the next
  dangerous lair that fills again.
- One champion can carry all of them. With many more artifacts there should be a limit.

| Artifact | What it does |
|---|---|
| War Banner | 10% more damage for the whole army |
| Enchanted Armour | 60 more armour for its bearer |
| Light Boots | 200 more movement for the army, which is two tiles of open ground |
| Seeing Stone | the army sees three tiles farther |
| Healing Cup | the army heals another 10% of its health every turn |
| Mana Crystal | 80 more mana for its bearer |

Each of them does something else, so that finding one is never just more of the same. The numbers are in
`content/base/artifacts.json`.

## The computer player

All of this is **provisional**. The numbers are in `content/base/rules.json`.

- It follows the same rules as a human player, and knows only what its armies and places have seen.
- Before a game you choose how hard it is to beat. The level changes a single number, what the same places pay it: 70%
  of what they pay you when it is easy, as much on the normal level, and twice as much when it is hard. The choice and
  the menu both say so.
- First it builds the markets, breweries, smithies and crystal mines that earn their price within eight turns, the best
  bargain before the others. It leaves out those that would take longer. Then it draws lots: in seven of ten cases it
  wants a level of another building and otherwise a squad, as long as its gold lasts for ten more turns. New squads
  march to the army of their lord when the way is safe.
- When its lord falls, it promotes its strongest champion at once. Without any champion its strongest army leads, and
  without any army it buys nothing but a new one.
- An army goes for the closest fight worth taking: creatures and the guards of free places when it is twice as strong,
  armies and places of rivals when it has at least 90% of their strength. Wounds count as lost strength. Closer fights
  with creatures cost more squads than they bring.
- When its gold would not last for ten more turns, it looks for places that pay first. A full army looks for its rivals
  first, and after turn 25 every army does.
- No army ends its turn where an enemy could attack it who is at least a tenth stronger, as long as it has seen them
  since its turn began. Guards and friends on the same tile count for its own strength. If it is in such danger already,
  it withdraws to a place of its own, and without one it goes on.
- An enemy who could be at one of its places on the next turn comes first, if it can be beaten.
- It marches one tile at a time and thinks again after every step, so whatever it meets can change its plan.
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
  everyone has as much land as in a duel, which takes 64 tiles in both directions. Who you did not choose yourself joins
  by chance: first the ready-made factions, then others, each of another faith.
- **Provisional.** The hand-made map is the same for both sides: after half a turn its one half lies on the other. Before
  that, the southern start won 9 of 10 games between computer players, whoever it belonged to.
- **Provisional.** Every player gets a capital, a temple, a smaller town, a village of each kind and seven lairs, with
  the same guards and loot, at travel costs that differ by at most 25%. Danger and loot grow with distance. The temple
  can be freed on the first turn.
- **Provisional.** The rest of the land gets more lairs in the same way, until there is one for every 120 tiles of land.
  Every second one of these is empty at first.
- **Provisional.** Lairs lie on land that suits their creatures if there is some, like trolls in the hills.
- **Provisional.** Roads join all starts, so every world can be crossed on foot.

`dotnet run --project src/Covenant.Cli -c Release -- mapcheck 1000` tests a thousand seeds, and
`mapcheck 100 8` a hundred worlds for eight players.

**Wanted, not built yet** (decided): legendary creatures that can join an army.
