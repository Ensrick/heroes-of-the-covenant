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

Steps 1 to 3 and 5 to 7 are done. Steps 4, 8 and 11 are built and wait for the designer. Magic comes from a building, so
there is no separate research. Of step 8, renown and followers are decided but not built yet, see
[Economy](design/economy.md#renown-and-followers). Of step 9, the fog, hidden rangers, difficulty levels and a computer
player that explores are built. Still missing: the computer does not plan the defence of its own places. Of step 10, you
can put together any faction and choose a rival. Blends have no spells, creatures or troops of their own yet, because
the designer decides about them.

Later: more factions, [local trade](design/economy.md#local-trade), sieges, diplomacy, final art, sound and music.
