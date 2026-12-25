"""mutci.py <root> <name>...: puts a fault back for one run of its scenes, to see that a check finds it."""
import os, re, subprocess, sys
root = sys.argv[1]; G = root + "/game/scripts/"
crowd = [("SmokeTest.Crowd.cs", "        CheckWhoIsWritten();\n        GameSession", "        if (pictures == \"never\")\n        {\n            CheckWhoIsWritten();\n        }\n\n        GameSession")]
old = [("Captions.cs", "        if (best is null && !isNeeded)\n", "        if (best is null && squad == int.MinValue)\n"),
       ("Captions.cs", "AnywhereAround(wanted, stage) ?? wanted", "(squad == int.MinValue ? AnywhereAround(wanted, stage) : null) ?? wanted"),
       ("Captions.cs", "&& SaidBeside(mine) is { } said)", "&& SaidBeside(mine) is { } said && squad == int.MinValue)")]
STOP = '        if (main.IsInsideTree())\n        {\n            throw new InvalidOperationException("STOPPED: every scene has passed");\n        }\n\n'
C = '        await FightInACrowd(string.Empty);\n'
L = '        await ReadTheListBesideTheCards();\n'
M = {
 "none": ([], '        await SeeTheSameLandAgain();\n' + L + '        await AttackAndWin();\n        await RecruitAndJoin();\n        await ThrowPots();\n' + C + '        await WithTheLargestText(() => FightInACrowd("large-"));\n        await UseAbilities(string.Empty);\n        await LeadByHand();\n'),
 "numbers": ([("BattleView.Words.cs", " || _captions.Rooms.Any(room => room.Intersects(LettersOf(spike)));", ";")], C),
 "land": ([("LandLayer.cs", "((patch.X + patch.Y) * Row) + patch.X", "(patch.X + patch.Y) * (Row / Row)")], '        await SeeTheSameLandAgain();\n'),
 "words": (old, C),
 "crowd": (old + crowd, C),
 "mouse": ([("BattleView.cs", "== isOurs ? seen : SquadAt(_mouse, isOurs) ?? seen]", "== isOurs ? seen : seen]")], C),
 "list": ([("Main.cs", "_placePanel.IsShort = _turnList.NeedsRoom;", "_placePanel.IsShort = false;")], L),
 "rows": ([("SmokeTest.ListRoom.cs", "        await OpenALongList();\n", "        if (main.Session is { HumanPlayer: < -5 })\n        {\n            await OpenALongList();\n        }\n\n"), ("TurnList.cs", "if (_showsAll || IsUnfolded || ", "if (_showsAll || ")], L),
 "vanish": ([("BattleView.Words.cs", "_effects.MoveAside(spike => IsCovered(spike)\n            ? FreePlaceFor(spike.At,", "_effects.MoveAside(spike => IsCovered(spike)\n            ? spike.Damage > 0 ? null : FreePlaceFor(spike.At,")], '        await AttackAndWin();\n'),
 "full": ([("Captions.cs", "PlaceOf(number) : AnywhereAround(wanted, stage)) is not { } room)", "PlaceOf(number) : AnywhereAround(wanted, stage) ?? (Rect2?)wanted) is not { } room)")], C),
 "edge": ([("BattleView.cs", "is null && SeenArea().HasPoint(_mouse);", "is null && Stage().HasPoint(_mouse);")], '        await LeadByHand();\n'),
 "rise": ([("BattleView.cs", "Math.Max(at.Y - (TellingSize + Rise + 2), Stage().Position.Y)", "at.Y - (TellingSize + Rise + 2)")], '        await AttackAndWin();\n'),
 "short": ([("BattleView.Words.cs", "if (place is null && said.Shorter is { } shorter", "if (place is { X: > 1e9f } && said.Shorter is { } shorter")], '        await FightInACrowd(string.Empty);\n'),
 "open": ([("TurnList.cs", "if (_showsAll || IsUnfolded || ", "if (_showsAll || ")], L),
 "room": ([("TurnList.cs", "IsUnfolded && RoomMade() is var made && _rows.Sum(HeightOf) > RoomWithin(_area.Size.Y - made) - (made > 0 ? 2 : 0);", "IsUnfolded && _rows.Count > 0;")], L),
 "town": ([("SmokeTest.cs", "            StandUpAgain(session, army);\n", "            if (session.HumanPlayer < 0)\n            {\n                StandUpAgain(session, army);\n            }\n")], open(os.path.dirname(os.path.abspath(__file__)) + "/town.txt").read()),
}
for name in sys.argv[2:]:
    subs, scene = M[name]; before = {}
    subs = subs + [("SmokeTest.cs", "        await ChooseNothingYet();", scene + STOP + "        await ChooseNothingYet();")]
    try:
        for f, a, b in subs:
            t = open(G + f, encoding="utf-8", newline="").read(); before.setdefault(f, t)
            assert t.count(a) == 1, (name, f, a, t.count(a)); open(G + f, "w", encoding="utf-8", newline="").write(t.replace(a, b))
        built = subprocess.run(["dotnet", "build", root + "/game/Covenant.Game.csproj", "-c", "Debug", "-v", "q"], capture_output=True, text=True, errors="replace")
        wrong = sorted({line.split(" [")[0][-300:] for line in built.stdout.splitlines() if ": error " in line})
        ran = "" if wrong else subprocess.run([os.environ["GODOT"], "--headless", "--path", root + "/game", "--", "--smoke-test"], capture_output=True, text=True, errors="replace", timeout=900)
        out = [] if wrong else [l[:700] for l in (ran.stdout + ran.stderr).splitlines() if re.search("SMOKE|FAILED|STOPPED|NUMBERS|Expected|Exception", l)]
        print("MUTANT", name, "->", *(wrong or out)[:14], sep="\n   ", flush=True)
    finally:
        for f, t in before.items(): open(G + f, "w", encoding="utf-8", newline="").write(t)
