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
        const string Bell = "Shore troops here are Bellfounder.";
        CheckWhom(row: 0, "Primary race", Bell);
        await OpenList(ListsOf(row: 0).ElementAt(2), $"{size}races-that-are-left", async open =>
        {
            Check(open.GetItemTooltip(0).Length == 0, "nobody says anything about Dwarves, who are the same everywhere");
            await RestMouseOnEntry(open, entry: 2, Bell);
            await SavePicture($"{size}whom-each-pick-brings");
        });
        if (size.Length > 0)
        {
            await ReadWhomAPickBrings();
        }

        Select(CulturesOf(row: 0), "Delta");
        CheckRaces(row: 0, ["Human", "Shoreling", "Stilter"], ["Shoreling", "Shoreling", "Shoreling"]);
        CheckWhom(row: 0, "Primary race", "Shore troops here include Reed.");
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
        RaceTypeDef old = new(
            Types: ["base:light-infantry", "base:archer"], Form: "old", Follows: [new AllegianceDef()], Adjective: "Old Shore",
            Resistance: new Dictionary<string, int> { ["base:water"] = 1500 }, Gift: new GiftDef(400, 300), Learning: 8000);
        CheckLines("Old Shore troops", "who keep 100% of their experience, but Old Shore troops only 80%", old);
        CheckLines("Some Shore troops", "who keep 100% of their experience, but some Shore troops only 80%", old with { Adjective = null });
        CheckLines("Shore troops", "who keep 80% of their experience", old with { Types = [.. TypesIn(content).Select(type => type.Id)] });

        void CheckLines(string who, string learning, RaceTypeDef own)
        {
            GameContent other = WithForms(content, faction.LeadingRace, own);
            RaceDef race = other.Races[faction.LeadingRace];
            string[] expected = [$"{who} resist by nature: spells of Water hurt them 15% less.", $"{who} do 8% more damage of Air by nature.", learning];
            string[] lines = [RaceText.Resists(other, race, faction), RaceText.Strikes(other, race, faction), RaceText.LearningOf(other, faction)];
            Check(lines.SequenceEqual(expected), $"one reads \"{string.Join(" / ", expected)}\", not \"{string.Join(" / ", lines)}\"");
        }
    }

    /// <summary>What the explanation of the first list of races says below the name of the list, if it says anything.</summary>
    private void CheckWhom(int row, string list, string? line)
    {
        string[] lines = ListsOf(row).ElementAt(2).TooltipText.Split('\n');
        Check(lines[0].StartsWith(list, StringComparison.Ordinal) && lines.Skip(1).SequenceEqual(line is null ? [] : [line]), $"the list of races explains \"{line}\", and not \"{string.Join(" / ", lines)}\"");
    }

    /// <summary>The same on the smallest screen with the largest text.</summary>
    private async Task ReadWhomAPickBrings()
    {
        Window window = main.GetTree().Root;
        Vector2I usual = window.Size;
        window.Size = LeastScreen;
        await WithTheLargestText(async () =>
        {
            await RestMouseOn(ListsOf(row: 0).ElementAt(2));
            await Photograph("largest-whom-a-pick-brings");
            Rect2 screen = main.GetViewport().GetVisibleRect();
            Check(screen.Encloses(OpenExplanation()), $"all of the explanation is on the screen {screen}, not at {OpenExplanation()}");
            await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        });
        window.Size = usual;
        await NextFrames();
    }
}
