# Add art, sound or music

**Official art, sound and music never come here.** Everyone may copy what is in this repository, for good. See
[what is open and what is not](../licensing.md). This page is about open packs.

1. Check the licence at its source. Allowed: CC0, CC BY, CC BY-SA, the Open Font License for fonts, and your own work
   under one of these or MIT. Not allowed: non-commercial or no-derivatives licences, shop licences that forbid sharing
   the file, and anything without a clear licence.
2. Put it in a pack folder of its own under `content`, and name that folder in `.gitignore`, which leaves out all others.
   One pack has one licence. Never mix CC BY-SA files into an MIT folder.
3. Give the folder a `REUSE.toml`, and put the licence text in `LICENSES`. CI refuses files without a notice, and
   licences that are not allowed here.
4. Add an entry to the pack's `SOURCES.toml`: title, author, address, date, licence, what was changed, and which AI tools
   were used, if any.
5. Typefaces of the program itself are the exception: they lie in `game/fonts`, are named in the `REUSE.toml` and the
   `export.ps1` of the repository, and have their entry in `game/fonts/SOURCES.toml`.
6. Files above 2 MB need an agreement first. Git keeps them forever.

## The camera for sprites

The world map and battles are seen by the same camera, so every picture of something that stands on the ground needs it
too:

| Setting | Value |
|---|---|
| Projection | Orthographic, no perspective |
| Elevation | 30 degrees above the ground. In Blender that is a rotation of the camera by 60 degrees around X |
| Turned by | 45 degrees around the upright axis |
| A square tile of ground | A diamond twice as wide as high: 96 by 48 pixels in a battle, 48 by 24 on the world map, before zooming |
| Lengths on the screen, in a battle | 67.9 pixels per tile across the view, and 58.8 per tile of height |

Render at least at twice that size, because players can zoom in up to 2.5 times. In Blender the orthographic scale is the
longer side of the picture in pixels, divided by the pixels per tile that you want, if one unit is one tile.

## Models

A picture rendered from a CC BY-SA model is an adaptation of it and stays CC BY-SA.
