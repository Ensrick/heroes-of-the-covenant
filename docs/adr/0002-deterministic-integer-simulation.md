# 2. A deterministic simulation with integers

Accepted, December 2026.

Automatic battles must match played ones, bugs must be reproducible from a save, and balance must be measurable.

**Decision.** Core uses integers only. Percentages are basis points, positions are thousandths of a tile, battles advance
in ticks of 50 ms. Division rounds in one place. The random generator is our own PCG32 with a separate sequence per
purpose, because .NET may change `System.Random` between versions. All hits of a tick land together, so the order of
squads in memory favours nobody.

**Alternatives.** Floating point is easier to write, but results may differ between processors and compilers.

**Consequences.** Formulas need care with rounding and overflow. A test inspects the compiled library for floating point.
