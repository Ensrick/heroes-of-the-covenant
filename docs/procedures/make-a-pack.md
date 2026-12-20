# Make a content pack

A pack is a folder of JSON files. It adds units, factions, spells, places, maps and more to the open set, or replaces
what is there. It cannot contain code.

1. Make a folder for it in `content`, beside `base`, and put a file `pack.json` into it:

   ```json
   { "id": "marsh", "name": "Folk of the Marsh", "version": "1.0.0" }
   ```

2. Add what you want in files with the same names as in `content/base`. You need none of them. This `artifacts.json`
   adds an artifact:

   ```json
   [{ "id": "marsh:lantern", "name": "Marsh Lantern", "sight": 200 }]
   ```

   An id is the name of the pack, a colon and a name, all in lower case. Files in the folders `units` and `maps` may have
   any name, but maps end with `.map.json`.
3. To change something that exists, copy its whole record and keep the id, like `base:archer`. The last pack with an id
   wins. `rules.json` holds the numbers of the game itself, and a pack can only replace all of it.
4. Check the pack: `dotnet run --project src/Covenant.Cli -c Release -- validate` names every mistake. `balance` shows
   what your units are worth, and `campaigns` lets the computer play with them.
5. Start the game. It loads the open set first, and then all other packs in the order of their folder names.

To share a pack, send its folder. Others put it into the folder `content` beside the program. Maps and saves open only
where the packs are that they were made with.

Your pack is yours, under any licence you like. What you copied from the open set stays under MIT. See
[what is open and what is not](../licensing.md).
