using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>Both cultures of docs/procedures/make-a-pack.md. Each has a people of its own among the races. The third one has no Dwarves.</summary>
    private const string CulturesOfTheMarsh = """
        [
          { "id": "marsh:delta", "name": "Delta", "races": ["base:human", "base:elf", "base:dwarf"] },
          { "id": "marsh:belltowers", "name": "Belltowers", "races": ["base:human", "base:elf", "base:dwarf"] },
          { "id": "marsh:fen", "name": "Fen", "races": ["base:human", "base:elf"] }
        ]
        """;

    /// <summary>The races of the same page, with another one that does for Humans what the Reedlings do for Elves.</summary>
    private const string RacesOfTheMarsh = """
        [
          {
            "id": "marsh:reedfolk", "name": "Reedling",
            "branch": { "of": "base:elf", "elements": ["base:water"], "beside": ["base:life"] },
            "traits": {
              "adjective": "Reed", "health": 9000, "blow": 9500, "interval": 8500, "shot": 10000, "range": 10500, "accuracy": 10500,
              "speed": 10400, "size": 9400, "girth": 9000, "skin": "8aa37a"
            },
            "resistance": { "base:water": 1500 },
            "types": [
              {
                "type": "base:heavy-infantry", "people": "Great Reedling", "adjective": "Great Reed", "figures": 3,
                "health": 13000, "blow": 13500, "mass": 13000, "speed": 10500, "size": 11500
              }
            ],
            "kinds": [
              { "elements": ["base:water", "base:fire"], "word": "Steam", "text": "They live where the water boils.", "skin": "c9b08a", "hair": "3a5a3a" }
            ],
            "weapons": { "blows": [["spear"], ["sword"]], "shot": "bow", "throw": "javelin" }
          },
          {
            "id": "marsh:mudfolk", "name": "Mudling",
            "branch": { "of": "base:human", "elements": ["base:water"], "beside": ["base:life"] },
            "traits": { "adjective": "Mud", "health": 10000, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000, "skin": "7d6248" },
            "types": [{ "type": "base:light-infantry", "figures": 2, "health": 27000, "blow": 28000, "mass": 30000, "radius": 14000, "size": 15000, "naturalArmour": 12 }]
          },
          {
            "id": "marsh:stiltfolk", "name": "Stilter",
            "branch": { "of": "base:dwarf", "cultures": ["marsh:delta"], "except": { "elements": ["base:fire"] } },
            "traits": { "adjective": "Stilter", "health": 10500, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000, "march": 12000 },
            "types": [
              { "type": "base:heavy-cavalry", "figures": 2, "health": 14500, "blow": 14500, "impact": 15000 },
              {
                "type": "base:heavy-infantry", "form": "tall", "follows": [{ "culture": "marsh:delta", "faith": "base:air" }],
                "people": "Tall Stilter", "adjective": "Tall Stilter", "figures": 2, "health": 19000, "blow": 19000, "mass": 15000
              },
              {
                "types": ["base:light-infantry", "base:heavy-infantry", "base:archer"], "form": "low", "follows": [{ "culture": "marsh:delta" }],
                "people": "Low Stilter", "adjective": "Low Stilter"
              }
            ]
          },
          {
            "id": "marsh:bellfolk", "name": "Bellfounder",
            "branch": { "of": "base:elf", "cultures": ["marsh:belltowers", "base:norse"], "except": { "elements": ["base:water"] } },
            "traits": { "adjective": "Bellfounder", "health": 9500, "blow": 10000, "interval": 9500, "shot": 10000, "range": 10000, "accuracy": 10000, "armour": 12000 }
          }
        ]
        """;

    /// <summary>The lists before a game always show exactly the races that are there under the chosen elements and in the chosen culture, and whoever is chosen follows them.</summary>
    private async Task ChooseWhoIsThere(string size)
    {
        main.StartSession(NewGame("Order"));
        string own = GameSession.ContentFolder;
        string folder = FolderWithBase();
        Directory.CreateDirectory(Path.Combine(folder, "marsh"));
        File.WriteAllText(Path.Combine(folder, "marsh", "pack.json"), """{ "id": "marsh", "name": "Marsh", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(folder, "marsh", "races.json"), RacesOfTheMarsh);
        File.WriteAllText(Path.Combine(folder, "marsh", "cultures.json"), CulturesOfTheMarsh);
        GameSession.ContentFolder = folder;
        GameContent content = GameSession.LoadContent();
        if (size.Length == 0)
        {
            await ChooseWhoStartsOnAMap();
        }

        await Press(Key.Escape);
        await Choose("New game");
        await Choose("Random world");
        await Choose("Choose your rivals");
        Select(Lists.ElementAt(FactionPicks.Names.Count), "1");
        Set(row: 1, "Any", "Any", "Any", "Any", "Any", "Any", "Any");
        await NextFrames();

        // The lists begin with whoever played last, and their culture can have other races.
        Select(CulturesOf(row: 0), "Celtic");
        Set(row: 0, "Fire", "Fire", "Elf", "Human", "Dwarf", "Celtic", "Shields");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human"], ["Elf", "Human", "Dwarf"]);
        Set(row: 0, "Water");
        CheckRaces(row: 0, ["Dwarf", "Mudling", "Reedling"], ["Reedling", "Mudling", "Dwarf"]);
        await NextFrames();
        Check(WordsInDialog().Any(text => text.Contains("Reed, Mud and Dwarven troops", StringComparison.Ordinal)), "the window speaks of those who will play");
        await OpenTheRaces($"{size}race-in-place-of-another");

        // Both elements together are the exception, and whoever is chosen already stays.
        Set(row: 0, "Water", "Life");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human", "Mudling", "Reedling"], ["Reedling", "Mudling", "Dwarf"]);
        Set(row: 0, "Water", "Life", "Reedling", "Elf", "Human");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human", "Mudling", "Reedling"], ["Reedling", "Elf", "Human"]);

        // The other order is the same. On the way there the faith has no Water for a moment, so nobody stays a Reedling.
        Set(row: 0, "Life", "Water");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human", "Mudling", "Reedling"], ["Elf", "Elf", "Human"]);
        Set(row: 0, "Life", "Water", "Reedling", "Elf", "Human");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human", "Mudling", "Reedling"], ["Reedling", "Elf", "Human"]);
        await NextFrames();
        await OpenTheRaces($"{size}races-beside-each-other");
        CheckRoom();
        Set(row: 0, "Life", "Fire");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human"], ["Elf", "Elf", "Human"]);

        // A culture that has no Dwarves does not list them either.
        Set(row: 0, "Life", "Fire", "Dwarf", "Elf", "Human", "Fen");
        CheckRaces(row: 0, ["Elf", "Human"], ["Elf", "Elf", "Human"]);
        Set(row: 0, "Water");
        CheckRaces(row: 0, ["Mudling", "Reedling"], ["Reedling", "Reedling", "Mudling"]);
        Set(row: 0, "Life", "Fire", "Elf", "Elf", "Human", "Celtic");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human"], ["Elf", "Elf", "Human"]);

        // A rival can leave the faith open. Then the lists show who is there as far as anybody has chosen.
        CheckRaces(row: 1, ["Any", "Dwarf", "Elf", "Human"], ["Any", "Any", "Any"]);
        Set(row: 1, "Any", "Water", "Mudling");
        CheckRaces(row: 1, ["Any", "Dwarf", "Mudling", "Reedling"], ["Mudling", "Any", "Any"]);
        Set(row: 1, "Any", "Any");
        CheckRaces(row: 1, ["Any", "Dwarf", "Elf", "Human"], ["Human", "Any", "Any"]);
        Set(row: 1, "Any", "Life");
        CheckRaces(row: 1, ["Any", "Dwarf", "Elf", "Human"], ["Human", "Any", "Any"]);

        await ChooseWhereSomebodyLives(size);
        CheckRoom();

        // The explanation of a squad says who they are, with the word of their faith.
        Set(row: 0, "Water", "Fire", "Reedling", "Mudling", "Reedling", "Celtic");
        await NextFrames();
        Control[] army = [.. Summary().Explained.Where(figure => figure.TooltipText.Contains("Steam ", StringComparison.Ordinal))];
        Check(army.Length > 0 && army.All(figure => figure.TooltipText.Contains("Reedling: They live where the water boils.", StringComparison.Ordinal)), "a squad says who its people are");
        Check(army.All(figure => figure.TooltipText.Contains("\nBy nature: spells of Water hurt them 15% less\n", StringComparison.Ordinal)), "and what spells hurt them less");
        Check(army.All(figure => figure.GetChild<Portrait>(0).Person.Look is { Skin: "c9b08a", Hair: "3a5a3a" }), "and they have the colours of their faith");
        await RestMouseOn(army[0]);
        await Photograph($"{size}people-of-a-faith");

        // Away from the figure, or its explanation would lie over whatever comes next.
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        if (size.Length == 0)
        {
            Window window = main.GetTree().Root;
            Vector2I usual = window.Size;
            window.Size = LeastScreen;
            Set(row: 0, "Water", "Life");
            await NextFrames();
            await OpenTheRaces("small-races-beside-each-other");
            CheckRoom();
            window.Size = usual;
            await NextFrames();
        }

        Set(row: 0, "Water", "Fire", "Reedling", "Mudling", "Dwarf", "Celtic", "Shields");
        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);
        GameSession session = main.Session!;
        FactionDef faction = session.FactionOf(session.HumanPlayer)!;
        Check(faction.Races.SequenceEqual(["marsh:reedfolk", "marsh:mudfolk", "base:dwarf"]), "the game begins with those who were chosen");
        Check(session.HumanArmies.Single().Squads.Select(squad => content.Units[squad.Unit]).All(unit => !unit.Conventional || unit.Race == "marsh:reedfolk"), "and the first pick leads");
        await Photograph($"{size}army-of-a-branch");
        await Choose("Recruit");
        await Choose("Mud troops");
        string mud = ButtonNamed("Mud Light Infantry").TooltipText;
        Check(mud.Contains("2 figures, each with 3105 health and 17 armour, 12 of it by nature\n", StringComparison.Ordinal), $"a type of a race has squads of its own size, and armour by nature, not \"{mud}\"");
        Check(!ButtonNamed("Mud Archer").TooltipText.Contains("by nature", StringComparison.Ordinal), "nobody else says anything about that");
        await Photograph($"{size}recruit-a-branch");
        await RestMouseOn(ButtonNamed("Mud Light Infantry"));
        await Photograph($"{size}armour-by-nature");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        if (size.Length > 0)
        {
            await WithTheLargestText(() => ReadLongExplanations(faction));
        }

        await Choose("Back");
        await RecruitForms(size);
        GameSession.ContentFolder = own;
        Directory.Delete(folder, recursive: true);

        // The names of cultures are too long for the largest text, and the list says all of them as soon as it opens.
        void CheckRoom()
        {
            CheckChoices(except: size.Length > 0 ? "Culture" : string.Empty);
            Rect2 panel = main.Dialog.Panel.GetGlobalRect();
            Check(Lists.All(list => list.GetGlobalRect() is var box && box.Position.X >= panel.Position.X && box.End.X <= panel.End.X), "the window has room for the lists of five races beside each other");
        }
    }

    /// <summary>However much there is to say about somebody, all of it is on the screen, also where there is the least room. The window with the recruits is open.</summary>
    private async Task ReadLongExplanations(FactionDef faction)
    {
        Button card = ButtonNamed("Mud Light Infantry");
        await RestMouseOn(card);
        await Photograph("largest-armour-by-nature");
        (Rect2 screen, Rect2 explanation) = (main.GetViewport().GetVisibleRect(), OpenExplanation());
        Check(screen.Encloses(explanation), $"the whole explanation is on the screen {screen}, not at {explanation}");

        // Somebody who has everything that a race of a pack can have by nature.
        GameContent content = GameSession.LoadContent();
        RaceDef race = content.Races["marsh:reedfolk"];
        race = race with
        {
            Traits = race.Traits! with { NaturalArmour = 5 },
            Resistance = content.Elements.Keys.Order(StringComparer.Ordinal).Index().ToDictionary(element => element.Item, element => element.Index % 3 == 0 ? 2500 : 500),
        };
        string end = string.Join('\n', card.TooltipText.Split('\n')[^2..]);
        const float Frame = 20;
        int lines = main.GetTree().Root.FindChildren("*", nameof(PopupPanel), recursive: true, owned: false).OfType<PopupPanel>()
            .Single(popup => popup.Visible && popup.ThemeTypeVariation == "TooltipPanel").GetChildren().OfType<Label>().Single().GetLineCount();
        int room = Mathf.FloorToInt((screen.Size.Y - Frame) * lines / (explanation.Size.Y - Frame));
        foreach (UnitDef type in content.Units.Values.Where(unit => unit is { Conventional: true, Race: "base:human" }))
        {
            string text = $"{EffectText.Describe(content, race.VersionOf(type), level: 1, new Goods(Food: 4, Drink: 4, Armaments: 2), owner: faction)}\n{end}";
            string[] broken = ExplanationMover.Broken(text, isNarrow: true, room).Split('\n');
            Check(text.Contains("\nBy nature: spells of ", StringComparison.Ordinal) && broken.Length <= room, $"{room} lines are enough for \"{string.Join(" / ", broken)}\"");
        }
    }

    /// <summary>A people that only one culture has leaves with another culture or element and comes back, and one can read where it lives.</summary>
    private async Task ChooseWhereSomebodyLives(string size)
    {
        OptionButton cultures = CulturesOf(row: 0);
        Set(row: 0, "Air", "Air", "Dwarf", "Elf", "Human", "Delta");
        CheckRaces(row: 0, ["Elf", "Human", "Stilter"], ["Stilter", "Elf", "Human"]);
        Set(row: 0, "Air", "Fire");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human"], ["Dwarf", "Elf", "Human"]);
        Check(cultures.TooltipText.Contains("\nDelta: Dwarf, Elf, Human (with other elements also Stilter)", StringComparison.Ordinal), $"one reads who else lives in a culture, not \"{cultures.TooltipText}\"");
        Set(row: 0, "Air", "Air");
        CheckRaces(row: 0, ["Elf", "Human", "Stilter"], ["Stilter", "Elf", "Human"]);
        Select(cultures, "Belltowers");
        CheckRaces(row: 0, ["Bellfounder", "Dwarf", "Human"], ["Dwarf", "Bellfounder", "Human"]);

        // The closed list has no room for such a long name, so one can read it in the explanation. All others say what they always say.
        OptionButton[] races = [.. ListsOf(row: 0).Skip(2).Take(FactionDef.RacePicks)];
        string[] explanations = [.. races.Select(list => list.TooltipText)];
        Check(explanations.SequenceEqual(["Primary race", "Secondary race: Bellfounder", "Tertiary race"]), $"a name that is cut off stands in the explanation, not \"{string.Join(", ", explanations)}\"");
        await RestMouseOn(races[1]);
        await Photograph($"{size}race-with-a-long-name");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        Select(cultures, "Delta");
        CheckRaces(row: 0, ["Elf", "Human", "Stilter"], ["Stilter", "Elf", "Human"]);
        Check(
            cultures.TooltipText.Split('\n').SequenceEqual(
                [
                    "Whom each culture has with these elements:", "Belltowers: Bellfounder, Dwarf, Human", "Celtic: Dwarf, Elf, Human", "Delta: Elf, Human, Stilter", "Fen: Elf, Human",
                    "Medieval European: Dwarf, Elf, Human", "Norse: Bellfounder, Dwarf, Human",
                ]),
            $"the list of cultures says whom each of them has, not \"{cultures.TooltipText}\"");
        await RestMouseOn(cultures);
        await Photograph($"{size}races-of-each-culture");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);

        // A rival can have a culture and leave the faith open.
        Set(row: 1, "Any", "Any", "Any", "Any", "Any", "Delta");
        CheckRaces(row: 1, ["Any", "Elf", "Human", "Stilter"], ["Any", "Any", "Any"]);
        Set(row: 1, "Any", "Any", "Stilter", "Any", "Any", "Any");
        CheckRaces(row: 1, ["Any", "Dwarf", "Elf", "Human"], ["Dwarf", "Any", "Any"]);
        Set(row: 1, "Any", "Any", "Any");

        // On the way there the faith has Water and Air for a moment, and whoever has come then stays.
        Set(row: 0, "Water", "Life");
        CheckRaces(row: 0, ["Elf", "Human", "Mudling", "Reedling", "Stilter"], ["Stilter", "Reedling", "Mudling"]);
        await NextFrames();
        await OpenTheRaces($"{size}five-races-of-a-culture");

        // Below everything else the window says what is special about the troops of each of them.
        Label about = Summary().GetChildren().OfType<Label>().First();
        string[] lines = about.Text.Split('\n')[^2..];
        Check(
            lines.SequenceEqual(
                [
                    "Stilter troops march 20% farther on the map. An army goes only as far as its slowest squad.",
                    "Mud troops have up to 12 armour by nature, on top of what they wear.",
                ]),
            $"one reads what they have by nature, not \"{string.Join(" / ", lines)}\"");
        Check(about.Text.Contains(" 10% more.\nReed troops resist by nature: spells of Water hurt them 15% less.\n", StringComparison.Ordinal), $"what a race resists stands below what the faith gives, not \"{about.Text}\"");

        // The spells stand below it, so its last lines are in sight as soon as the last one of them is.
        await ScrollTo(Summary().Explained[^1]);
        await Photograph($"{size}nature-of-a-race");
    }

    /// <summary>The form in the editor has the same lists.</summary>
    private async Task ChooseWhoStartsOnAMap()
    {
        await Press(Key.Escape);
        await Choose("New game");
        await Choose("Your own maps");
        await Choose("New map");
        await Choose("Open grass, 64 by 64");
        await Choose("Another faction");
        Select(CulturesOf(row: 0), "Celtic");
        Set(row: 0, "Fire", "Fire", "Elf", "Human", "Dwarf");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human"], ["Elf", "Human", "Dwarf"]);
        Set(row: 0, "Water");
        CheckRaces(row: 0, ["Dwarf", "Mudling", "Reedling"], ["Reedling", "Mudling", "Dwarf"]);
        await OpenTheRaces("editor-race-in-place-of-another");
        Set(row: 0, "Water", "Life");
        CheckRaces(row: 0, ["Dwarf", "Elf", "Human", "Mudling", "Reedling"], ["Reedling", "Mudling", "Dwarf"]);
        Select(CulturesOf(row: 0), "Delta");
        CheckRaces(row: 0, ["Elf", "Human", "Mudling", "Reedling", "Stilter"], ["Reedling", "Mudling", "Stilter"]);
        await Choose("Cancel");
        await Press(Key.Escape);
        await Choose("Leave the editor");
    }

    /// <summary>Takes a picture of the first list of races while it is open. It has to fit the screen with everybody in it.</summary>
    private async Task OpenTheRaces(string picture)
    {
        OptionButton list = ListsOf(row: 0).ElementAt(2);
        await ScrollTo(list);
        list.ShowPopup();
        await Photograph(picture);
        PopupMenu open = list.GetPopup();
        Check(open.Visible && open.ItemCount == list.ItemCount, "the list opens");
        Check(main.GetViewport().GetVisibleRect().Encloses(new Rect2(open.Position, open.Size)), $"all of the open list fits the screen, not {open.Position} and {open.Size}");
        open.Hide();
        await NextFrames();
    }

    private OptionButton CulturesOf(int row) => ListsOf(row).ElementAt(2 + FactionDef.RacePicks);

    /// <summary>All three lists of a faction have the same entries.</summary>
    private void CheckRaces(int row, string[] there, string[] chosen)
    {
        foreach (OptionButton list in ListsOf(row).Skip(2).Take(FactionDef.RacePicks))
        {
            string[] entries = [.. Enumerable.Range(0, list.ItemCount).Select(list.GetItemText)];
            Check(entries.SequenceEqual(there), $"the list has {string.Join(", ", there)}, not {string.Join(", ", entries)}");
            Check(!Enumerable.Range(0, list.ItemCount).Any(list.IsItemDisabled), "and everybody in it can be chosen");
        }

        string[] now = Chosen(row)[2..(2 + FactionDef.RacePicks)];
        Check(now.SequenceEqual(chosen), $"{string.Join(", ", chosen)} are chosen, not {string.Join(", ", now)}");
    }

    /// <summary>A new folder with the open set, to which a test can add packs.</summary>
    private static string FolderWithBase()
    {
        string folder = Directory.CreateTempSubdirectory("covenant-packs-").FullName;
        string own = GameSession.ContentFolder;
        foreach (string file in Directory.EnumerateFiles(Path.Combine(own, "base"), "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(folder, Path.GetRelativePath(own, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return folder;
    }
}
