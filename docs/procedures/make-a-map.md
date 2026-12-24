# Make a map

Choose "Your own maps" where you start a game, and then "New map". A map begins with open grass, with a random world, or
as a copy of a map of the game. Only its size can never be changed later. An army crosses about 13 tiles of open ground
in a turn, and two players have enough room on a map that is 96 to 128 tiles wide.

1. **Paint the land.** Choose a terrain and a brush below the map, and draw with the left mouse button. The world has no
   edge: what leaves the map on one side comes back on the other. Nobody can enter the sea, and mountains are slow. Roads
   are the fastest way.
2. **Place towns, temples, villages and lairs.** Rest the mouse on a name to see what the place pays and who guards it.
   Every faction needs a town, because nobody can build anywhere else, and a temple close to its start. The people of
   a town are those of the closest start, whoever takes it ([why that matters](../design/settlements.md#captured-towns)).
3. **Place the starts.** A map needs at least two. "Another faction" puts together one of your own. Every faction starts
   once, so another click moves it. Put a start into a town, and the town belongs to that faction from the beginning,
   with its whole garrison. That works with temples and villages too, but not with lairs.
4. **Plan events**, if the map is to tell a story. Choose "Event", click on a tile, and say when it happens and what it
   does. It waits for everything that you choose, and nothing else. Players never see the sign with the "!". An event that
   "only explains the game" is for people who are new to it: the computer never gets it, and players can turn it off.
5. **Play it.** The top line says what is still missing. When nothing is, "Play" starts a game. The menu of that game
   (Esc) leads back to the editor.

A right click on a place, a start or an event changes it or takes it away. A place has a name, gold and guards, and a
start has an army. The people of a town [defend it](../design/settlements.md#home-defence) by themselves, so it needs no
guards. Guards of places that belong to nobody
[grow stronger with time](../design/world.md#lairs-and-roaming-creatures), so leave something close to a start that is
easy. Where someone starts in a town, the click means the start, and a button leads on to the town. Hold the right button
to move the map, and turn the wheel to zoom. Ctrl+Z goes back a step, Ctrl+Y forward again. An event shows its name while
the mouse points at its sign.

There is no button to save, because every change goes into a file at once. "Show the files" opens their folder. Send
such a file to a friend, who puts it into the same folder, or delete it there. A map keeps its own copy of all factions
on it, but it needs the terrains, places and units of the game, or of the mod that it was made with.

Three events to begin with:

| When | Then |
|---|---|
| An army comes within 2 steps of it | A stranger warns of the ogres, and the ogres appear |
| After that one, and they hold the village | The villagers pay 100 gold and send two squads of archers |
| Only Order, from turn 30 on | The game is lost |

[Events](../design/events.md) has the rules behind them.

Good to know:

- Both sides of a fair map find the same places at the same distance. The map "First Steps" is the same for both after
  half a turn.
- `dotnet run --project src/Covenant.Cli -c Release -- campaigns` lets the computer play all maps in
  `content/base/maps` against itself and shows who wins.
- Maps that the editor made before the grid became finer still load and can be played, and nothing in them is changed.
  But a tile is half as wide now, so they are small worlds: everything on them is twice as close, and armies see twice
  as much of them. To give such a map its old size, paint it again on a larger one.
- A map has to be at least 32 tiles wide and high. Before the grid became finer, 16 were enough for a file that somebody
  wrote by hand. The game refuses those now.
- Every start is open: before a game, players can put other people there, for themselves and for their rivals. A map with
  a story can keep a start for its own people, or for the computer.
