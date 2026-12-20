# Make a map

Choose "Your own maps" where you start a game, and then "New map". A map begins with open grass, with a random world, or
as a copy of a map of the game. Only its size can never be changed later.

1. **Paint the land.** Choose a terrain and a brush below the map, and draw with the left mouse button. The world has no
   edge: what leaves the map on one side comes back on the other. Nobody can enter the sea, and mountains are slow. Roads
   are the fastest way.
2. **Place temples, villages and lairs.** Rest the mouse on a name to see what the place pays and who guards it. Every
   faction needs a temple close to its start, because nobody can build anywhere else.
3. **Place the starts.** A map needs at least two. "Another faction" puts together one of your own. Every faction starts
   once, so another click moves it.
4. **Play it.** The top line says what is still missing. When nothing is, "Play" starts a game. The menu of that game
   (Esc) leads back to the editor.

A right click on a place or a start changes it or takes it away. A place has a name, gold and guards, and a start has an
army. Hold the right button to move the map, and turn the wheel to zoom. Ctrl+Z goes back a step, Ctrl+Y forward again.

There is no button to save, because every change goes into a file at once. "Show the files" opens their folder. Send
such a file to a friend, who puts it into the same folder, or delete it there. A map keeps its own copy of all factions
on it, but it needs the terrains, places and units of the game, or of the mod that it was made with.

Good to know:

- Both sides of a fair map find the same places at the same distance. The map "First Steps" is the same for both after
  half a turn.
- `dotnet run --project src/Covenant.Cli -c Release -- campaigns` lets the computer play all maps in
  `content/base/maps` against itself and shows who wins.
- Players can bring a faction of their own to every start, unless you say that only these people can start there. A map
  that tells the story of two peoples may want that.
