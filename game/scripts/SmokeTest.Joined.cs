using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// A later version of the pack with the marsh. The Reedlings and the Bellfounders have become one race, whose troops are called after
    /// one of the two in each culture, and the Mudlings have joined the Stilters.
    /// </summary>
    private const string RacesOfALaterMarsh = """
        [
          {
            "id": "marsh:shorefolk", "name": "Shoreling",
            "branch": { "of": "base:elf", "cultures": ["marsh:delta", "marsh:belltowers", "base:norse"] },
            "traits": { "adjective": "Shore", "health": 9200, "blow": 9800, "interval": 9000, "shot": 10000, "range": 10300, "accuracy": 10300 },
            "types": [
              {
                "types": [
                  "base:light-infantry", "base:skirmisher", "base:heavy-infantry", "base:light-cavalry", "base:mounted-archer", "base:heavy-cavalry",
                  "base:archer", "base:armoured-archer", "base:ranger"
                ],
                "form": "bell", "follows": [{ "culture": "marsh:belltowers" }],
                "people": "Bellfounder, one of the Shorelings", "adjective": "Bellfounder",
                "gift": { "attack": 400, "worth": 300 }, "learning": 9000
              },
              {
                "types": ["base:light-infantry", "base:skirmisher", "base:archer", "base:ranger"], "form": "reed", "follows": [{ "culture": "marsh:delta" }],
                "people": "Reedling, one of the Shorelings", "adjective": "Reed", "resistance": { "base:water": 1500 }
              }
            ]
          },
          {
            "id": "marsh:stiltfolk", "name": "Stilter",
            "branch": { "of": "base:dwarf", "cultures": ["marsh:delta"], "except": { "elements": ["base:fire"] } },
            "traits": { "adjective": "Stilter", "health": 10500, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000 }
          },
          { "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:shorefolk" },
          { "id": "marsh:bellfolk", "name": "Bellfounder", "joined": "marsh:shorefolk" },
          { "id": "marsh:mudfolk", "name": "Mudling", "joined": "marsh:stiltfolk" }
        ]
        """;

    /// <summary>
    /// A game and the choice before it are from a time when a pack had other races. Both go on with the race that has taken them in, and
    /// one reads before a game who its troops are.
    /// </summary>
    private async Task MeetWhoHasJoined(string size)
    {
        await MeetOneRival();
        Set(row: 1, "Any", "Any", "Any", "Any", "Any", "Any", "Any");
        IReadOnlyList<string> choice = Settings.Factions;
        Select(CulturesOf(row: 0), "Belltowers");
        Set(row: 0, "Air", "Air", "Bellfounder", "Bellfounder", "Bellfounder");
        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);
        string saved = Path.Combine(Folder, $"{size}joined.save.json");
        Check(main.Session!.Save(saved) is null, "the game can be saved");
        Check(new[] { File.ReadAllText(saved), Settings.Factions[0] }.All(text => text.Contains("marsh:bellfolk", StringComparison.Ordinal)), "the save and the choice have the old race");

        string before = GameSession.ContentFolder;
        string folder = FolderWithBase();
        Directory.CreateDirectory(Path.Combine(folder, "marsh"));
        File.WriteAllText(Path.Combine(folder, "marsh", "pack.json"), """{ "id": "marsh", "name": "Marsh", "version": "2.0.0" }""");
        File.WriteAllText(Path.Combine(folder, "marsh", "races.json"), RacesOfALaterMarsh);
        File.WriteAllText(Path.Combine(folder, "marsh", "cultures.json"), CulturesOfTheMarsh);
        GameSession.ContentFolder = folder;
        main.StartSession(GameSession.Load(saved));
        await WaitUntil(() => main.IsPlayersTurn);
        GameSession session = main.Session!;
        Check(session.FactionOf(session.HumanPlayer)!.Races.SequenceEqual(["marsh:shorefolk", "marsh:shorefolk", "marsh:shorefolk"]), "the people of a saved game belongs to the race that has taken it in");
        string[] army = NamesOf(session.HumanArmies.Single().Squads);
        string[] home = NamesOf(session.View.State.Sites.Single(site => site.Owner == session.HumanPlayer).Defenders());
        Check(new[] { army, home }.All(names => names.Length > 0 && names.All(name => name.StartsWith("Bellfounder ", StringComparison.Ordinal))),
            $"and its troops and those who defend their homes are still Bellfounders, not {string.Join(", ", army.Concat(home))}");
        CheckWordsForNature(session.Content, session.FactionOf(session.HumanPlayer)!);
        await Photograph($"{size}army-that-has-joined");

        // The lists begin with whoever played last.
        await MeetOneRival();
        CheckRaces(row: 0, ["Dwarf", "Human", "Shoreling"], ["Shoreling", "Shoreling", "Shoreling"]);
        const string Bell = "All Shore troops here are Bellfounder troops.";
        CheckWhom(row: 0, "Primary race", Bell);
        await OpenList(ListsOf(row: 0).ElementAt(2), $"{size}races-that-are-left", async open =>
        {
            Check(open.GetItemTooltip(0).Length == 0, "nobody says anything about Dwarves, who are the same everywhere");
            await RestMouseOnEntry(open, entry: 2, Bell);
            await SavePicture($"{size}whom-each-pick-brings");
        });
        Select(CulturesOf(row: 0), "Delta");
        CheckRaces(row: 0, ["Human", "Shoreling", "Stilter"], ["Shoreling", "Shoreling", "Shoreling"]);
        const string Reed = "Reed: light infantry, skirmishers, archers and rangers. All others are plain Shore troops.";
        CheckWhom(row: 0, "Primary race", Reed);
        if (size.Length > 0)
        {
            await ReadWhomAPickBrings("Shoreling", Reed);
        }

        string about = Summary().GetChildren().OfType<Label>().First().Text;
        Check(about.Contains("\nReed troops resist by nature: spells of Water hurt them 15% less.\n", StringComparison.Ordinal), $"and one reads what only those have by nature, not \"{about}\"");
        Select(CulturesOf(row: 0), "Norse");
        CheckWhom(row: 0, "Primary race", line: null);

        // Nobody knows who will come as long as something is open.
        Set(row: 1, "Air", "Any", "Any", "Any", "Any", "Belltowers");
        Set(row: 1, "Air", "Any", "Shoreling");
        CheckWhom(row: 1, "Primary race", line: null);
        Set(row: 1, "Air", "Air");
        CheckWhom(row: 1, "Primary race", Bell);
        Set(row: 1, "Any", "Any", "Any", "Any", "Any", "Any");

        Select(CulturesOf(row: 0), "Belltowers");
        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);
        await Choose("Recruit");
        Button recruit = ButtonNamed("Bellfounder Heavy Infantry");
        string card = recruit.TooltipText;
        Check(card.Contains("\nBy nature: +8% damage of Air\n", StringComparison.Ordinal) && card.Contains("learns 10% less than others", StringComparison.Ordinal), $"those of this culture have a nature of their own, not \"{card}\"");
        await RestMouseOn(recruit);
        await Photograph($"{size}recruit-who-has-joined");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        await Choose("Back");

        // A captive who serves nobody has no form, and learns like everybody else.
        session = main.Session!;
        Squad[] both = [.. ((string[])["marsh:shorefolk-archer", "marsh:shorefolk-archer-bell"]).Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1))];
        Arrange(session, () => session.HumanArmies.Single().Squads.AddRange(both));
        CheckLearning(session.View, "Experience, shared by 2: 100 each, 90 for Bellfounder troops.", new() { [both[0].Id] = 100, [both[1].Id] = 90 });
        GameSession.ContentFolder = before;
        Settings.Factions = choice;
        Directory.Delete(folder, recursive: true);

        string[] NamesOf(IEnumerable<Squad> squads) => [.. squads.Select(squad => session.Content.Units[squad.Unit]).Where(unit => unit.Conventional).Select(unit => unit.Name)];
    }

    /// <summary>If only some troops of a race have something by nature, the sentences name those whom they are about.</summary>
    private static void CheckWordsForNature(GameContent content, FactionDef faction)
    {
        const string Slowest = "An army goes only as far as its slowest squad.";
        string[] all = [.. TypesIn(content).Select(type => type.Id)];
        string[] riders = [.. TypesIn(content).Where(type => type.Role == UnitRole.Cavalry).Select(type => type.Id)];
        RaceTypeDef old = new(
            Types: ["base:light-infantry", "base:archer"], Form: "old", Follows: [new AllegianceDef()], Adjective: "Old Shore", March: 12000, NaturalArmour: 12,
            Resistance: new Dictionary<string, int> { ["base:water"] = 1500 }, Gift: new GiftDef(400, 300), Learning: 8000);
        CheckLines("Old Shore troops", old);
        CheckLines("Shore light infantry and archers", old with { Adjective = null });
        CheckLines("all Shore troops except riders", old with { Adjective = null, Types = [.. all.Except(riders)] });
        CheckLines("Shore troops", old with { Types = all });

        // Those of one name can differ, and those without a name of their own are the plain ones.
        CheckNature(
            faction, WithForms(content, faction.LeadingRace, old with { Types = ["base:archer"] }, old with { Types = ["base:light-infantry"], March = 11000, NaturalArmour = 20 }, new RaceTypeDef(Types: all, March: 9000)),
            $"Old Shore troops march 10% to 20% farther on the map and plain Shore troops 10% less far. {Slowest}", "Old Shore troops have 12 to 20 armour by nature, on top of what they wear.");

        CheckNature(
            faction, WithForms(content, faction.LeadingRace, old with { Types = [.. all.Except(riders)], March = 10000, NaturalArmour = null }, new RaceTypeDef(Types: all, March: 12000)),
            $"Shore riders march 20% farther on the map. {Slowest}");

        // How fast they are in battle is another matter than how far they march.
        CheckNature(
            faction, WithForms(content, faction.LeadingRace, old with { March = 10000, Speed = 11000, NaturalArmour = null }, new RaceTypeDef(Types: all, Speed: 9500)),
            "Old Shore troops move 10% faster in battle and plain Shore troops 5% more slowly.");
        CheckNature(
            faction, WithForms(content, faction.LeadingRace, new RaceTypeDef(Types: riders, Speed: 10400), new RaceTypeDef(Types: [.. all.Except(riders)], Speed: 11000)),
            "Shore troops move 4% to 10% faster in battle.");

        // However many races have something of it, there is one sentence about it.
        const string Stilts = "marsh:stiltfolk";
        FactionDef mixed = faction with { Races = [faction.LeadingRace, Stilts, "base:human"] };
        GameContent both = WithForms(WithForms(content, faction.LeadingRace, old), Stilts, new RaceTypeDef(Types: all, March: 12000), new RaceTypeDef("base:heavy-infantry", Form: "old", Follows: [new AllegianceDef()], NaturalArmour: 5));
        CheckNature(
            mixed, both, $"Old Shore and Stilter troops march 20% farther on the map. {Slowest}", "Old Shore troops have 12 armour by nature and Stilter heavy infantry 5, on top of what they wear.");
        CheckNature(faction with { Races = ["base:human", "base:human", "base:human"] }, both);

        // Whoever else is named stands in front of the word "except", or they would seem to be left out as well.
        both = WithForms(
            WithForms(content, faction.LeadingRace, old with { Adjective = null, Types = [.. all.Except(riders)], NaturalArmour = null }), Stilts,
            new RaceTypeDef(Types: all, March: 10000), new RaceTypeDef("base:heavy-infantry", Form: "old", Follows: [new AllegianceDef()], March: 12000));
        CheckNature(mixed, both, $"Stilter heavy infantry and all Shore troops except riders march 20% farther on the map. {Slowest}");

        void CheckLines(string who, RaceTypeDef own)
        {
            GameContent other = WithForms(content, faction.LeadingRace, own);
            RaceDef race = other.Races[faction.LeadingRace];
            string begin = $"{char.ToUpperInvariant(who[0])}{who[1..]}";
            string[] expected =
            [
                $"{begin} resist by nature: spells of Water hurt them 15% less.",
                $"{begin} do 8% more damage of Air by nature.",
                own.Types!.Count == all.Length ? "who keep 80% of their experience" : $"who keep 100% of their experience, but {who} only 80%",
            ];
            string[] lines = [RaceText.Resists(other, race, faction), RaceText.Strikes(other, race, faction), RaceText.LearningOf(other, faction)];
            Check(lines.SequenceEqual(expected), $"one reads \"{string.Join(" / ", expected)}\", not \"{string.Join(" / ", lines)}\"");
            CheckNature(faction, other, $"{begin} march 20% farther on the map. {Slowest}", $"{begin} have 12 armour by nature, on top of what they wear.");
        }

        static void CheckNature(FactionDef who, GameContent other, params string[] expected)
        {
            string[] lines = [.. RaceText.Describe(other, who)];
            Check(lines.SequenceEqual(expected), $"one reads \"{string.Join(" / ", expected)}\", not \"{string.Join(" / ", lines)}\"");
        }
    }

    /// <summary>What the explanation of the first list of races says below the name of the list, if it says anything.</summary>
    private void CheckWhom(int row, string list, string? line)
    {
        string[] lines = ListsOf(row).ElementAt(2).TooltipText.Split('\n');
        Check(lines[0].StartsWith(list, StringComparison.Ordinal) && lines.Skip(1).SequenceEqual(line is null ? [] : [line]), $"the list of races explains \"{line}\", and not \"{string.Join(" / ", lines)}\"");
    }

    /// <summary>The same on the smallest screen with the largest text, also for the entry of the open list.</summary>
    /// <param name="kind">Tells the pictures apart, if there are others of the same.</param>
    private async Task ReadWhomAPickBrings(string race, string line, string kind = "")
    {
        Window window = main.GetTree().Root;
        Vector2I usual = window.Size;
        window.Size = LeastScreen;
        await WithTheLargestText(async () =>
        {
            await RestMouseOn(ListsOf(row: 0).ElementAt(2));
            await Photograph($"largest-{kind}whom-a-pick-brings");
            Rect2 screen = main.GetViewport().GetVisibleRect();
            Check(screen.Encloses(OpenExplanation()), $"all of the explanation is on the screen {screen}, not at {OpenExplanation()}");
            await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
            await OpenList(ListsOf(row: 0).ElementAt(2), $"largest-{kind}races-that-are-left", async open =>
            {
                await RestMouseOnEntry(open, Enumerable.Range(0, open.ItemCount).Single(entry => open.GetItemText(entry) == race), line);
                await SavePicture($"largest-{kind}whom-each-pick-brings");
            });
        });
        window.Size = usual;
        await NextFrames();
    }
}
