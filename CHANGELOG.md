# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com). Versions follow [SemVer](https://semver.org). Saves
and maps carry their own format versions.

## Unreleased

### Changed

- A pack can limit which race families players and rivals can choose when starting a campaign. Existing factions in saved games keep their races.
- The larger circle now calls living armour in place of marble guardians.
- Random worlds are larger: 192 tiles instead of 128 in both directions for two players, and in the same proportion
  for more of them. Castles stand out in the country. In two to four of them near every capital a lord lives in peace,
  and joins you with everybody who defends the castle once you have cleared the lairs around it and hold its hamlets
  and villages. Eight to sixteen others lie farther out, and marauders hold them. Six squads of riders in each of your
  castles protect its land by themselves: they ride against enemies whom they can beat, win back what you have lost
  there, and go home again. Marauders send raiders from theirs, who pillage hamlets and villages, and sometimes raze
  those where little is left. Whoever beats them on their way home gets the gold that they carry. When you take a
  place, you can keep, pillage or raze it. A castle has to be besieged: an army beside it has siege equipment built,
  and can attack once that is ready. Lords reward you with gold or with weapons and armour for the lairs that you
  clear in their land, when an army of yours comes back to them. A castle of yours can become larger twice, with more
  squads who defend it and who ride out.
- Computers take their turns several times faster in large worlds. They still decide the same.
- The leaders of armies are half as large on the map, so that they no longer look like giants beside towns and villages.
- With the largest text on a low screen, the list of buildings in a town begins with the name of the building that a goal
  leads to. Before, the name was cut off if somebody with a long title made the card higher than the list.
- The plate at the end of a way to a fight begins with who should win, like "Probably a defeat", and then says what that
  costs. The strength of both sides stands below, because the larger number does not always win.
- Followers with nothing to do go by themselves to the closest town or village that has work for them, before they go on
  guard. The computer counts on it, so it builds in its villages, too. New followers that cannot be spread evenly come
  first to a village that you let grow, and a village that was only called after its kind is no longer called a village
  once it has become a town.
- The computer calls creatures and heroes as often for a people of several races as for one of a single race. Before,
  far more of those who joined a mixed people were conventional troops. Once a computer has three buildings of its own
  branch, it wants nothing but creatures in half of its purchases, so rivals bring about four of them instead of one.
- Where one of several buildings is enough, like any workshop for the Enchanter, the explanation says which others would
  do, and one that is under way already counts. Games from before the workshops say in one sentence what has become of
  their smiths and of their temple.
- An army that drives another one away stands still until its next turn. Before, it could attack again at once, and the
  second time nobody got away, so a retreat only put off the end.
- In the top line, whatever is left over every turn is green, whatever is missing is red, and gold has the colour of gold.
- Orders in battle show on the ground: where squads go, whom they attack or cast a spell on, and who holds their place.
  Each new one is answered where it was given. H tells the selected squads to hold.
- The view of a battle closes in on the fight by itself, and stays for a moment after the last blow to show how it ended.
- Blows, parries, falls, arrows and spells can be seen in battle. Arrows that miss stay in the ground, and a spell says
  what it has done. While it is aimed, one sees how far it reaches and whom.
- A game ends with a picture: whoever rules now stands in front of their castle among their cheering people, and the
  lords who have lost lie on the ground.
- Each of the 36 faiths has a colour of its own and says what it is about. Before, many of them wore nearly the same mix.
  The lord and the heroes of a people look like its first race: those of dwarves are short, broad and bearded.
- The window before a game shows your people: your lord and your first army in front of a castle of your culture, and the
  creatures that can join you. What they and your spells do stands beside the mouse, and the window says which spells hurt
  your troops more or less. Whom you meet is one line, with the lists for your rivals behind a button.
- The first fights of a game are no longer nearly the same. There are eight more kinds of lairs, from a goblin camp to a
  ring of stones where giants live, and most places have one of several groups of guards. Every start has the same ones.
- Every spell looks like its element: light, wild lightning, thorns, smoke, flames, rocks, ice or a storm. The buttons
  show a sign of it, too.
- A frame and a line of text say that a battle is paused, and why it has stopped by itself at the first blow.
- The game opens with its name and all choices on the left of a world that drifts by, instead of a list in a window.
  "Continue" goes on with the game that was saved last. The options and the controls are there, too.
- One window asks for everything before a game, instead of up to five questions one after the other. Faith, races and
  culture are lists, for you and for each of your rivals, so that each of the 108 factions can meet any other, on maps
  too. "Any" leaves a choice to luck, and "Surprise me" chooses for you. The game remembers what you chose the last time.
- Windows have more room around their text and buttons, and the game is darker behind them. The answer that Enter gives
  has a bright frame, and Back and Quit are small and in the last row. Before a battle, after it, at an event and before
  a turn ends, the window stands at one side and leaves in sight what it is about.
- The question before a turn ends is shorter. S, or the new button below the army, tells an army to stay where it is, so
  that nobody asks about it.
- Unseen land lies under banks of mist instead of darkness, and land out of sight is pale instead of dark. Hills are round
  and green, a few high mountains stand among many low ones, meadows and seas have lighter and darker parts, coasts and
  roads bend, and a battlefield ends in stones and tall grass instead of a line.
- Celtic, Norse and medieval European villages and towns look different, on the map and from the inside. A place keeps the
  houses of the faction that started closest to it.
- F1 shows what every key and mouse button does, on the world map and in battle. The menu has it too.
- Windows and bars have a frame of bronze, and headings and the names of places a typeface of their own.
- The engine and a small open set of content stay under MIT. The content of the finished game will not be open, and is
  not in this repository. See [what is open and what is not](docs/licensing.md).
- Builds bring the licences of Godot and .NET.
- A Great Temple recruits only magical creatures, no soldiers and no heroes. They come once a town of its owner has a
  circle for them. The computer recruits there only after its towns and villages.
- On the world map a left click only selects, and a right-click shows the path and goes. Before, a left click did both.
- Space ends the turn, and Enter still does. The game asks first while an army can still move, which can be turned off in
  the new options of the menu.
- The map shows land, buildings and figures instead of coloured tiles, boxes and round signs: woods, hills, mountains,
  shores and roads, towns with walls, and armies as their leader beside a flag with the number of squads. Armies walk to
  their goal, and the view follows those that you send.
