# 6. Factions put together from parts

Accepted, December 2026.

Two of eight elements, one of three cultures and three ordered race picks make 1,944 different factions, and every part
can grow.

**Decision.** Elements, faiths, cultures and races are separate records. A faction is a small value that names one faith,
one culture and three races. Maps and saves contain that value itself, so players can invent factions that no content
pack knows. What a faction can do follows from its parts. Only its name and colour are written for the whole.

**Alternatives.** One record per faction is easier to read and to tune, but nobody can write or balance that many.

**Consequences.** Balance is tested part by part. The elements of a faith have no order, while the first race pick
leads, so each is compared in one place only: `FaithDef.Joins` and `FactionDef.IsSamePeopleAs`. Nothing may sort the
races. A new kind of part changes the map and save formats.
