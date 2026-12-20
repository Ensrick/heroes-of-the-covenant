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
| 6. Strategy | Temple, towns, recruiting, research, spells, villages, roaming enemies | No building or village is worthless |
| 7. Opponent | Fog, goals, difficulty without cheating | 100 full games without a crash or an illegal move |
| 8. Scenario editor | Paint, place, test, then events without programming | The designer builds and plays a map without touching JSON |

Steps 1 to 3 and 5 are done. Step 4 is built and waits for the designer. Step 7 completes the prototype.
Later: the other six faiths, sieges, stealth, diplomacy, final art, sound and music.
