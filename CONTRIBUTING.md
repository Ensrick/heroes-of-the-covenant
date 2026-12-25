# Contributing

## Set up

1. Install the .NET 10 SDK and Godot 4.7.2 .NET.
2. Set the environment variable `GODOT` to the Godot program, so that the game itself is checked too.
3. Run `pwsh ./verify.ps1`. It is exactly what CI runs. With `-AtOnce 3` it is quicker and needs more of
   your computer.

## Make a change

1. Open an issue first for anything larger than a fix, so nobody works for nothing.
2. Branch from `main`. One topic per pull request.
3. Title the pull request as a [Conventional Commit](https://www.conventionalcommits.org): `feat: add marsh spiders`.
   It becomes the commit on `main`.
4. Add a line to `CHANGELOG.md` if a player would notice.

`main` is protected: changes arrive by pull request and must pass CI. There is one maintainer at present, so reviews by
a second person are not required yet.

## Standards

- The build treats warnings as errors. `.editorconfig` holds the style.
- Names and comments are plain English. A comment says why, not what.
- A test states a rule of the game or an invariant. Do not repeat the implementation in a test.
- Add an abstraction when the second user of it exists, not before.
- A suppressed warning needs a reason beside it.
- A decision that is costly to reverse gets a short record in `docs/adr`.

## What may not enter the repository

- Official content of the finished game: its names, stories, gods, numbers, maps, art and music. Use plain working names.
  See [what is open and what is not](docs/licensing.md).
- Anything taken from another game: files, art, text, names, number tables or code, including decompiled code.
- Assets without a recorded source and licence. See [add an asset](docs/procedures/add-an-asset.md).
- Keys, personal data or local paths.

Read [provenance](docs/procedures/provenance.md) if you have worked with the code of a similar game.

## The licence of your work

What you contribute comes under the licence of this repository, [MIT](LICENSE), as the [terms of GitHub][terms] say.
Everyone may use it then, and that includes the finished game, which will be sold. It stays your work, so only send what
you may give away.

Ideas from issues may end up in the engine and in the finished game too. Please do not make art, music, stories or maps
for the official content without asking first, because that needs a written agreement.

[terms]: https://docs.github.com/en/site-policy/github-terms/github-terms-of-service#6-contributions-under-repository-license

## AI tools

They are welcome and widely used here. Whoever opens the pull request must understand it, have run it, and be able to
explain it.
