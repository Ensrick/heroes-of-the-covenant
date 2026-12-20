# Release

1. Move the entries under "Unreleased" in `CHANGELOG.md` to the new version, and set it in `Directory.Build.props` and
   `game/project.godot`.
2. Merge that as `chore: release x.y.z`. CI must be green.
3. Download the Windows build from that CI run. Play it: a new game, one battle, save, quit, load.
4. Tag the commit `vx.y.z`, and attach that same build with its SHA-256 to a draft GitHub release.
5. The maintainer publishes it. A published tag is never moved.
