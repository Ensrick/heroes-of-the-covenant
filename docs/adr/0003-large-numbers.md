# 3. Large numbers

Accepted, December 2026.

With ten health and an attack of five, one point is a change of 20%. Such a game cannot be tuned.

**Decision.** Health is in the thousands, attack in the hundreds, movement costs are 100 per plain tile. Armour divides
damage, `attack x 100 / (100 + armour)`, so that each point always adds 1% effective health.

**Alternatives.** Subtracting armour from attack creates cliffs: one more point can make a unit immune.

**Consequences.** Any value can change by 1%. The interface must help readers with bars and comparisons.
