# 7. An open engine and official content that is not

Accepted, December 2026. Decided by the designer.

**Decision.** The engine stays under MIT, together with a small open set of content. The content of the finished game is
proprietary. It is made in a private repository and loaded as one more pack. [What is open and what is
not](../licensing.md) draws the line.

**Alternatives.** Official content could lie in this repository with its rights reserved. But everyone could still read
and copy it, and the terms of GitHub let everyone fork it. A closed engine would end modding and help from outside.

**Consequences.**

- The engine never needs the official content. Tests, reports and builds of this repository use the open set.
- What was published before stays under MIT for good.
- A change of the engine that needs new data changes the open set here first, and the official content afterwards.
- `REUSE.toml` names every kind of file. CI refuses all others, so nothing becomes open source by accident.
