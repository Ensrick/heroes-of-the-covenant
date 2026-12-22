# What is open and what is not

**Decided** by the designer in December 2026: the engine is open source, the content of the finished game is not. This
page explains it. What counts are the [licence](../LICENSE) and the notices in [REUSE.toml](../REUSE.toml).

## Open: everything in this repository

| Part | Where |
|---|---|
| All rules, the computer player, loading and saving | `src` |
| The program with its screens, and the map editor | `game` |
| Tools, reports and tests | `src/Covenant.Cli`, `tests`, the scripts and `.github` |
| The open set: units, factions, spells and a map with working names, enough for whole games | `content/base` |
| Free sounds that somebody else made | `content/sounds` |
| A free typeface that somebody else made | `game/fonts` |
| Documentation, with the rules of the game | `docs` and the pages beside the licence |

It is under MIT. You may use, change, share and sell it, alone or inside something of your own. The one condition is
that the licence text stays with it. The only exceptions are the sounds and the code of conduct, which are under CC BY 4.0,
and the typeface, which is under the Open Font License. CC BY also allows all of that as long as you name who made them, and
the Open Font License as long as the typeface is not sold by itself. See [below](#what-others-made).

A build of this repository only adds Godot and .NET, so you may share that too. Their licences, and who made the sounds
and the typeface, are in its folder `licences`, and have to stay there.

## Not open: the official content

That is everything made for the finished game: its story, gods, heroes and places, its campaigns and maps, its own
units, factions, spells and artifacts with all their numbers, and its pictures, models, music, voices and sounds. All
rights are reserved. It is a content pack like any other, but it is made in a private repository and ships with the
finished game only.

Nothing of it may enter this repository, not even in an issue, a test, a report or a build. Whatever is public here can
be copied by everyone, for good.

## The name

The licence does not cover the name "Heroes of the Covenant" or a logo of it. You may say that your version comes from
here, but please give it a name of its own.

## What was published before

Before this page existed, everything here was under MIT, data, names and texts included. Whoever has a copy may go on
using it like that, and nothing on this page takes it back. All of it is still here: it became the open set.

## What you make

Maps, saves and [content packs](procedures/make-a-pack.md) that you make are yours. What you contribute to this
repository is under MIT, see [Contributing](../CONTRIBUTING.md#the-licence-of-your-work).

## What others made

| Part | Licence | In a build |
|---|---|---|
| [Godot Engine](https://godotengine.org/license/) and the libraries inside it | MIT, and other open licences | Yes |
| [.NET](https://github.com/dotnet/core/blob/main/license-information-windows.md) | MIT. For parts of it on Windows, Microsoft also names its [.NET Library License](https://dotnet.microsoft.com/dotnet_library_license.htm) | Yes |
| Sounds: ["Oculus Audio Pack 01"](https://developers.meta.com/vr/downloads/package/oculus-audio-pack-1/) by Oculus VR, LLC. The files are unchanged | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | Yes |
| Typeface: [Almendra Bold](https://fonts.google.com/specimen/Almendra) by Ana Sanfelippo. The file is unchanged | [Open Font License 1.1](https://openfontlicense.org) | Yes |
| xUnit.net, FsCheck and the analyzer that keeps floating point out | Apache 2.0, BSD 3-Clause and MIT | No |
| Code of conduct: [Contributor Covenant 2.1](https://www.contributor-covenant.org/version/2/1/code_of_conduct/) | CC BY 4.0 | No |
