using System.Collections.Frozen;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    private const string MudInfantry = "marsh:mudfolk-light-infantry";
    private const string MudArcher = "marsh:mudfolk-archer";

    /// <summary>
    /// Both cultures of docs/procedures/make-a-pack.md, each with a people of its own among the races, and one that has no Dwarves.
    /// The names of the others have letters that no name of the open set has.
    /// </summary>
    private const string CulturesOfTheMarsh = """
        [
          { "id": "marsh:delta", "name": "Delta", "races": ["base:human", "base:elf", "base:dwarf"] },
          { "id": "marsh:belltowers", "name": "Belltowers", "races": ["base:human", "base:elf", "base:dwarf"] },
          { "id": "marsh:fen", "name": "Fen", "races": ["base:human", "base:elf"] },
          { "id": "marsh:aeblefen", "name": "Æblefen", "races": ["base:human", "base:elf", "base:dwarf"] },
          { "id": "marsh:caldmere", "name": "Çaldmere", "races": ["base:human", "base:elf", "base:dwarf"], "customs": [{ "role": "missile", "change": { "range": 500 } }] },
          {
            "id": "marsh:lunamoor", "name": "Lūnamoor", "races": ["base:human", "base:elf", "base:dwarf"],
            "customs": [{ "role": "infantry", "change": { "armour": 2 } }, { "role": "cavalry", "change": { "speed": 500 } }]
          },
          { "id": "marsh:oremarsh", "name": "Öremarsh", "races": ["base:human", "base:elf", "base:dwarf"] },
          { "id": "marsh:stilwater", "name": "Štilwater", "races": ["base:human", "base:elf", "base:dwarf"] },
          { "id": "marsh:zelfen", "name": "Żelfen", "races": ["base:human", "base:elf", "base:dwarf"] }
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
            "types": [{ "type": "base:light-infantry", "figures": 2, "health": 27000, "blow": 28000, "mass": 30000, "radius": 14000, "size": 15000, "naturalArmour": 12 }],
            "learning": 9000
          },
          {
            "id": "marsh:stiltfolk", "name": "Stilter",
            "branch": { "of": "base:dwarf", "cultures": ["marsh:delta"], "except": { "elements": ["base:fire"] } },
            "traits": { "adjective": "Stilter", "health": 10500, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000, "march": 12000 },
            "learning": 8000,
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
            "traits": { "adjective": "Bellfounder", "health": 9500, "blow": 10000, "interval": 9500, "shot": 10000, "range": 10000, "accuracy": 10000, "armour": 12000 },
            "gift": { "attack": 400, "worth": 300 }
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
        ReadEveryName();
        if (size.Length == 0)
        {
            await ChooseWhoStartsOnAMap();
        }

        await MeetOneRival();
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
        await ReadWhatCulturesAreGoodAt(size);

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
        string mud = await ReadAbout(TitleOf(MudInfantry));
        Check(mud.Contains("Mud Light Infantry", StringComparison.Ordinal) && mud.Contains("2 figures, each with 3105 health and 17 armour, 12 of it by nature\n", StringComparison.Ordinal), $"a type of a race has squads of its own size, and armour by nature, not \"{mud}\"");
        await Photograph($"{size}armour-by-nature");
        Check(!(await ReadAbout(TitleOf(MudArcher))).Contains("by nature", StringComparison.Ordinal), "nobody else says anything about that");
        await Photograph($"{size}recruit-a-branch");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        if (size.Length > 0)
        {
            await WithTheLargestText(() => ReadLongExplanations(faction));
        }

        // These have the longest names of all. The window is as wide as the screen at most, and nothing is cut off.
        await Choose("Dwarven troops");
        await Photograph($"{size}recruit-long-names");
        ChoiceButton[] cards = [.. Find<Button>(main.Dialog).OfType<ChoiceButton>()];
        Check(cards.Length > 0 && cards.All(card => card.LeastWidth <= card.Size.X), "the words of all recruits fit on their cards");
        await Choose("Back");
        await RecruitForms(size);
        await LearnAtTheirOwnPace(size);
        await CarryTheirFaith(size);
        await MeetWhoHasJoined(size);
        await PlayWithLettersOfAnyLanguage(size);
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

    /// <summary>A closed list that has no room for the name of a race says it in its explanation. All others say what they always say.</summary>
    private async Task ReadALongName(string size)
    {
        // Large text has no room for all of it, and the usual one has.
        OptionButton[] races = [.. ListsOf(row: 0).Skip(2).Take(FactionDef.RacePicks)];
        CheckExplanations(races, size.Length > 0 ? "Bellfounder" : null);
        if (size.Length > 0)
        {
            await RestMouseOn(races[1]);
            await Photograph($"{size}race-with-a-long-name");
            await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        }

        // A name can also be too long for the usual text, but not for a screen that is wide enough.
        const string LongName = "Bellfounder of the Long Marsh";
        GameContent content = GameSession.LoadContent();
        content = content with { Races = content.Races.Values.Select(race => race.Id == "marsh:bellfolk" ? race with { Name = LongName } : race).ToFrozenDictionary(race => race.Id) };
        FactionPicks picks = new(content, new FactionWish("base:air", "base:air", "marsh:belltowers", ["base:dwarf", "marsh:bellfolk", "base:human"], Grip.Shield), canStayOpen: false, () => { });
        picks.Squeeze(isNarrow: true, spare: 0);
        CheckExplanations([.. picks.Lists.Skip(2).Take(FactionDef.RacePicks)], LongName);
        picks.Squeeze(isNarrow: false, spare: 900);
        CheckExplanations([.. picks.Lists.Skip(2).Take(FactionDef.RacePicks)], cut: null);
        foreach (OptionButton list in picks.Lists)
        {
            list.Free();
        }

        static void CheckExplanations(OptionButton[] lists, string? cut)
        {
            string[] explanations = [.. lists.Select(list => list.TooltipText)];
            Check(explanations.SequenceEqual(["Primary race", cut is null ? "Secondary race" : $"Secondary race: {cut}", "Tertiary race"]),
                $"only a name that is cut off stands in the explanation, not \"{string.Join(", ", explanations)}\"");
        }
    }

    /// <summary>However much there is to say about somebody, all of it is on the screen, also where there is the least room. The window with the recruits is open.</summary>
    private async Task ReadLongExplanations(FactionDef faction)
    {
        // What an explanation has room for is decided when the window opens.
        await Choose("Back");
        await Choose("Recruit");
        await ReadAbout(TitleOf(MudInfantry));
        await Photograph("largest-armour-by-nature");

        // The panel says it here, and an explanation says it of everybody who has joined already.
        UnitDef mud = main.Session!.Content.Units[MudInfantry];
        string all = EffectText.Describe(main.Session.Content, mud, level: 1, mud.Needs, owner: faction);
        ChoiceButton card = (ChoiceButton)ButtonNamed(TitleOf(MudArcher));
        card.TooltipText = all;
        await RestMouseOn(card);
        (Rect2 screen, Rect2 explanation) = (main.GetViewport().GetVisibleRect(), OpenExplanation());
        Check(screen.Encloses(explanation), $"the whole explanation is on the screen {screen}, not at {explanation}");
        await ClickThroughAnExplanation(card, all);
        card.TooltipText = all;
        await RestMouseOn(card);
        explanation = OpenExplanation();

        // Somebody who has everything that a race of a pack can have by nature.
        GameContent content = GameSession.LoadContent();
        RaceDef race = content.Races["marsh:reedfolk"];
        race = race with
        {
            Traits = race.Traits! with { NaturalArmour = 5 },
            Resistance = content.Elements.Keys.Order(StringComparer.Ordinal).Index().ToDictionary(element => element.Item, element => element.Index % 3 == 0 ? 2500 : 500),
            Gift = new GiftDef(450, 300),
            Learning = 8500,
        };
        content = content with { Races = content.Races.Values.Select(kept => kept.Id == race.Id ? race : kept).ToFrozenDictionary(kept => kept.Id) };
        string end = all.Split('\n')[^1];
        const float Frame = 20;
        int lines = main.GetTree().Root.FindChildren("*", nameof(PopupPanel), recursive: true, owned: false).OfType<PopupPanel>()
            .Single(popup => popup.Visible && popup.ThemeTypeVariation == "TooltipPanel").GetChildren().OfType<Label>().Single().GetLineCount();
        int room = Mathf.FloorToInt((screen.Size.Y - Frame) * lines / (explanation.Size.Y - Frame));
        foreach (UnitDef type in content.Units.Values.Where(unit => unit is { Conventional: true, Race: "base:human" }))
        {
            string text = $"{EffectText.Describe(content, race.VersionOf(type), level: 1, new Goods(Food: 4, Drink: 4, Armaments: 2), owner: faction)}\n{end}";
            string[] broken = ExplanationMover.Broken(text, isNarrow: true, room).Split('\n');
            Check(text.Contains("\nBy nature: +4.5% damage of Fire, +4.5% of Water, and spells of ", StringComparison.Ordinal)
                && text.Contains("\nLevel 1, learns 15% less than others\n", StringComparison.Ordinal) && broken.Length <= room, $"{room} lines are enough for \"{string.Join(" / ", broken)}\"");
        }
    }

    /// <summary>
    /// With large text a long explanation does not always find a place where the mouse is not. A click still reaches what lies below.
    /// The window with the recruits is open.
    /// </summary>
    /// <param name="card">In the middle of the screen, so that there is less room on both sides than a text needs that is twice as long.</param>
    private async Task ClickThroughAnExplanation(ChoiceButton card, string text)
    {
        await LeaveTheCards();
        card.TooltipText = $"{text}\n{text}";
        Vector2 mouse = card.GetGlobalRect().GetCenter();
        await MoveMouse(mouse, by: Vector2.One, held: 0);
        await main.ToSignal(main.GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        Check(OpenExplanation().HasPoint(mouse), $"there is no room for the explanation but over the mouse at {mouse}, not at {OpenExplanation()}");

        // The mouse does not move, because that alone would close the explanation.
        foreach (bool isDown in (bool[])[true, false])
        {
            main.GetTree().Root.Push(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = isDown, Position = mouse, GlobalPosition = mouse }, inLocalCoords: true);
        }

        await NextFrames();
        Check(card.IsLit && !Explanations.Any(), "a click on an explanation reaches the card below it");
        await LeaveTheCards();

        async Task LeaveTheCards()
        {
            await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
            await NextFrames();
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
        CheckPeoples(
            cultures.TooltipText, "Whom each culture has with these elements:",
            "Æblefen, Çaldmere, Celtic, Delta, Lūnamoor, Medieval European, Öremarsh, Štilwater, Żelfen: Dwarf, Elf, Human", "Belltowers, Norse: Bellfounder, Dwarf, Human", "Fen: Elf, Human",
            "With other elements also:", "Delta: Stilter");
        Set(row: 0, "Air", "Air");
        CheckRaces(row: 0, ["Elf", "Human", "Stilter"], ["Stilter", "Elf", "Human"]);
        Select(cultures, "Belltowers");
        CheckRaces(row: 0, ["Bellfounder", "Dwarf", "Human"], ["Dwarf", "Bellfounder", "Human"]);
        await NextFrames();
        CheckChoices(except: size.Length > 0 ? "Culture" : string.Empty);
        await ReadALongName(size);
        Select(cultures, "Delta");
        CheckRaces(row: 0, ["Elf", "Human", "Stilter"], ["Stilter", "Elf", "Human"]);
        CheckPeoples(
            cultures.TooltipText, "Whom each culture has with these elements:",
            "Æblefen, Çaldmere, Celtic, Lūnamoor, Medieval European, Öremarsh, Štilwater, Żelfen: Dwarf, Elf, Human", "Belltowers, Norse: Bellfounder, Dwarf, Human", "Delta: Elf, Human, Stilter",
            "Fen: Elf, Human");

        // Without the one that has no Dwarves, all of them have the same people under some elements.
        GameContent content = GameSession.LoadContent();
        content = content with { Cultures = content.Cultures.Values.Where(culture => culture.Id != "marsh:fen").ToFrozenDictionary(culture => culture.Id) };
        CheckPeoples(
            CultureText.AboutPeoples(content, [Fire, "base:water"]), "Whom each culture has with these elements:", "All cultures: Dwarf, Mudling, Reedling",
            "With other elements also:", "Belltowers, Norse: Bellfounder", "Delta: Stilter");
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
        string[] lines = about.Text.Split('\n')[^3..];
        Check(
            lines.SequenceEqual(
                [
                    "Stilter troops march 20% farther on the map. An army goes only as far as its slowest squad.",
                    "Plain Reed troops move 4% faster in battle and Great Reed troops 5% faster.",
                    "Mud light infantry have 12 armour by nature, on top of what they wear.",
                ]),
            $"one reads what they have by nature, not \"{string.Join(" / ", lines)}\"");
        Check(
            about.Text.Contains("\nYou recruit Stilter, Reed and Mud troops, who keep 80% of their experience, but Mud troops only 72% and Stilter troops only 64%.\n", StringComparison.Ordinal),
            $"and how fast they learn, not \"{about.Text}\"");
        Check(about.Text.Contains(" 10% more.\nReed troops resist by nature: spells of Water hurt them 15% less.\n", StringComparison.Ordinal), $"what a race resists stands below what the faith gives, not \"{about.Text}\"");

        // The spells stand below it, so its last lines are in sight as soon as the last one of them is.
        await ScrollTo(Summary().Explained[^1]);
        await Photograph($"{size}nature-of-a-race");
    }

    /// <summary>Compares the explanation of the list of cultures. The names in it do not break, so their spaces are others than usual.</summary>
    private static void CheckPeoples(string text, params string[] lines) =>
        Check(text.Replace('\u00a0', ' ').Split('\n').SequenceEqual(lines), $"the list of cultures says \"{string.Join(" | ", lines)}\", and not \"{text.Replace("\n", " | ", StringComparison.Ordinal)}\"");

    /// <summary>
    /// The open list has all cultures in the order of their letters, and each entry says what that culture is good at. With the
    /// largest text all of it fits the smallest screen.
    /// </summary>
    private async Task ReadWhatCulturesAreGoodAt(string size)
    {
        Window window = main.GetTree().Root;
        Vector2I usual = window.Size;
        if (size.Length > 0)
        {
            window.Size = LeastScreen;
            await NextFrames();
        }

        string[] names = ["Æblefen", "Belltowers", "Çaldmere", "Celtic", "Delta", "Fen", "Lūnamoor", "Medieval European", "Norse", "Öremarsh", "Štilwater", "Żelfen"];
        string[] own = [.. Enumerable.Range(0, CulturesOf(row: 0).ItemCount).Select(CulturesOf(row: 0).GetItemText)];
        Check(own.SequenceEqual(names), $"the cultures stand in the order of their letters, not {string.Join(", ", own)}");
        names = [.. names.Prepend("Any")];
        await OpenList(CulturesOf(row: 1), $"{size}cultures", async open =>
        {
            Check(Enumerable.Range(0, open.ItemCount).Select(open.GetItemText).SequenceEqual(names), "a rival can have any of them");
            await RestMouseOnEntry(open, Array.IndexOf(names, "Celtic"), "Celtic troops move 8% faster, do 5% more damage and have 4 less armour.");
            await RestMouseOnEntry(open, Array.IndexOf(names, "Lūnamoor"), "Lūnamoor infantry have 2 more armour.\nLūnamoor riders move 5% faster.");
            await SavePicture($"{size}what-a-culture-is-good-at");
            await RestMouseOnEntry(open, Array.IndexOf(names, "Żelfen"), "Żelfen troops fight as usual.");
        });
        window.Size = usual;
        await NextFrames();
    }

    /// <summary>Letters that the typeface of headings lacks can be read wherever names stand, and they are still there after saving and loading.</summary>
    private async Task PlayWithLettersOfAnyLanguage(string size)
    {
        // The rival has the usual name of this faith, so the player's gets that of the culture in front.
        await MeetOneRival();
        string[] rival = EntriesFor(ReadyMade("Order"));
        SetAll(row: 1, rival);
        SetAll(row: 0, rival);
        Select(CulturesOf(row: 0), "Lūnamoor");
        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);
        GameSession session = main.Session!;
        Check(session.NameOf(session.HumanPlayer) == "Lūnamoor Order", $"the culture tells two factions of one faith apart, not '{session.NameOf(session.HumanPlayer)}'");
        Site capital = session.HumanPlaces.Single();
        Arrange(session, () => capital.Name = "Lūnamoor");
        await LookAt(capital);
        await Photograph($"{size}letters-of-any-language");
        await Click(Find<LinkButton>(main).Single().GetGlobalRect().GetCenter());
        Check(WordsInDialog().Contains("Your people: Lūnamoor Order"), "the heading has the name");
        await Photograph($"{size}letters-of-any-language-in-a-heading");
        await Choose("Back");
        await SaveAndLoad();
        Check(SaveFile.Describe(GameSession.QuickSave) is { Leader: "Lūnamoor Order" }, "the saved game has the name");
        Check(main.Session!.NameOf(main.Session.HumanPlayer) == "Lūnamoor Order" && main.Session.HumanPlaces.Single().Name == "Lūnamoor", "and so has the loaded one");
    }

    /// <summary>Opens the window before a random world, and chooses rivals in it.</summary>
    private async Task MeetOneRival()
    {
        await Press(Key.Escape);
        await Choose("New game");
        await Choose("Random world");
        await Choose("Choose your rivals");
        Select(Lists.ElementAt(FactionPicks.Names.Count), "1");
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

    /// <summary>Takes a picture of the first list of races while it is open.</summary>
    private Task OpenTheRaces(string picture) => OpenList(ListsOf(row: 0).ElementAt(2), picture, _ => Task.CompletedTask);

    /// <summary>Takes a picture of a list while it is open. It has to fit the screen with all of its entries.</summary>
    /// <param name="use">What happens while it is open.</param>
    private async Task OpenList(OptionButton list, string picture, Func<PopupMenu, Task> use)
    {
        await ScrollTo(list);
        list.ShowPopup();
        await Photograph(picture);
        PopupMenu open = list.GetPopup();
        Check(open.Visible && open.ItemCount == list.ItemCount, "the list opens");
        Check(main.GetViewport().GetVisibleRect().Encloses(new Rect2(open.Position, open.Size)), $"all of the open list fits the screen, not {open.Position} and {open.Size}");
        await use(open);
        open.Hide();
        await NextFrames();
    }

    /// <summary>Waits until an entry of an open list explains itself. That stands beside the list, so that all of its entries can still be read.</summary>
    private async Task RestMouseOnEntry(PopupMenu open, int entry, string text)
    {
        Rect2 list = new(open.Position, open.Size);
        Rect2 explanation = await RestMouseAt(list.Position + (list.Size * new Vector2(0.5f, (entry + 0.5f) / open.ItemCount)), open.GetItemText(entry), text);
        Check(!explanation.Intersects(list), $"the explanation of '{open.GetItemText(entry)}' at {explanation} does not lie on the list at {list}");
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

    /// <summary>
    /// The content of another folder and its first map. Whoever loads the maps later, with the own folder back in its place, reads those of
    /// other packs, and a map can need people, troops and places that only its own pack has.
    /// </summary>
    private static (GameContent Content, MapFile Map) LoadFrom(string folder)
    {
        string own = GameSession.ContentFolder;
        GameSession.ContentFolder = folder;
        GameContent content = GameSession.LoadContent();
        MapFile map = GameSession.LoadMaps(content)[0];
        GameSession.ContentFolder = own;
        return (content, map);
    }
}
