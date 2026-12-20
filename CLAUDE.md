# Notes for AI agents

Read first: ARCHITECTURE.md, CONTRIBUTING.md, and the page in docs/design for the system you touch.

- Rules come from `docs/design` only. Never consult, copy from or cite the files, scripts or decompiled code of another
  game. Do not add names from other games, not even in comments or tests.
- Everything in this repository is open source, for good. Official content of the finished game never enters it: names,
  stories, gods, campaigns, maps, art, music, final numbers. The same goes for issues, tests and reports. See
  [docs/licensing.md](docs/licensing.md).
- Rules marked "decided" belong to the designer. Propose changes to them, do not make them. Names of units, heroes and
  places are the designer's. Use plain working titles.
- A rule change updates its design page, its test and the changelog in the same pull request.
- `pwsh ./verify.ps1` must pass before every pull request. Never weaken a check to get there.
- Never open the game window on someone's computer without being asked. Use `--headless`. CI takes the screenshots.
- No personal data, local paths or keys in files, commits or issues.
