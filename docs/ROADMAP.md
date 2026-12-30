# Roadmap

Each step ends with a test that can fail. Open work is tracked in
[issues](https://github.com/Ensrick/heroes-of-the-covenant/issues).

| Step | Content | Done when |
|---|---|---|
| 1. Foundation | Repository, checks, empty game | A fresh clone passes `verify.ps1` |
| 2. World map | Wrapping, paths, movement, saves | Property tests show the seams do not matter |
| 3. Battles | Squads, orders, speeds, AI | No battle gets stuck in 180 fights on difficult ground |
| 4. First loop | Travel, fight, reward, return | The designer has played it |
| 5. Random maps | Generator with seeds and fairness checks | 1,000 seeds give 1,000 valid maps |
| 6. Factions | Two elements, a culture and three races make a faction | The same seeds give the same worlds and battles as before |
| 7. Troops | Nine types that everyone can recruit, charges, spears that stop them, shots that miss | Simulated armies of equal price show no type that is always or never worth it |
| 8. Strategy | Temple, buildings, recruiting, goods, spells, villages, roaming enemies, artifacts | No building or village is worthless |
| 9. Opponent | Fog, stealth, goals, difficulty without cheating | 100 full games without a crash or an illegal move |
| 10. Own factions | Choose elements, culture, races and rivals. First blends, first Elves and Dwarves | At equal price, no mix of races always wins |
| 11. Scenario editor | Paint, place, test, then events without programming | The designer builds and plays a map without touching JSON |
| 12. Dangerous land | Lairs everywhere, stronger ones farther out, bands that trouble everyone alike, small groups that are hard to see | No start is attacked much more often than others |
| 13. Large worlds | Any number of rivals, any size | A report says how long a turn takes, and how large a save is |
| 14. Towns | Capitals and smaller towns with a picture in which you build, Great Temples outside of them | Someone who has never played finds every building |
| 15. Districts and guilds | Districts with five tiers, guilds that unlock troops, captured towns that keep their own people | There is more than one good way to begin |
| 16. Blows and spells | Accuracy, parrying, armour and defence, force and poise, spells with an element and resistances against them | All prices are measured again, no unit or faith is always better, and the tests of poise show that nobody is kept from acting for long |
| 17. Followers | Fame, and followers who travel to the towns, work, join armies, guard places and eat. Villages that become towns and cities | Whoever loses the villages falls behind |
| 18. Local economies | Hamlets whose raw goods settlements work up, settlements with goods and gold of their own, food and hunger, caravans and ships, cities that draw trade | Losing one caravan does not ruin a region |
| 19. Plunder | Gold that armies loot, carry and bring home, buildings and settlements that can be torn down | Neither plundering nor keeping a town is always better |
| 20. Travellers | Mercenaries, merchants, patrols, legendary creatures | Everyone meets about as many of them |
| 21. Starting conditions | Four tiers from a lone lord to a city, points to spend, land that suits every start | In simulated games outcasts win a first settlement, and equal starts win equally often |
| 22. Heroes | Endurance, secondary skills and specializations | No skill is always or never taken |
| 23. Equipment | Starting kits, weapons that each race can use, craftsmanship, loot that fits every race, magic from an Enchanter | Armies that differ only in their weapon families win equally often |
| 24. Battlefields | The player at the bottom, fields that fit the armies, slots and reinforcements at places, armies without a limit, experience for whoever was there | A wolf den lets four in at a time, and a hundred squads can meet in the open |
| 25. Castles | Castles out in the country whose lords join you, troops that protect the land by themselves, marauders who raid it, sieges, larger castles | Whoever holds castles loses fewer places to raiders |

Steps 1 to 3 and 5 to 7 are done. Steps 4, 8, 9 and 11 are built and wait for the designer. Magic comes from the mages'
guild, so there is no separate research. Of step 10, you can put together any faction for yourself and for every rival.
All have creatures and spells, which stand in until the designer decides. Steps 12 and 13 are built, and so is step 15,
with three heroes that all factions share. The towns of step 14 have pictures in which every culture builds in its own
way, but which do not differ by faith and land yet. Step 16 is built. Of step 17, fame brings followers to the villages,
they travel to the towns, every recruit takes one, and they guard the places of their side, also where the player sends
them. The player hears what happens to them on the way and can show their ways. Everybody eats, and goes hungry without
food and gold. Followers work in the districts of towns and villages, by themselves or where the player wants them, and
a large village can become a town. Cities come later. Of step 18, there are hamlets, whose raw goods a settlement of
their owner works up. Of step 20, mercenaries and merchants visit every player in turn, and the campaigns report counts
the visits of each. Patrols and legendary creatures come later. Of step 22, champions learn six skills and each has a
specialization, and each class has abilities of its own for battles and for the map, all of which stand in until the
designer decides, whoever falls is dead, and temples bring them back. Endurance comes later. Of step 23, there is the
choice between shields and both hands, each race has weapons of its own, better ones for whole squads come from
workshops, out of lairs and from merchants, and an Enchanter puts magic into them. Step 25 is built, except for siege
equipment that does something in the battle itself. What is decided about steps 14 to 23 is told under
[Settlements](design/settlements.md), [Battles](design/battles.md#blows-and-shots),
[Economy](design/economy.md#local-economies), [Starting conditions](design/starts.md), [Equipment](design/equipment.md),
and about castles under [World](design/world.md#castles).

Later: more factions, sieges with walls to fight on, diplomacy, music, final art and final sounds. The sounds of now are
free ones that stand in for them. How windows, letters and colours look is part of the art, too. It waits for examples
from the designer, and what is there now only stands in for it.
