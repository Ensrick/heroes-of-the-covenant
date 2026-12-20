# 4. One map format

Accepted, December 2026.

Players shall be able to generate worlds, build their own, and edit generated ones.

**Decision.** A map is one JSON file with its terrain as rows of characters. The generator writes the same complete file
that a person would. Nothing that reads a map may ask where it came from.

**Consequences.** Every map passes the same checks. A generated map can be opened in the editor. Text rows show changes
clearly in Git. Formats have version numbers, and old versions will be converted, not dropped, after the first release.
