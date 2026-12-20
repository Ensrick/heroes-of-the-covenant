# 1. Godot 4.7 with C#

Accepted, December 2026.

We need a free engine that is good at 2D, and game rules that can be tested and simulated without it.

**Decision.** Godot 4.7.2 with C# on .NET 10. The rules live in a plain .NET library.

**Alternatives.** GDScript starts faster but cannot run outside the engine, which rules out quick tests and thousands of
simulated battles. Godot 4.8.0 crashes in headless mode with C# projects
([godot#126525](https://github.com/godotengine/godot/issues/126525)), which our automatic checks depend on. We move to
4.8 in its own pull request once that is fixed.

**Consequences.** Windows and Linux only. Godot cannot export C# games to the web at present. Contributors to the code
need the .NET SDK. Authors of maps and units need nothing but a text editor.