- The tiles of the world are half as wide, so armies march, stop and turn more finely. Distances, sights and the time that
  a way takes stay as they were. Saves of earlier versions do not open any more. Maps that their editor made still open,
  but have ways half as long ([what to do](docs/procedures/make-a-map.md)). A content pack with land or rules of its own
  needs [new numbers](docs/procedures/make-a-pack.md#how-far-things-are).
- The wheel zooms on small maps on large screens too, and thin lines stay whole when the map is far away.
- Battles run at 1x instead of 2x unless the player changes it, and everybody has half as much health again, so there is
  time to follow them and to give orders. Spells, charges and the spears against them grew with it.
- Lakes and seas have no islands or ponds of a single tile.
- Behind the first menu a random world drifts by.
- Battles are seen from the same angle as the world map. Figures stand, walk, strike, shoot, reel and fall instead of
  being round signs with letters. The view can be moved and zoomed, and shows everybody until it is.
- Around a battlefield lies what the map shows there: woods, hills, mountains, lakes and roads. The place that is attacked
  stands beside the field, on the side of those who defend it.
- The game starts on the full screen, as a window without a frame. On screens with many lines, text and buttons are
  larger until the player chooses a size.
- Recruits, guards and followers of a town are on the town screen itself. A strip below the picture shows recruits, work
  or guards, and the picture stays in sight. A click recruits, lets a guard join the army or sets followers on guard,
  without a question in between. The small Recruit and Followers buttons there are gone. Those on the world map stay.
- Whoever can join right now comes first among the recruits. The rules of recruiting, work and guards show while the mouse
  rests on the button of each part, and no longer stand above the choices. Long explanations have several short lines.
- A town shows a picture of itself instead of rows of small squares: a lot for every district inside of the walls, with
  buildings that grow in number and size, stakes where something can be built, and the followers and guards who are
  there. A click on it opens a district.
- That picture shows the whole town at once: the guilds on large lots in front, a paved street from the gate to the well
  and the keep, and houses that become more with the followers. Ropes stand only where a click builds right now. The first
  click on such a plot says what it costs, and the second builds. The mouse on a plot lights up its button in the list.
  Neither the price nor a tower hides the name of a district as long as there is room beside it.
- The buttons of whatever can be built, recruited, hired or bought show by their colours if that is possible now, waits
  for gold or another turn, or needs a building first. What stands already has a check mark.
- Whoever can be recruited, hired, set on guard or made a lord is shown on the button.
- Gold, goods, fame, followers and guards have a sign each. The panel of a place shows with them what it pays and who
  guards it, with a card for every guard. Only news is told in words, and the rest explains itself under the mouse.
- The squads of an army are cards with a figure, bars for health and mana, the number of figures and their level,
  instead of lines of text. A click on a card leaves the squad behind, as the box in front of it did.
- On the world map the name of a place stands on a banner in the colour of its owner, instead of in a red frame wherever
  somebody guards it. One to three swords beside the name say how strong the guards are for your army. The panel of the
  place says it in numbers, and "guarded" or "unguarded" instead of "free to take".
- The path of an army is a line of dots in front of the buildings, with the number of the turn wherever a turn ends. At
  the goal stands how long it takes, whom the army joins, or how strong both sides are. A right-click where nobody can
  go is answered there too.
- Armies walk slowly enough to follow them with the eyes, and the view goes with those that you send. The window with a
  battle or an event waits until they have arrived. Any order ends the walk at once, also that of others in their turn.
- Whatever the mouse points at on the world map lights up and says how strong those are who hold it, and the pointer
  shows whether a right-click there means a fight, a walk or nothing.
- Buttons have a fill and a frame that show on every background. They light up under the mouse, are blue while they are
  chosen, and dark when they cannot be used, and more of them say why.

- The computer sends a guard to each of its places that has none.
- Explanations no longer open under the mouse near the bottom of the screen, where they swallowed the next click. Where
  large text leaves no other place for a long one, a click goes through it to whatever lies below.
- Districts make gold and goods only as far as followers work there, up to 25 in each. A content pack with buildings or
  towns of its own needs [new numbers](docs/procedures/make-a-pack.md#who-works). Saves of earlier versions do not open.
- The list at the left always says how the game is won, as the first of its goals: to find a rival, with a click that
  shows land nobody has seen, and then which town to take, with its strength and that of your army. With several rivals
  it says how many are left. An army of a rival in sight comes before everything else, and without a weaker place around
  there is one to grow strong for.
- The list and the window for recruits say what a Great Temple pays and what its creatures wait for. Once the temple is
  free, a new goal leads to the buildings that call the first of them, and opens the town where they can be built.
- "First Steps" begins with one click, as Order against Chaos, and explains the game: seven short texts, each at the
  moment when it is of use, say what to do next and with which button of the mouse. Enter passes over them, one click
  turns them off, and the options turn them on again. "First Steps with other factions" leads to the window with every
  faction.
- The explanations of gold and goods in the top line say that armies away from your places need more, and how much gold
  and goods that is for the armies that you have.
- The card of every building in a town says in one short line what it does for you: whom it trains, with a picture, what
  it brings now and with every new worker, or what else comes with it. What cannot be built yet can be read, too. A town
  opens on the district whose next building brings the most, and explanations open beside the cards instead of on top of
  them. The card also says when nobody would join in that town, or when another town gives you the same already.
- The card of every recruit says in a few words what the troops are good for, like "Shoots far, weak hand to hand". The
  explanation begins with the same words, and says which numbers are for each figure. The game finds the words by
  itself, so they hold for the units of content packs, too. What a squad needs of each good moved from the card to the
  explanation.
- The switch that decides if followers go to work and on guard by themselves shows its state now, and says that it is the
  same for all places. The explanation of fame has three lines now. A town whose people do not join says why,
  and what it is still good for. On the map, what is known about a way of followers lies on a plate at its own arrow, or a
  thin line leads back to it.
- The explanations in a town, for recruits, for work and for sending followers are shorter and use plainer words.
- The ground of a battlefield shows where it is: tilled strips and a fence at a village, paving and broken columns at a
  temple, a road and cobbles before a town, bones and bare earth at a lair, rails at a mine, and leaves, puddles, stones
  or sand where the map shows woods, marshes, hills or water. Two places of the same kind look a little different.
- People who fight each other are drawn a little farther apart than they stand, so that one does not hide the other. The
  rings of bandits and creatures are broken, so that they are not taken for those of a player.
- The cards of the squads in a battle are as large as there is room: at both ends of the orders, or above them when the
  text is large. Where they lie on top of each other, levels, numbers and orders stay in sight.
- The swords beside the name of a place say how a battle there should end, instead of how strong the guards are: one for a
  victory that costs little, two if it costs much or can go either way, and three for a defeat. Before, two swords stood
  for anything from a sure victory to the loss of the whole army.
- Captains order a retreat from a battle that is as good as lost, in automatic battles and against you, so one lost battle
  does not cost the whole army and the lord any more. Wounded champions leave first. Nobody orders it while you lead your
  own side, and a line over the field says when a side gives up.
- You can read during a game who somebody is: a click on the name of your people in the top line shows your creatures,
  spells and customs, and a button at a place of a rival shows theirs. A library says what each of its spells does, and
  while a spell is aimed in battle, its target says whether these people suffer more or less from its element.
- The names of places lie in front of armies, whose flags rise above them. With large text the marks on the small map no
  longer hide the land. The top line shows a single number for each good, the buttons of spells show their sign above
  their name, large creatures keep their arms, and many short texts say more plainly what they mean.
- Rivals bring troops that fit their people. A computer player mostly buys the troops of its own branch, and Norse people
  go for infantry and medieval Europeans for riders more often than others. Some hunt for you much sooner than others, and
  they attack lairs that are more of a challenge.
- A computer player whose towns all hate it builds what calls creatures to its temple, and no guilds for troops who would
  never join it.
- The list of what to do also warns when a rival could attack one of your armies, not only your places. News says who
  took a place from you.
- Rivals on the easy level only attack who is clearly weaker than they are.
- Squads of a rival that find no room in its largest army gather at home before they set out, instead of wandering the
  world one by one. Nobody joins it any more where its full army comes to fetch an artifact.
- Games end sooner once they are decided. A rival who has lost every town goes for one with all that is left, instead of
  running from place to place, and rivals take towns before villages. When only an army is left of a rival, the line that
  says how to win names it, and a click shows it.
- What extends a market, a brewery, a smithy or a temple is worth its price now. These buildings cost a third less, and
  the drink, weapons, crystals and food that they add are twice as much. The mint costs 200 gold instead of 225.
- The wilderness stays dangerous. Guards of places that belong to nobody, and creatures in lairs, gain a level after
  every 8 turns until somebody beats them. In the more dangerous lairs another squad joins them each time, and their
  gold grows as well. So late in a game there is still somebody who is a match for your main army. The panel of a place
  and the page "How to play" say so, and a place that you have not seen for a while says that its guards are probably
  stronger now. Rivals no longer wait until they are twice as strong as such guards.
- A squad that you send at somebody no longer runs past others who strike at it: it fights them first, and then goes on.
  Squads that you send out together stay together until an enemy is near. After a spell, a champion goes on with what
  you told them before.
- In battle the computer keeps its squads together instead of sending them in one after the other, and defenders let you
  come, unless you shoot farther or more than they do.
- Archers cost less, and light cavalry and heavy infantry more, because an army that stays together is hard to shoot
  down piece by piece. Some creatures cost more or less, too. Armoured archers strike less hard hand to hand and shoot a
  little harder, and more than half of the spells do a little more or less for the same mana. Heavy infantry and light
  cavalry need one more armament every turn.
- The strength of an army also counts the mana that it has left and what the artifacts and skills of its champions do in
  battle, for you and for the computer. So it says more truly who will win. The window before a battle tells who carries
  an artifact, and the list of what to do how strong a rival in sight will be once their mana is back.
- Rivals fill their largest army to ten squads before they build anything that does not soon pay for itself, at the start
  and after a defeat. Until now they drew lots from the first turn on, and much of their gold went into guilds while
  their army was small. Once their own branch stands, they look for creatures more often.
- On the easy level, places pay a rival 40% of what they pay you, no longer 70%.
- Riders of medieval Europeans have 4 more armour instead of 6, so that heavy infantry has the most in every faction.
- Light infantry has 4% less health and does 3% less damage. It was worth more than it costs, above all with shields.
  The spell Shield costs 65 mana instead of 70.
- With large text, the words at the mouse over the map no longer go behind the list of what is left to do or any other
  panel. Where there is no room beside the tile, they go where the least of them is covered.
- Your army and End turn are at the bottom right now, with End turn in the corner, and the place that you have selected is
  at the bottom left.
- The window before a battle says where it is and who defends the place, and the panels that you cannot use meanwhile
  make room for it. The question before a turn ends names everything that is still open, not only the armies.
- The list at the left tells until when mercenaries and merchants stay, and how to get a new lord when yours has
  fallen. With large text it shows the first thing that is left to do, too.
- A click on the dark card of a recruit leads to the building that they need, or to the one that has to stand first. A
  card says what a squad costs every turn on the march, so that number no longer changes when your army leaves the town.
- Towns also count the guards who are on their way, and say how many workers are missing. Followers who would be lost to
  you are marked in red, and the window after a battle shows how much strength it cost.
- The options show how everything is set. The explanation of a squad opens beside the panel of its army, and the words
  above squads in a battle stand on dark plates, out of the way of banners and of each other.
- A crowd no longer pushes a lone fighter across the field. Whoever comes makes room for whoever stands and fights, and
  only somebody much heavier shoulders others aside. A fighter among many enemies gives ground step by step. Friends who
  find no room in a fight walk around those who fight, or wait behind them, and no longer stand inside of each other.
- Celtic troops do 5% more damage instead of 6%, so that no culture is better than the others.
- The computer chooses better whom it fights. It no longer runs after riders whom it cannot catch, and goes for squads
  that are hurt, alone or dangerous, together and by way of an open wing. One squad stays with its archers while your
  riders are near them. Mounted archers only ride away from those who come for them. Not all captains fight alike, so
  the next battle may go differently. The same holds for your squads when you leave them to "Automatic".
- Prices follow how much squads are worth against captains who choose. Whoever is tough and slow is left for last now,
  so walking trees, ogres, cave trolls and marble guardians cost less, and lions, fire hounds, wolves, giants, skeletons
  and living armour a little less. Light cavalry, heavy infantry, goblins, wolf riders and water horses cost a little
  more. All spells keep their mana, and many of them do more or less for it: Bind takes a tenth of the damage of a squad
  instead of more than half.
- Every build keeps its .NET files beside the program, so two builds can run at the same time. Before, all of them shared
  one folder, and a build that started could delete files of another one that ran.
- A saved game no longer gets lost when another one takes its place, or when a new build cannot read it. The game keeps
  copies of the last five in the folder `older` beside the saves, and also copies both saves when a new build starts for
  the first time. `covenant save <file>` checks if a save can be loaded and played on.
- The game keeps the logs of its last 20 starts as `game.log`, apart from the logs of tests that run in Godot itself.
- Every unit now has a chance of its own to land a critical hit, with blows and with shots: 5% for soldiers in rows, 10
  to 15% for hunters and duellists, 25% for the rogue and 2% for giants. A critical hit does three times the damage
  instead of 175%, and everybody sees the damage in gold above the victim and hears a louder blow. All other hits
  do a little less, so that on average everybody is as strong as before. The number stands in the window of the unit.
  Units of a content pack can say `criticalChance`. Without it they have the usual 5%, and their hits do 6% more on
  average than before, unless their attacks are lowered, too. Charges and spells are no longer critical, so theirs do
  4% less, unless they are raised.
- The first fights are a threat. The guards of a Great Temple and of the lairs of the second tier are mixed now, like a
  ghost with skeletons or an ogre with goblins and archers, and worth about half of the army that you begin with. Your
  captains still win there and lose a fifth of their strength, but whoever runs at them without a plan loses twice as
  much. Hamlets, villages and the smallest lairs stay as easy as they were.
- One dangerous lair with a rich loot now lies close to every start, about two thirds as strong as your first army.
  Lairs of the second and third tier hold a little more gold.
- Guards of nobody gain a level every 6 turns instead of every 8, and those far away from every start begin with a higher
  one.
- Your captains no longer say as if they knew it what a battle costs. They name what can go wrong too, like "some losses,
  with bad luck a whole squad" or "1 to 3 of 5 squads lost", and one sword stands only for a victory that stays cheap
  even then. If half of all blows miss somebody there, like a ghost, one line says so.
- On the easy level, places pay a rival 30% of what they pay you, no longer 40%, because all of this made the game harder.
- Where the largest text leaves no room for it, the window before a battle no longer says what its buttons do. They say it
  themselves when the mouse rests on them.
- Giants, fire giants, trolls, ogres, marble guardians and walking trees hit everybody in front of them with one swing and
  throw them away from it. When lighter enemies crowd around one of them, it leans into them for a moment and crashes
  through, until spears or a body as heavy as its own stop it. An order to walk somewhere makes it break out that way. A
  giant holds its own against three squads of light troops now. Heavy infantry, many archers, or riders and infantry
  together still bring it down. These creatures cost more gold and crystal, and their lairs count as stronger. Captains
  keep light troops away from them while they have other enemies.
- Everybody who was on the field learns from a battle, whatever they did there, in equal shares. A few squads still
  learn faster than many, but all together learn more, the more of them there are. A champion alone now learns less than
  half of what they did, and still more than twice as much as each of six squads. What the fallen would have learned is
  lost. The window after a battle says how many shared the experience, and each card what its squad got and still needs.
- Armies have no largest size any more. What limits them is what their squads eat and cost. Recruits, mercenaries and
  freed prisoners always join the army at their place, and two armies can always become one.
- Large battles take the computer far less time.
- Mercenaries and merchants stay longer, and the longer the more people live at the place: 4 turns in a small village, 7
  in a town with 100 followers and up to 12 in a city, instead of 3 everywhere. They spend much less of their time on
  the road. When you have hired a whole band, another one sets out from far away.
- Every building takes turns: small upgrades 1 or 2, the first of a district 3 to 5, large upgrades 6, and the last of
  every branch 8 to 10. You pay when one begins, and can have as many under way as you have the gold for, in towns and
  villages. Before, a place built one thing per turn, and it stood at once. A village takes 12 turns to become a town.
- Computer players count the turns until something stands, have several buildings under way, and keep enough gold for
  food meanwhile. Once their army is large, they build what pays later, too.
- What the cards of troops say they are good for no longer depends on creatures that only live in lairs, however many a
  pack adds. Several units that share a name are counted together, and a creature that gets another name while a game
  runs is not told of as the first of its kind again.
- You begin every battle at the lower end of the field, also when somebody attacks you. The enemy stands at the upper
  right, at the upper left or straight above you, whichever is closest to where they stood on the world map. A place that
  you attack is behind its defenders, and one that you defend is beside the field, where it hides nobody.
- Battles begin closer. You see both armies from the start, and the first lines meet after four or five seconds instead
  of nine to twelve. The field is as large as the armies need, with room at both wings and behind them. Before, forty
  squads had to stand on top of each other.
- Fair Wind gives 17 armour instead of 14, because a shorter way makes its speed worth less. Shelter gives 26 instead of
  31. Storm hurts by 1,950 instead of 2,080, Fire Burst by 3,200 instead of 3,320, Rot by 1,200 instead of 1,040 and
  Wither by 2,600 instead of 2,440. Roots takes 36 armour instead of 30, and Harden gives 115 instead of 105. Heavy
  infantry costs 300 gold instead of 315, and unicorns 350 instead of 320.
- Two of the four groups who can guard a Great Temple are a little stronger, because armies that begin closer together
  forgive more.
- The shield of a squad that holds its place always stands right above its banner, and never on another one.
- At places, only so many squads of each side fight at once, and the field is only as large as they need: 4 in the
  smallest lairs, 6 to 12 in larger ones, at hamlets, villages and temples, 20 in towns and 30 in capitals. The others
  wait. When a squad has fallen or left, the next one of the army comes in over its own edge of the field, for both
  sides, and joins its friends. If everybody retreats, nobody else comes in. The map and the window before a battle say
  how many fight at once, who begins and who waits, and a line above the cards says how many still wait and who is next.
  Computer players let their strongest squads stand first, and know that those who wait count for less.
- A start on a map can have the troops of a race by name, like Elven Archers, whoever leads. Before, such a map only began
  if Humans did.
- With large text, an explanation that would be higher than the screen has longer lines. Before, its beginning lay above
  the edge. One that is only too high for the room above the mouse has shorter ones, and opens beside it.
- A pack can make the squads of a type smaller. In a game from before, such a squad keeps its healthiest figures, and what
  the others had heals them. Before, it kept all of them, and its card could say 6 of 5.
- With the largest text the window that recruits Dwarves no longer reaches beyond the screen. The names of the troops
  are a little smaller there.
- The dead stay where they fell for as long as one sees the battlefield, whole and to be recognized. They are a fifth
  darker than the living, no longer more than half. With pictures out of a content pack, a body no longer changes into
  something else for a moment when the view comes back to it after a while, in a battle of many kinds of units. And
  whoever falls no longer slips behind others while they still stand, if the pack does not say when a body hits the
  ground.
- Villages, towns and capitals are hard to take. A village of nobody is held by about four times as many bandits or
  creatures as before, and the first army only beats the closest one for sure. In exchange a capital begins with 14
  followers instead of 6. Computers gather up to 14 squads in one army, no longer 12, so that they can still take towns,
  and on the easy level fewer people defend theirs.
- The list at the left names the village with the weakest defenders instead of the closest one, and only says that you
  should take it once your captains are sure to win there.
- Better weapons and armour no longer come from one smith who does everything. The smithing district only makes
  armaments now, and its buildings are called Smithy, Forges and Great forge. In a game that you go on with, whoever had
  smiths gets a Weaponsmith and an Armourer of the same step for nothing, with the halls that they need, and the line at
  the top says so once. Those of a village move to the largest town of the same player. Squads keep what they carry.
- What a squad carries has a number for each kind of things: weapons, armour, bows and arrows. A step makes more of a
  difference than before: 15% more damage of blows, 10 more armour, 8 more hits in 100 shots with 10% more range, or 15%
  more damage of shots with a quarter more of them. A set out of a lair or from a merchant is as good in everything that
  its squad uses, and whoever puts it on keeps what was better. Nobody pays for armour beyond 100.
- The strength of an army counts each kind of better things for what it does for that squad: a better aim is worth nothing
  to a rider, and a better knife little to an archer.
- For packs: `crafts` in a building says how much better things of each kind are made there, instead of `craft`, and
  every kind has its own `price` under `steps` in `rules.json`, instead of one `stepPrice`. A pack with the older words
  is refused.
- In the report about handicaps, the player who finds no sets, or frees no captives, really finds none again. Since
  battles have reserves, that player got them all the same.
- Before a game the explanations of the lists of races say which forms one gets with the chosen faith and culture.
- The temples of the three cultures look different from each other: a large tree in a ring of stones, a wooden hall with
  three roofs above each other, and a house in front of a tall tower. The houses of medieval Europeans show their beams.
  Ghosts hang above the ground without legs, demons have wings and a tail, and boars have a snout.
- The normal level is softer: places pay your rivals 55% of what they pay you, and eight tenths of the usual defenders
  stand up there. Whoever wants rivals who have the same as they do takes the new level "Even".
- Whoever falls in battle is dead, heroes too, also when you win. After a victory, everybody who went down has a chance to
  be only injured and to live: a champion 25% on level 1 and 1% more with every level, a whole squad 30% and 2% more with
  every level, never more than 75%. Before, a champion always lived if their side won. The window after a battle begins
  with the heroes who are dead and says what brings them back.
- Temples bring back champions who are dead, and healers only heal. The first temple of a town and the Great Temple do it
  for everybody who shares the faith of its people, for the same price as before. Nobody has to carry them there. Their
  artifacts are not lost and come back with them, if your side held the field. The explanation of a Great Temple says it.
  While a rogue's damage at their place is not repaired, temples and workshops help nobody.
- A champion who is hurt badly goes back behind the others of their side when captains lead them, as long as those win
  alone as well. They still use the abilities that help others. Whoever leads by hand decides that alone.
- Sky Bolt, Flame and Fire Burst cost 55 mana instead of 60, and Storm 105 instead of 110, because what they did was not
  worth that much.
- Where a race has forms, one reads before a game which of its troops come in which form, like "Low Stilter: light
  infantry and archers. All others are plain Stilter troops." Before, it only named the forms. And what the text about a
  faction says about marching and natural armour now names only the troops of whom it is true.
- A pack can make its troops weaker. In a game from before, nobody keeps more health than a rested one has now. Before,
  such squads had too much until somebody hurt them.
- Only mages cast spells now. Captains, warlords, warriors and rogues have no mana any more, in games that you play now
  too, and a window says so once when you load one. They have abilities instead. The first army has no caster, so a mage
  from the mages' guild is worth more, and that guild says when nobody of yours casts yet. The strength of an army counts
  abilities as it counted the mana.
- The switch Cast Alone is called Act Alone. It is for abilities too, and the next battle begins with what you chose
  last. Captains who take over use everything all the same, unless you turned it off in that battle.
- Soothe heals 2,500 instead of 2,200. A mage without a library casts the one spell that the realm knows three times, and
  healing the same squads again helped less than what others cast.
- While the game put together a list, a card or a window, the engine could lose a part that it had just been given. That
  left errors in the log, and in a test that forces it the game crashed. It keeps every part now.
- On the map of the world, the same mountain, hill or tree always stands in front of the one beside it. Before, that could
  change with every way on which the view came there.
- Words above squads never lie on each other any more. In a crowd, squads beside each other share a word that says the
  same about them, and what is left without a place waits until there is room or the mouse rests on that squad. Whatever
  belongs to the squad under the mouse always shows, and so does who is dead or injured. After that come selected squads
  and champions. The damage of a critical hit makes room when words get to it, instead of being cut by them.
- While squads are selected in a battle, the mouse marks the enemy whom a right-click attacks, also where one of your
  own stands in front of them. Before, it marked your own squad there. While nobody is selected, it marks the squad that
  a left-click selects.
- With large text, the open list at the left has more room beside the card of a town, and all of its lines are there at
  once. Before, one saw two of them and had to click for the rest. The card leaves out the pictures of the defenders as
  long as the list needs their room.
- Your rivals finish what they begin. A small army of theirs finds out early where others live. They come to a town, a
  village or a temple with more than stands there, and attack an army only when they are at least as strong. They go for a
  town before they follow an army that they cannot catch. The longer they have waited, the less it takes for them to
  come. Whoever finds your town too well defended remembers it, grows stronger elsewhere and comes back. Between two
  computers 7 of 100 games are still open on turn 60 instead of 17. How hard each level is has not changed.
- After somebody had taken a town, the map could slide away behind the window about the battle without end. It shows the
  town beside the window now.
- The game starts quickly with packs that have thousands of pictures, also when nobody has played for a while. Before,
  that could take most of a minute. It opens a pressed picture only when it shows it. If the pictures of a pack lie on a
  disk that is gone, it says so.
- Where the leading race of a faction shows only pictures of its own, the game draws its champions too, as people of that
  race. Before, they wore the pictures of others, only made larger or smaller. A pack can have pictures for the
  champions of one race, like `base:dwarf-captain`. A `race` or `people` in the file of a unit, which never did
  anything, is a mistake now.
- A mage costs 450 gold instead of 225. The spells come to every battle for nothing, so whoever began with the mages'
  tower won about 80 of 100 games between computers. Now it is about 60, like the stables.
- Computers of a people with outsiders, like the goblins of Chaos, call as many heroes as others do. Goblins used to come
  instead of them, which cost those peoples 7 of 100 games.
- Hamlets pay from the moment you hold them. Flour, grapes and ore that nobody can work up yet are sold raw, for half of
  what the goods made of them would bring, and all hamlets make about twice as much as before. So fields bring 7 gold
  per turn at first, a pasture 8, a vineyard 9 and a mine 14, and with the right building they are always worth more.
  The panel of a hamlet says both, also for one that you do not hold yet. In games that you play now, hamlets simply pay
  more from the next turn on.
- If the maps of a pack lie on a disk that is not there any more, the game names the folder and lets you try again. Before,
  it failed without a word about why.
- The computer leads large battles better. Its archers shoot at whom they can reach instead of walking to somebody better,
  its squads leave their line before they are shot at, and its rogues hide in time for the first blows. The same goes for
  your captains.
- Six spells became stronger, because they were not worth their mana any more since captains lead better. Swift Wind,
  Rush and Kindle add more damage, Fair Wind gives more armour, Boulder hits harder, and so does Sky Bolt, but for 65 mana
  instead of 55. Fire Burst became a little weaker, because whoever has it was ahead of all others.
- Temples no longer consecrate weapons and armour. An Enchanter in the guild of the mages does it now, kind by kind, and
  the word for it is "enchanted" everywhere. In a game that you play now, whoever had such a temple gets the Enchanter for
  nothing, with all that it needs, and is told so once. All squads keep what they have, and temples still make crystal
  and bring back the dead.
- Magic in weapons and armour does three times as much with every step: 12% more damage of a faith instead of 4%, and 15%
  less harm from spells instead of 5%. The same goes for enchanted sets, and for what squads have already. Merchants ask
  10 gold more for every step of magic in a set, instead of 5.
- Villages, temples and other places of random worlds no longer stand in water, or right at a shore where there is other
  room for them. One village in twenty did. Fishing huts and sunken crypts still belong there. The same seed gives another
  world than before, and saved games keep theirs.
- Where no hamlet lies close to the starts of a random world, each player finds a third weak lair instead.
- In a town whose people do not join you, the button for recruits no longer says that one is left.
- The text about a people of a pack says when its troops are faster or slower in battle. The card of a creature that
  nobody can recruit no longer says that recruiting it takes no follower.
- The picture of a town has room for more districts, in one more row at the back. The name of the chosen district goes on
  in a second line where one is too short.
- Libraries and mages' towers teach the mages who come from their town, and no longer every mage of the realm. A mage comes
  from the town that recruited them, learns what is built there later, and forgets nothing if the town is lost. Whoever
  joins elsewhere takes the first town of yours in which they end a turn. In a saved game everybody keeps what they know.
- The card of a mage says how many spells they know and which town teaches them. The computer recruits its mages where its
  libraries are, and builds no second set of them.
- The computer sends its cavalry around both wings at your archers when nobody of yours can catch it and others keep your
  line busy. Its mounted archers shoot at archers first meanwhile. When your cavalry sets out like that, its infantry
  turns back to its archers. So a wall of heavy infantry with armoured archers behind it is no longer nearly unbeatable.
  Your captains do the same in automatic battles, for squads that you leave to them, and in what they expect of a battle.
- Heavy cavalry costs 410 gold instead of 400, because it is worth more like that. Living armours cost 260 instead of 285
  and one crystal less in every turn, and walking trees 220 instead of 240 and one crystal less.
- Quake hurts a little more, and Bind takes 15% of the damage of a squad instead of 10%.
- Hide of a rogue and Ward of a mage add a little more to the strength of an army that the map shows.
- Armoured archers have 2,500 health instead of 3,000 and shoot harder, with 260 instead of 236, for the same price. An
  army of nobody else has a clear answer now: light cavalry. Armoured archers in a saved game have the new numbers, too.
- Riders of the elves strike 15% harder when they charge. Quake is cast faster and hurts a little less, and Fear takes 55%
  of the damage of a squad instead of 50%.
- A click on a card in the recruit tab of a town now shows all about the squad in a panel over the picture of the town:
  large, seen from the front and breathing, with its text, numbers, price and upkeep. The button there recruits, and says
  what is missing if you cannot. A double click on a card recruits at once. The window of a temple and the one on the map
  have the same panel. Enter recruits, the arrow keys go through the cards, and Escape or "Back" closes it.

### Added

- A pack can take away what an earlier one tells of a squad: a record in `lore.json` with neither a title nor a text.
- A pack can show a place with a picture on the world map, in the editor and behind the first menu. It can have moving
  parts, belong to one culture or to certain terrains, and grow with the buildings of the place. If it says how fine it
  is, everything on the map has the same scale. Without a picture the game draws the place as before.
- Random worlds have rivers: water one tile wide that runs from the hills to the next lake or sea. Crossing one takes as
  long as any other shallow water.
- A pack can say on which side the roads come to a capital, and where in its picture the gate is. The road ends there.
- A pack can say how much ground belongs to a place. Random worlds keep it free, so that a farm has room to grow.
- A pack can keep a culture for later with `"later": true`. Nobody can choose it and no rival has it, but games that
  already run with it go on. Maps and ready-made factions that name it begin with the first culture that is open.
- Packs can paint the campaign map with ground textures by starting faith. The land blends between regions.
  A sandy strand leads into passable water and a rock ledge marks water that blocks movement.
- A place of a rival that you no longer see says which army stood there when you last looked, and on which turn. Before,
  the plate at the mouse could say that nobody guards it.
- The game remembers every hero whom you lose, with their level and skills, so that a temple can bring them back for the
  price of a new one and 100 gold for each level above the first. A lord comes back as a hero, whom you can promote if you
  have no lord. Whoever comes back stays there until your next turn, and the list at the left says what is still missing
  for it. That works for games that you play now, too, for everybody who falls from this build on.
- Hamlets: fields with a mill, pastures, fishing huts, vineyards and mines around every start, under weak guards. Their
  flour, grapes and ore go to the closest settlement of whoever holds them, where a town counts for three times as much as
  a village. There they become food, drink, gold, armaments and crystal once the building for it stands. The panel of a
  hamlet says where that is, and what is missing. Villages make a little less of their own good in return.
- Creatures for all 36 faiths and all three cultures, one from each circle of the mages' guild: boars and giants for the
  Celts, and for the faiths ghosts, skeletons, demons, walking trees, sun riders, water horses, water spirits, wild
  hunters, fire hounds, fire giants, living armour and valkyries beside the marble guardians and the ogres. Some of them
  only come in the culture whose tales know them. Goblins and wolf riders also join some blends of Chaos.
- A list at the left of the world map says what has happened since the last turn, what is left to do in this one, and what
  is worth doing next: armies that can move, places that can build or recruit, the closest temple and village, and places
  that are weaker than the army. A click goes there, and a right-click puts news away. Once nothing is left to do, the
  button that ends the turn has a bright frame.
- The panel of an army says whose it is, and shows its strength, how many tiles it can still march, and from how far away
  others notice it.
- The game saves itself when a turn begins and ends, and when the player quits, closes the window or begins another
  game, in a file of its own beside the one that F5 writes. "Save and quit" in the menu says so if that does not work.
  In a battle the menu says from when the last save is.
- In a battle every squad of both sides has a card above the orders, with its health, its mana, how many are left and
  what it has been told. Squads can be selected, attacked and aimed at there. One bar for each hurt squad takes the
  place of one above every head, and gold and goods make room for the hints.
- Followers work in the districts of towns: where something is short, and then where they bring the most gold. On the
  screen of a town you can decide how many work in each. Only those who are left over go on guard by themselves. Whoever
  sends all followers themselves also decides who works.
- Villages have work for followers too: they can build the first building of every industry, with room for 10 in each, and
  whoever works there stays. Tell a village to grow and nobody leaves it. With 100 followers and 1,000 gold it becomes a
  town. Saves of earlier versions do not open any more.
- Food, the cheapest good. Followers and troops eat every turn, capitals, towns and villages make some, and a new district
  makes more: a market, bakers and a granary. Whoever has neither food nor gold for it loses followers, and their soldiers
  lose health. The game warns before the turn ends. A content pack with rules, places or units of its own needs
  [new numbers](docs/procedures/make-a-pack.md#who-eats).
- Content packs can have pictures for their units: sheets with eight views of every motion, which the game shows in
  battles and gives the colour of the side. Cards, buttons, the guards of towns and the leaders of armies on the world
  map show them too. A command presses them into a quarter of the memory. A unit can look different in every culture,
  and dwarves and elves borrow the pictures of humans in their own size until they have others. See [how to make
  them](docs/procedures/make-a-pack.md#pictures-for-a-unit).
- Before a battle the window shows both sides as cards, and after it who has fallen, who is hurt and who gained a level.
- A small map of the whole world in the corner. It shows places and armies in their colours and frames what is on the
  screen, and a click goes there.
- Sounds for buttons, orders, news, marches and battles, and for the land around. They come from a free collection and can
  be made louder and quieter in the options. The game is silent while another program is in front. A content pack can
  bring its own.
- A world map that wraps around in both directions, with a path preview and a second click to go.
- Armies whose goal is farther than one turn keep it marked and march on by themselves when the turn ends. They never
  begin a battle that way, and stop when they meet something.
- A double click on a town or a village of your own enters it.
- The mouse at an edge of the screen moves the view of the world. It stays inside of the game, in a window as well as on
  a full screen, until a menu or a message opens or the player switches to another program. The options can turn that off.
- Battles in real time with pause, from 0.5x to 10x speed, with box selection, orders to hold or retreat, and limited
  shots.
- Automatic battles that follow exactly the same rules and give the same experience.
- Charges: riders gather momentum, ride through whoever is in the way and knock them down, until they are stopped.
  Spearmen who stand ready stop them at once.
- Blows and shots that can miss.
- A `look` for every unit in the content files, from which the game draws its figures, and a `shape` for land,
  places and districts.
- Shooters told to fight hand to hand keep their shots until they are told to shoot again: Swap Weapons in battle, or F.
- Square buttons right above the orders of a battle for everything that the selected squads can do: Swap Weapons (F),
  and the spells of a selected caster (1 to 9). While the mouse rests on one, it explains itself, with its key in
  yellow. Spells are cast by a caster who is selected, and the top bar says how until the spell is given or put away.
  The notes of a squad at the bottom of the field show above it, where the buttons cannot cover them.
- Troops of human size all reach as far, except light infantry with its spears.
- The choice to lead your own defence when a computer player attacks you.
- Experience, levels without an upper limit, loot, saving, and healing for armies and the guards of sites alike.
- Lairs all over the world, some of them empty at first. Creatures are stronger the farther out they live and the later
  they come, and guard more gold then. Their bands trouble all players alike.
- Fog: you only see what is close to your armies and places, and remember the rest as you last saw it. An army stops
  when it meets something that you did not know of. The fewer squads an army has, the closer others have to be to see
  it, and rangers hide from everyone who is not very close to them.
- A first computer opponent, whose moves the camera follows as far as you see them. It explores, expands, recruits
  and builds up before it hunts for you. It avoids stronger enemies and protects its places. It knows no more than you
  would in its place.
- Three levels of difficulty. They change what the same places pay to your rivals, and nothing else.
- Factions made of two elements, a culture and three race picks. Squads of mixed factions learn more slowly, heroes do
  not.
- Factions of your own: any two elements, a culture and three races, against a ready-made rival in a random world. The
  game remembers the last one.
- Spells for all 36 faiths, six for each: one from the start, two with the library, two with the larger library and one
  with the great library. Life heals and holds enemies in roots, Death withers and frightens, Earth is slow and hard,
  Air fast and far, Fire hurts most, and Water heals, slows and chills. A faith of two elements has spells of both.
  All of them stand in until the designer decides. A content pack with spells of its own needs [a small
  change](docs/procedures/make-a-pack.md#who-knows-a-spell).
- Three races that fight differently: elves strike fast and shoot far, dwarves are slow, hard and tough, and humans are in
  between. A faction recruits the troops of all its races. The first one leads its army and guards its places.
- Cultures change a little of how troops fight: those of the Celts are fast and fierce with less armour, the infantry of
  the Norse hits harder, and medieval European riders have better armour. A second pick of the same race makes its
  troops better at what they are good at, and a third one even more. The window in which you put together a faction says
  how much. Content packs can give [customs](docs/procedures/make-a-pack.md#what-cultures-and-races-change) to theirs.
- Nine troop types for every faction: light infantry, skirmishers and heavy infantry, light cavalry, mounted archers and
  heavy cavalry, archers, armoured archers and rangers. Simulated battles set their prices.
- Capitals, in which everyone starts, smaller towns to conquer, temples and villages. They pay gold and goods, recruit
  troops or creatures, heal them faster and gather a garrison for whoever owns them. The garrison fights beside an army
  that stands there. Every game starts close to an occupied temple.
- Captured towns keep their own people. The faiths of both decide if recruits cost more, now and every turn, or if nobody
  joins.
- Recruiting, and an economy of gold and four goods. Squads need food, drink, armaments and crystal every turn. What is
  left over is sold, for less and less, and what is missing is bought, for more and more. Without enough gold nobody
  heals.
- Districts and guilds in towns: 40 buildings in nine districts, from tier 1 to 5. Guilds unlock the troops that a town
  recruits, and every branch of them can come first. The treasury, provisions, brewing, smithing and the temple pay gold
  and goods, the garrison holds more guards, and two buildings in each guild train recruits. Whoever takes the town gets
  them. A smaller town has no room for tiers 4 and 5. Villages recruit what the towns of their owner unlock, and temples
  the creatures among them.
- Heroes of the guilds, as working titles: the warrior, the rogue and the mage. Any building of a guild lets its hero
  join, and a hero who stays in a town gives the recruits of their guild one more level. A computer player without a
  lord recruits a hero and promotes them.
- A town screen: a picture of the town, and a panel at the side that buys the buildings of the chosen district.
- Resistance: every spell has an element, and each element of a faith gives its people 10% against itself and 10% less
  against its opposite. It takes its share away from the damage of a spell and from the time that a weakening spell
  lasts. Armour no longer helps against spells.
- Champions and heroes parry or dodge some of the blows and shots that would land on them, never more than 60%. The
  mage costs 225 instead of 250.
- Armour never takes away more than half of the damage: 100 points halve it, and more helps no more.
- Defence and offence: the large creatures take less damage from weapons, and only the defence above the offence of a
  weapon counts. Heavy infantry, heavy cavalry and the large creatures go through some of it, and spells ignore it. The
  marble guardian costs 270 instead of 235, the ogre 260 instead of 235 and the cave troll 285 instead of 260.
- Force and poise: every unit has a mass, and every hit compares its force with the poise of the figure it lands on.
  The more the force exceeds the poise, the worse it gets, from a light stagger to a flight through the air. A heavy
  stagger, a throw, a fall and a parry that can be seen interrupt an attack, but nobody can be kept from acting for
  long. Charges throw and knock down by force and poise instead of toughness.
- The computer buys buildings for troops in only one branch per campaign, which makes it much stronger.
- Followers: every settlement has some, and only its owner knows how many. Fame from towns, temples and villages brings
  new ones to the villages every turn, and from there they travel to the closest town. Every squad and hero that is
  recruited takes one, except the creatures of the circles. Some of the followers of a conquered place flee to their
  side. The top line shows fame.
- Guards are followers, one squad each, as far as a place has room. At the end of a turn followers with nothing to do
  set out to guard their town, and those that towns have left go to places without a guild. A squad that falls takes its
  follower along. Guards need a tenth of what an army needs, and the garrison district gives room instead of free squads.
- Followers sent by hand: the player sends followers of a place to live at or guard another place of theirs, or away to
  a place of others, and can turn off where followers go at the end of the turn. A guard joins the army at its place
  for the price of a recruit. Saves have format 21.
- Armies that stay at a town, village or Great Temple of their own need half as much, and its panel says so.
- Followers on their way: the player hears when their followers arrive, flee, go on or are lost, and W or the Ways
  button shows on the map where they are going, how many, as whom they come to guard and when they arrive.
- Mercenaries and merchants visit every player in turn. Mercenaries can be hired without a follower, merchants sell an
  artifact or better trade for a while, and the computer uses them too. Saves have format 22.
- Merchants carry at most half of the artifacts when they set out, so that the lairs keep the others in worlds for many
  players.
- Mercenaries and merchants walk the map, along the cheapest way to the place that they visit next, and arrive in the
  time that chance gave them. Whoever sees their tile sees them, as a soldier for a band and somebody with a sack for a
  merchant, and learns which they are from a click or the mouse. Only the owner of the place where they stay knows more.
  Saves have format 23.
- F11 or Alt+Enter switches between window and full screen, and the game remembers it.
- Creatures to recruit. The circles of the mages' guild call them, and faith and culture decide who comes. Goblins and
  wolf riders serve Chaos with the barracks and the stables.
- Spells: champions hurt, heal, strengthen and weaken squads with the mana they get back every turn. Both faiths have six
  spells. The libraries of the mages' guild teach all but the first, and the tower and the larger libraries give more
  mana.
- Six artifacts, hidden in the most dangerous lairs. Champions carry them, and take them from champions they beat.
- Lords, who learn faster, need nothing and lead squads who need less. When a lord falls, the game goes on and another
  champion can take their place. A champion who falls survives, unless their side loses the battle.
- Defeat: you are in the game as long as you have an army, or a town whose people would join you.
- Armies can flee from a battle, but only once between two turns of their own.
- Several armies: Tab selects the next one, a right-click on another army joins it. Squads that you click on stay
  behind when their army marches. P opens the next place of your own, wherever the armies are.
- Lairs that fill again after a while, and bands of creatures that set out from them and raid armies and villages.
- Champions, outsiders, creatures that guard the sites, and one hand-made map.
- Random worlds from a seed, with the same towns, temples, villages and lairs at similar distances for everyone. Up to
  seven rivals can be there, and the world grows with them.
- A map editor: paint the land, place towns, temples, villages, lairs and starts, choose their guards and armies, and
  play the map at once. Every change is saved, and maps are plain files that can be shared.
- Events on maps: when an army comes close, a turn begins, a place is taken or a lord falls, something happens. It can be
  a message, gold, troops, creatures, new land on the map, or the end of the game. A journal keeps what happened to you.
- Content packs: the game loads every pack in its folder `content`. A pack adds units, factions, spells, places and maps,
  or replaces them, without any code.
- What a squad can do, in words, when the mouse rests on it in an army or among the recruits.
- Clear messages for content, maps and saves that are damaged or do not fit together.
- Events that only explain the game: the computer never gets them, no army stops for them, and players can turn them off.
  Every event can also wait until any place of a kind belongs to the player, like any village.
- One page "How to play", which F1 leads to.
- A small banner above every squad in a battle, in the colour of its side and cut as its culture likes it. A crown marks a
  lord and a star every other champion. A click on a banner means its squad.
- Captains play a battle ahead before anybody goes into it. The plate under the mouse, the one at the goal of a path, the
  list of what is worth doing and the window before a battle say what they expect: who wins, about how many squads that
  costs or how many would get away, and whether the lord could fall.
- The window after a battle says first what was won or lost: a place and what it brings per turn, and who got away with
  how much. After a defeat it says what to do now. A place that is taken without a fight is told in the same words.
- The window before a battle says if you can order a retreat during the fight, and where your army goes then.
- Random worlds have one of six kinds of land: mixed land, open plains, deep woods, highlands, coasts or wetlands. You
  choose it or leave it to luck, and the first line of a game names it. In a duel the way to your rival is not always
  equally long any more.
- Every game writes a chronicle: towns and temples taken and lost, lords who fell, rivals out of the game, the first
  champion and the first creatures who joined you, villages that became towns, and the largest battles with what both
  sides lost. It tells only what you knew at the time. Saves from before still open, and their chronicle begins where
  they go on.
- The menu always has a journal. It tells the chronicle by turns, the last one first, beside the stories of a map, and a
  click on a line shows on the map where it was.
- The last window of a game says below its picture how many turns it took, how many battles you won and lost, how many
  places you held, how strong your strongest army was, and what will be remembered. After a defeat it says what decided
  it. From there you can read the journal, or look at the whole world without anything hidden.
- The creatures of a strong lair now and then hold a squad or a champion captive, who joins whoever beats them.
- Your champions cast spells by themselves while you lead a battle, as well as your captains would. What you tell them
  comes first. The switch Cast Alone beside their spells, or C, turns that off and on.
- Squads can advance: a right-click on the ground towards an enemy sends them there, and they fight whoever is closest
  on the way. Away from the enemy, or with Ctrl held down, they only walk. A sign beside the mouse shows which it will
  be, and the ground shows an advance as an orange row of arrowheads.
- A report measures how far simple ways to lead a battle by hand get against the computer.
- When you attack and then only wait, a line over the field warns you before the battle ends undecided, and the window
  after it says why nobody has won.
- Whoever puts a faction together chooses how its infantry fights. Shields give 20 more armour, and blows do 15% less
  damage. With both hands it hits harder. The window before a game says so, the explanation of every squad tells what it
  carries, and maps, saves and the editor keep the choice. Order has shields, and Chaos fights with both hands.
- One sees in battle, on the cards and before a game what everybody carries. Shields have the shape of the culture, and
  whoever fights with both hands has a great weapon that rises above the heads. Dwarves fight with axes, shoot with
  crossbows and throw small axes, and elves have pointed ears and long fair hair. Lords and heroes carry what their
  infantry carries. Packs can say which weapons their races use, and what the shields of a culture look like. Cards
  that lie on each other in battle still show every weapon and shield.
- Packs can have different pictures of the same unit for those with shields, for those who fight with both hands and for
  each weapon, also those for shots and throws.
- When an army that you have sent comes to a place, the map says so, and what can be done there. Where a merchant or
  mercenaries stay, their window opens by itself. The list at the left tells which armies have come to a place by
  themselves.
- Champions learn a skill with every new level: Fighting, Archery, Protection, Logistics, Scouting or Healing. The list at
  the left and a plus on the card say who can choose, and the choice can wait. Of each skill, only the best in an army
  counts. Every champion also has a specialization, one of the six, which they know from the day they join and can take
  one rank further. The computer chooses too. Saves from before still open, and their champions choose now what they
  could have learned until then.
- The game has an icon, and a sign that shows while it opens a saved game or makes a world. Large content packs are read
  in less than a quarter of the time, and content that has been read once is not read again until the game ends.
- When another program moves the window while the game fills the screen, all of it still shows, and going back to a
  window gives it the usual frame.
- Lairs can hold weapons and armour for a whole squad, +1 to +3. Each step gives 5% more damage and 5 more armour, and the
  strongest lairs hold the best. The squad that gains the most puts them on when the turn ends. One click gives them to
  another one, in the window after the battle or from the list at the left. Cards show the +1 to +3, and from +2 on the
  edges of weapons and shields are gilt.
- Smiths equip an army that stands at their place: a smithy makes weapons and armour up to +1, weaponsmiths up to +2 and
  armourers up to +3. The button Equip shows what everybody gets for how much gold, and one click equips the whole army.
  Infantry can change to shields or to both hands there. Whoever is equipped stays for the rest of the turn.
- Merchants sell weapons and armour for a whole squad, too: +1 at first, +2 from turn 12 on and +3 from turn 24 on, for
  25 gold a step. The window says who in the army there would take them.
- A button at the upper right opens the menu with saving, options and help. A ring on the map marks the place of which
  an explanation speaks.
- You arrange the order of your army: drag the card of a squad to another place, or right-click on it and click on the
  place. A click with Shift leaves behind everybody up to the last squad that you clicked, or takes them along. Large
  armies scroll, on the map, in windows and in battle, so that every card stays as large as it was.
- Temples consecrate weapons and armour of an army that stands at their place: a town temple up to +1, shrines up to +2
  and magic workshops up to +3. With each step weapons do 2% more damage of each element of the faith, and spells hurt the
  squad 5% less. The button Equip asks smiths and temple together, and one card says what both do for a squad. A second
  number on the cards of squads shows it. One in four sets out of lairs and from merchants is consecrated as well.
- A report measures how fast armies of all sizes gain levels, alone in the wilderness and in whole games, and whether any
  trick is faster.
- Your armies can hire mercenaries and buy from merchants on the road, for the same prices as at a place. Right-click
  them to see the way, and again to go: the window opens as soon as your army stands beside them. If they walk on, your
  army goes after them as long as you see them. A click on them says what it takes, and the list at the left tells which
  of your armies stand with somebody. Computer players deal with whomever they pass, too.
- Everything that is being built says how long it still takes: in the town, in its picture, and in the list on the map for
  all your places. The news say when it stands, and a click on them leads there. Another click on a building under way
  calls it off. In the same turn all of the gold comes back, and later half of it.
- A record of a pack can be like another one with `like`, and then it only writes what is different: a new creature that
  is a stronger boar, or a lair of the open set with one more group of guards. `validate` prints what each new one keeps.
- `covenant lairs` tells whoever makes a pack if a group of guards is too strong, if a lair never turns up in random
  worlds, and if every start still has weak and dangerous places. `covenant fights` and `covenant starts` take packs, too.
- For packs: a race can stand in for another one under faiths with certain elements, or beside it. The lists before a game
  and in the editor always show who is there. A race can have squads of another size and other numbers for single types of
  troops, and its people another word, text and colours under each faith. The open set has no such race.
- `covenant prices` measures what single units are worth, also those of packs, and marks who is far from the price.
- For packs: a culture can have a people of its own. A race can stand in for another one in certain cultures, with or
  without certain elements, and with exceptions. The lists before a game and in the editor follow the culture as well, and
  the explanation of the list of cultures names the races of each. A game that runs already keeps its races, even if a
  pack changes later where they stand in. `covenant offers` lists whom every faith and culture can recruit, with numbers.
  The open set has no such race.
- For packs: a race can march farther or less far on the map, charge harder or softer, and wear more or less armour. It
  can have armour by nature, too, on top of what it wears. All of it holds for the whole race or for single types of
  troops. A race can also resist spells of single elements by nature, on top of what its faith and consecrated armour
  give. Cards and the text about a faction tell the player. The open set has no such race.
- `covenant match` lets two peoples of your choice play whole games against each other, twice in every world with
  swapped places, and reports how they do in short, middling and long games. `covenant match every` lets every faith
  play once in every culture, saves and loads each game on the way, and fails when anything goes wrong.
- `covenant wars` watches games between two computers, or between a beginner and a computer, turn by turn. It lists those
  that nobody has won by turn 60, and writes down what both sides had, wanted and did in them.
- `covenant units` tells what each kind of unit does for its gold in whole games between computers: who is recruited, what
  they do and lose in battle, and how often somebody wins who never pays for one of them.
- Open the list of cultures before a game and rest the mouse on one of them: it says what that culture is good at.
- For packs: names can have letters of any language. Every list that you read has them beside the plain letters, so
  Öremarsh comes where Oremarsh would. The explanation of the list of cultures stays short with many of them, because
  those with the same races share a line. `validate` refuses accents that are signs of their own, and the self-test
  names letters that the typefaces of the game lack. It also passes with a pack that gives cultures other names. The
  lists before a game are as wide as long names of races and cultures need, and the page about a people scrolls where
  large text leaves too little room. While the ways of followers show, a long note about new guards makes room for an
  army beside the place.
- For packs: a kind of lair can say how many squads of creatures it has room for, with `most`. Nobody joins them beyond
  that, and with room for one no band sets out from there. `covenant lairs` prints how many can live at every place, and
  what they are worth after turn 40. The open set has no such lair.
- For packs: a race can have a form of a type of troops that only some faiths and cultures get, with a name, numbers and
  a size of the squad of its own. The text about a faction names them. One entry can describe several types at once, and
  a single figure can be up to eight times as strong or as heavy as that of the type. The open set has no such form.
- A pack can say more about what has to stand before a building: a main building for which its whole district waits, and
  buildings of any branch in the same town, also one of several. An order that cannot be carried out says what is missing.
- The guilds of the warriors and the thieves begin with a guildhall, like that of the mages with its tower. It brings the
  hero of the guild, and everything else there waits for it. Both stand in every capital and town from the beginning. A
  village that has grown into a town builds them, for 50 gold in 3 turns each. In a game that you go on with they stand
  wherever something needs them, and nobody pays for them.
- The game refuses a pack with a building that does nothing and that nothing needs, or with a guild that needs a building
  in which followers work.
- The dark card of a building names what can be built first, and its explanation the whole way there, with the gold and
  the turns of every step and of all together. A click on it makes it your goal: from then on a line in the list on the
  map names the next step and leads to it, until the building stands. A saved game keeps the goal, and rivals do not
  know of it. A right-click on the line or another click on the card puts it away.
- The news of a finished building say who can join now and what can be built from now on.
- Healers, a building of the mages' guild that needs only the tower: 75 gold, 4 turns and 2 crystal per turn. Once a turn
  they give an army at their place 30% of its health at once, for a tenth of what the wounds are worth. Whoever is
  healed stays there until your next turn, and rivals use healers too.
- For packs: a race can carry the elements of its faith in it, as `gift`. Its blows, throws and shots do a small share of
  extra damage of each of them, like consecrated weapons, and the strength on the map counts it. A race can also learn
  more slowly than others, as `learning`: its squads keep a smaller share of their experience, and what they miss goes
  to nobody. Cards and the text about a faction say both, and the window after a battle names everybody who has learned
  another amount than most. `covenant offers` has a column for each. The open set has no such race.
- Everybody whom you meet has a name and a line, like "Wolf pack: strength 230" and what you see or hear of them: in a
  lair, at a place that nobody owns, in a band, and in a lair that is empty now. A band is of the same kind as its lair,
  also in saved games. Saves of today keep working. Whoever you can recruit, hire or free has a line, too.
- When your turn begins, the list at the left and the message say which bands of creatures have come into sight. A click
  leads there.
- For packs: `themes.json` names those who live in lairs and march in bands, and `recruits.json` has lines for whoever
  joins, also for single cultures, races and faiths. A theme can give one lair of a random world a name of its own.
  `covenant words` lists everybody without words of their own. The words of the open set are plain ones.
- With the largest text the explanation of whoever can be recruited has fewer lines, so that it fits beside the mouse.
- People defend the place where they live: 9 squads in a village, 10 in a smaller town and 12 in a capital, from the
  first turn on, for you, for your rivals and in towns of nobody. They cost nothing, take no follower and never leave.
  Guards and armies come on top. Whoever falls comes back squad by squad, later for a new ruler than for the old one, and
  with time all of them gain levels. The panel of a place says how many defend it, who they are and when the next ones
  come, and warns you when a place that you have not seen for a while is probably stronger now. Games that you play now
  get them, too.
- Packs can say of a culture, an artifact, a spell or better things how often shots hit, how hard they hit, and how many
  somebody brings to a battle.
- Four workshops in the guilds of a town make things better for the squads of an army that stands there. The Armourer
  makes better armour for all troops, the Weaponsmith better weapons for blows, also for archers. For whoever shoots or
  throws, the Bowyer makes for a better aim and more range, and the Fletcher for more arrows that hit harder, and those
  two cost less. Each has three steps, uses up some armaments every turn, and never needs a building of an industry.
- The guildhalls of the warriors and the thieves have a second and a third rank. The workshops need them, and each rank
  brings 1 fame.
- The computer builds workshops for an army of eight squads and more when they are worth their price for it, and equips
  the squads that wait at home, too. Nobody of its armies gets better things of a kind that costs more than it helps.
- For packs: pictures can be for squads whose armour is made at least so well, so that a squad looks better once it is.
  Its cards, the map, the battle and the windows of merchants and workshops all show it.
- For packs: a creature can take better weapons and armour, if its record says so. In the open set none does.
- The window that equips an army has a button for each workshop of the place and for its temple. All of them work at
  first, and whoever wants to spend less leaves some of them out.
- In the picture of a town a larger guildhall or workshop stands on the plot of the smaller one. The news of a workshop
  say what it makes better.
- The reports about campaigns say which workshops players have when, what they are paid for, and how games go without each
  of them.
- `covenant prices` tells what a unit gains by better weapons, armour, bows or arrows, like `bow=2`, and the reports about
  campaigns can play with other numbers of the equipment, like `with:steps.bow.price=200`.
- A pack can say that a race has joined another one. Saved games, maps and remembered choices with the old race go on
  with the new one, and every squad gets the form that its faith and culture have.
- A form of a race can resist elements, carry its faith and learn at a pace of its own. The texts say which troops of the
  race that is about.
- When a champion or a whole squad goes down in battle, a word over them and their card say what has become of them:
  "Dead" or "Injured: lives if you win". For champions the line at the top says it as well. The explanation of every squad
  has its chance to be only injured.
- The chronicle tells which of your champions fell and which came back.
- For packs: `bringsBack` says which buildings and places bring back champions who are dead, and `injuries` in the rules
  who lives how often. A pack with healers and without such a building is refused, and `healersAfter` is called
  `templeAfter` now.
- The report `fallen` counts who is dead and who only injured after battles, and which levels everybody reaches.
- Packs can say how a culture builds and dresses, put together from a few parts: roofs, walls, posts, fences, keeps and
  temples, caps, helmets, clothes and shields, each with colours of its own. A culture can look different under some
  faiths. Races and creatures can have wings, snouts, tails, hooves and more, and there are birds, dragons and serpents.
  A culture or a race can ask to be drawn rather than to show the pictures of others.
- Champions have abilities for battles. Captains, warlords and warriors let the squads around them stand together
  against charges and heavy blows, strike harder and at several enemies at once, and lead from the front: whoever fights
  beside them does more damage. Rogues hide, and strike hard at whom they choose. Mages ward the squads around them
  against shots and spells. What is used with a button or a digit is there once in every battle. Your captains and your
  rivals use all of it as well.
- An army with a rogue is seen from half as far on the map, but always from two tiles away.
- Mages heal the wounded of their army with the mana that they have left when your next turn begins.
- Rogues steal gold from places of rivals and from lairs, and damage places so that they make nothing but food for two
  turns, nobody joins there, and whatever is being built there stands two turns later. A button on the panel of a place
  within two tiles sends them, and a window says how likely it works. Whoever is caught loses half of their health.
  Afterwards that realm is on watch for three turns. Your rivals do it as well.
- Content packs can give the land around the homes of a culture, or of one of its sides, colours of its own, so that
  everybody sees whose land it is. The land of two homes that are close to each other goes over into each other.
- When a rider falls to somebody of about normal size, the mount often lives and wanders off the field. It is in nobody's
  way.
- A race can have riders who are one with their mount, so that it never goes on alone.
- A pack can bring pictures of a mount without its rider.
- Content packs can have somebody whose shots are of an element, so that only resistance helps against them, and shots
  that burst where they come down and hit everybody of the enemy around. Such shots go where most enemies stand
  together, but nobody counts on whoever hides there. The ward of a mage helps against all of it. A large creature with
  a few of them throws until somebody has reached it, and then fights hand to hand. A pack can also have pictures of
  what flies, which leaves the hand that throws it. Pictures for better armour need none of their own for that. Nobody
  in the open set does any of this. `covenant giants` takes the folders of packs too, to measure them.
- Content packs can have creatures with a breath, which hurts everybody in a long strip in front of them once, friends
  too. They draw breath first, so others can get away or stop them, and they need a long pause after it. Armour does not
  help, but resistance and the ward of a mage do. A large creature can also have several blows that come in turn, like
  two wide swipes that throw people and a bite that hurts more. Nobody in the open set does any of this. One sees
  such a creature draw breath, and then it burns wherever it hurts somebody and for as long as it does. A text says how
  many have fallen or are hurt and how many of them were friends, and the card says what helps against it. Pictures of a
  pack can have a motion for the breath, with the place of the mouth, and one for each of the blows.
  `covenant giants 400 breath` measures it.
- A pack can bring pictures that show only whoever leads a player, while other champions of the same kind beside them
  look as usual. The game shows them wherever it shows a lord, and in the last picture of a game. That one now shows
  everybody in the pictures of a pack.
- An Enchanter in the guild of the mages puts magic into weapons, armour, bows and arrows of an army that stands there, up
  to +3. Weapons do more damage of the faith with blows, bows and arrows with shots, and armour spares harm from spells.
  It enchants each kind only as often as the workshop for that kind has steps in the same town, and cards say so. A squad
  pays for each kind that it uses, so infantry pays less than it did in a temple.
- The mages' tower has a second and a third rank, for the Enchanter. Each brings 1 fame.
- The computer builds an Enchanter when that is worth more to its army than another workshop.
- For packs: `blessing` in the rules has numbers for each kind of things, and `enchants` in the record of a building makes
  an Enchanter of it. A pack with the old words is refused and told which one nobody knows any more.
- The reports about campaigns say who has an Enchanter when, what it is paid for, and how games go without one, or with
  somebody who always wants one. The balance report measures each kind of enchanted things for itself.
- A Tavern in the guild of the thieves, in three steps. Mercenaries and merchants who visit you come to it, and tell what
  they saw on the way: places and armies of others, and on which turn that was. The second step keeps them 3 turns
  longer, and the third one brings another squad of mercenaries to hire. It takes no visit from anybody else.
- Intelligence in the guild of the thieves, in three steps. Its spies warn of armies of rivals that could reach the town
  within 2 turns, then guess how strong they are, and then show what stands in places near by. The list at the left and
  the panel of the town name whoever comes. Nobody tells of those who hide, like rangers and rogues.
- The computer builds a Tavern when none of its followers is left who could join, because mercenaries need none.
- For packs: `hosts` in the record of a building makes a tavern of it, `spies` gives it spies, and `spies` in the rules
  says how far they reach. The reports `handicaps` and `buildings` have rows about both.
- A district that the warriors and the mages build together, once both guilds have their second rank. Behind its Monument
  stand elite barracks and magic stables, in three steps each, and every step brings one elite squad: the Elite Guard,
  Axeman and Breaker, and the Light, Medium and Heavy Magic Rider. They are few, strong and dear, and need no hero. No
  industry has to stand for them. The cards of both guilds say what opens the district. Among the recruits of a town they
  are on show after a click on "Elite squads".
- For packs: `replaces` puts a unit in the place of another one for the factions that it `follows`, `elite` marks troops
  that come on top of the ordinary ones, and `shines` in a look lets weapons shine in the colour of the faith.
- The report `elites` says how elite squads do against ordinary troops for the same gold and in the same number, and with
  numbers like `base:mages-tower-2.stands=1` simulated games begin with a building.
- The report `armytable` lets fifteen armies for the same gold fight each other in three sizes, with champions and without,
  and says who has an answer to whom and which mixture nobody can beat. With `search` it looks for the best answer among
  495 armies. The reports `plans`, `riders`, `flanks` and `leaders` say why: what somebody wins who leads the riders by
  hand, what captains tell them, when it pays to ride around the wings, and what champions change.
- A district that the thieves and the mages build together, with a Shared hall and an elite range in three steps. They
  bring the Elite Archer, who shoots far and hits often, the Elite Hunter, who is as hard to see as rangers, and the
  Elite Marksman, whose heavy shots go through the tough hide of large creatures. A town with all three guilds can have
  both districts. The report `elites` also measures armies with many shooters, with and without infantry in front of
  them.
- A scrying chamber in the district of the thieves and the mages, in three steps. The town shows a spot of your choice up
  to 40 tiles away until your turn ends, with the places and armies there: once every 3 turns, then every 2, then every
  turn. Click on "Scry" in the town or its panel, and then on the map. The list at the left says once when a town is
  ready. Whoever hides, like rangers and rogues, stays hidden, and the rival is not told. The computer does not use it.
- For packs: `title.png` in the folder of a pack is the name of the game on the first screen.
- For packs: `scries` in the record of a building gives it that, and `scrying` in the rules says how far it reaches.
  `plume` in a look puts a plume on a head or a helmet, as the Elite Archer has it now. In the report `beginner` the
  beginner uses the chamber, and not with `scrying=off`.
- Cards of shooters say when their shots are very heavy, or when they hardly ever miss. So the Elite Archer and the Elite
  Marksman do not read the same any more.
- Schools: champions study skills there, on top of those that they choose at a new level. Each guild can build one in
  three steps: a Military academy, a Rogues' school and a Mages' school. Send a champion of that guild to the town and
  click on "Study". A rank costs gold and takes four turns, in which they stay in the town and defend it. The others can
  march without them, and the game asks before somebody breaks it off. The third step teaches the last rank of what is
  taught there, also to those whose specialization is something else. Mages can learn Concentration there, which gives
  them more mana. The list at the left says who could study where they are, and who has learned something. Computers use
  schools too.
- For packs: `studies` and `masters` in the record of a building make a school of it, `studies` in the rules has its
  prices and turns, `guild` in the record of a champion says whose school takes them in, and `schoolOnly` marks a skill
  that nobody can choose at a new level. The parts `studies` and `schools` of the report `skills` say how much champions
  study and what a school is worth.
- Every troop, elite squad, champion, mercenary and magical creature has a short text now, and so has every race.
- Peoples can have their own names for their squads. The Celtic people of Earth and Water in the open set are an example:
  their archers are called Rain Archers. The name stands wherever the game speaks of the squad, with its kind beside it
  where that matters. Recruits and guards from a town that you have taken keep the name that their own people give them.
  That holds for new weapons, what a squad has learned, the wait for the first creature, and the armies in the window
  before a game, too.
- A double click on a squad of your army, or on one that defends a place, shows all about it in the same panel.
- For packs: `lore.json` and the files in the folder `lore` have titles and texts of squads, for a unit, a race, a
  culture, a faith, or several of them. The closest record counts.
- For packs: `portrait` in a record of `sprites.json` is a large picture for the panel, on one sheet with its own speed
  and scale. The game reads it when somebody looks at the squad. Without one the usual picture is enlarged.
