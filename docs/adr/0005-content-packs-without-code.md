# 5. Content packs without code

Accepted, December 2026.

**Decision.** The base game and mods are folders of JSON, loaded by the same code in order. A later pack adds records or
replaces whole ones with the same id. Packs cannot contain code.

**Alternatives.** Loading mod libraries would allow more, but would run the code of strangers on players' machines.

**Consequences.** New kinds of behaviour must be added to the game first. Changing one field means copying the record,
until a patch format proves necessary.
