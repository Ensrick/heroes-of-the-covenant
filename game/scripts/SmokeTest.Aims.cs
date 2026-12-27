using System.Collections.Frozen;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Buildings that have to wait for others: what their cards say about the way there, and the goal for which the list at the left names the next step.</summary>
internal sealed partial class SmokeTest
{
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task AimAtBuildings(string pictures)
    {
        await ShowElevenDistricts(pictures);
        await FollowTheWayToAGoal(pictures);
        await BuildTwoWaysAtOnce(pictures);
    }

    /// <summary>A trial, never for the game: what the picture of a town with two more districts looks like, by itself and with a fourth row behind.</summary>
    private async Task ShowElevenDistricts(string pictures)
    {
        GameContent usual = GameSession.LoadContent();
        List<DistrictDef> districts = [.. usual.Districts.Values];
        List<BuildingDef> buildings = [.. usual.Buildings.Values, .. Steps("Tavern", "base:thieves-guild", []), .. Steps("Intelligence", "base:thieves-guild", [])];
        AddDistrict("Warriors and mages", DistrictShape.Barracks, "Monument", "base:warriors-hall", ["Elite barracks", "Magic stables", "Academy"]);
        AddDistrict("Thieves and mages", DistrictShape.Range, "Shared hall", "base:thieves-hall", ["Elite range", "Scrying chamber", "Academy of both"]);
        GameContent content = usual with
        {
            Districts = districts.ToFrozenDictionary(district => district.Id),
            Buildings = buildings.ToFrozenDictionary(building => building.Id),
        };
        MapFile map = GameSession.LoadMaps(content)[0];
        GameSession session = GameSession.OnMap(content, map, map.Starts.ToList().FindIndex(start => start.Faction.Name == "Order"), seed: 1, content.Rules.Difficulties.First(level => level.IsFair));
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Site capital = session.HumanPlaces.Single();
        Arrange(session, () =>
        {
            GiveGold(session, 2000);
            capital.Buildings.AddRange(["base:warriors-hall-2", "base:thieves-hall-2", "base:mages-tower", "base:mages-tower-2", "base:barracks", "base:light-armoury", "base:weaponsmith", "base:range",
                "base:library", "base:summoning-circle", "test:tavern-1", "test:monument", "test:elite-barracks-1"]);
        });
        foreach (int rows in (int[])[3, 4])
        {
            TownPlan.MostRowsBehind = rows;
            await LookAt(capital);
            await Choose("Enter town");
            await Choose("Warriors and mages");
            Check(ButtonNamed("Thieves and mages").IsVisibleInTree(), "the town shows all eleven districts");
            await Photograph($"{pictures}eleven-districts-{rows}-rows");
            await Press(Key.Escape);
        }

        TownPlan.MostRowsBehind = 3;

        void AddDistrict(string name, DistrictShape shape, string main, string hall, string[] services)
        {
            string id = IdOf(name);
            districts.Add(new DistrictDef(id, name, shape, IdOf(main)));
            buildings.Add(new BuildingDef(IdOf(main), main, id, 2, 100, 6, Fame: 1, Asks: [new AskDef([hall], 2), new AskDef(["base:mages-tower"], 2)]));
            buildings.AddRange(services.SelectMany(service => Steps(service, id, [])));
        }

        static IEnumerable<BuildingDef> Steps(string name, string district, AskDef[] asks) => Enumerable.Range(1, 3).Select(step => new BuildingDef(
            $"{IdOf(name)}-{step}", step == 1 ? name : $"{name} {new string('I', step)}", district, step, 50 + (step * 50), 2 + (step * 2), step == 1 ? null : $"{IdOf(name)}-{step - 1}", Healing: 100,
            Asks: asks.Length == 0 ? null : asks, Rebuilds: step > 1));

        static string IdOf(string name) => $"test:{name.ToLowerInvariant().Replace(' ', '-')}";
    }

    /// <summary>
    /// Everything that has to wait says what comes first and what all of it takes. A click makes it the goal, and the list at the
    /// left leads to one step after the other until it stands.
    /// </summary>
    private async Task FollowTheWayToAGoal(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        GameContent content = session.Content;
        Player player = campaign.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        (BuildingDef tower, BuildingDef circle, BuildingDef tamers) = (content.Buildings["base:mages-tower"], content.Buildings["base:summoning-circle"], content.Buildings["base:tamers"]);
        (string build, string goal) = ($"Build: {capital.Name}", $"For the {tamers.Name}");
        Arrange(session, () => GiveGold(session, 2000));
        await LookAt(capital);
        Check(player.Goal is null && RowOf(build) is not null, $"without a goal the list only says that something can be built: {RowsInTheList()}");
        await Choose("Enter town");
        await ReadTheWayToEverything(campaign, capital, pictures);

        // A click on what has to wait makes it the goal and shows what comes first.
        await ShowGuildOf(tamers);
        Check(CardOf(tamers) is { Disabled: false, IsLink: true } card && card.Words.StartsWith($"First: {tower.Name}\n{ConstructionText.CostOf(tamers.Price, tamers.Turns)}\n", StringComparison.Ordinal),
            $"the card names what can be built first, not \"{CardOf(tamers).Words}\"");
        await RestMouseOn(CardOf(tamers));
        await Photograph($"{pictures}way-to-building");
        await Choose(tamers.Name);
        await IsLedTo(capital, tower);
        Check(player.Goal == new BuildingGoal(capital.Id, tamers.Id), $"a click makes it the goal, not {player.Goal}");
        Check(main.Message == $"Your goal: {tamers.Name}. First: {tower.Name}, {ConstructionText.CostOf(tower.Price, tower.Turns)}.", $"the top line says what comes first, not \"{main.Message}\"");
        Check(CardOf(tamers).Words.Contains("\nYour goal\n", StringComparison.Ordinal), $"the card says that it is the goal, not \"{CardOf(tamers).Words}\"");
        await Photograph($"{pictures}goal-in-town");
        await Press(Key.Escape);

        // The line for it takes the place of the one that only says that something can be built.
        await CheckNewsInTheList(goal, $"{tower.Name}, {tower.Price} gold");
        Check(main.TurnList.Rows.First(row => row.Kind == TurnRowKind.Order).Text == goal && RowOf(build) is null, $"it is the first thing to do in this turn, and the only line about building there: {RowsInTheList()}");
        CheckThatGoalsFit(content, goal);
        await Photograph($"{pictures}goal");
        bool asked = Settings.AsksBeforeEndTurn;
        Settings.AsksBeforeEndTurn = true;
        await Press(Key.Space);
        Check(SaidInDialog($"{goal}: {tower.Name}, {tower.Price} gold"), $"the window before the turn ends says it too, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph($"{pictures}goal-still-open");
        await Press(Key.Escape);
        Settings.AsksBeforeEndTurn = asked;
        RowOf(goal)!.Pressed!();
        await IsLedTo(capital, tower);
        await Press(Key.Escape);

        // Without the gold it is nothing to do now, but it stays the goal.
        Arrange(session, () => GiveGold(session, tower.Price - 5));
        await LookAt(capital);
        await CheckNewsInTheList(goal, $"{tower.Name}: 5 gold missing");
        Check(RowOf(goal)!.Kind == TurnRowKind.Goal, "what costs too much is nothing to do in this turn");
        Arrange(session, () => GiveGold(session, 2000));
        await LookAt(capital);
        await Choose("Enter town");
        await ShowGuildOf(tower);
        await Choose(tower.Name);
        Check(CardOf(tamers).Words.StartsWith($"First: {tower.Name} ({tower.Turns}\u00a0turns)\n", StringComparison.Ordinal), $"what is under way says for how long, not \"{CardOf(tamers).Words}\"");
        await Photograph($"{pictures}goal-under-way");
        await Press(Key.Escape);
        await CheckNewsInTheList(goal, $"{tower.Name}: {tower.Turns} turns left");

        // The news of a building say what it opens, as many as one line has room for, and the line goes on to the next step.
        while (!capital.Buildings.Contains(tower.Id))
        {
            await EndTurn();
        }

        string news = RowOf($"Built: {tower.Name}")?.Detail ?? string.Empty;
        Check(news.Split('\n') is [var where, var joining, var opened] && where == $"At {capital.Name}" && joining.StartsWith("Can join now: ", StringComparison.Ordinal)
            && opened.StartsWith("Opens: ", StringComparison.Ordinal) && (opened.Contains(circle.Name, StringComparison.Ordinal) || opened.EndsWith(" more", StringComparison.Ordinal)), $"the news say who can join and what can be built now, not \"{news}\"");

        // A click on them leads to it. After that the top line is empty, and only then the largest text leaves room for the list.
        RowOf($"Built: {tower.Name}")!.Pressed!();
        await IsLedTo(capital, tower);
        await Press(Key.Escape);
        await CheckNewsInTheList($"Built: {tower.Name}", news);
        await CheckNewsInTheList(goal, $"{circle.Name}, {circle.Price} gold");
        await Photograph($"{pictures}goal-goes-on");

        // Whoever does not want it any more puts it away, in the list or on its card.
        RowOf(goal)!.Hide!();
        Check(player.Goal is null && RowOf(goal) is null && main.Message == "You have no goal any more.", $"a right-click puts the goal away: {player.Goal}, \"{main.Message}\"");
        await LookAt(capital);
        await Choose("Enter town");
        await ShowGuildOf(tamers);
        await Choose(tamers.Name);
        await CheckTheListMarks(circle);
        await Choose(tamers.Name);
        Check(player.Goal is null, "so does a second click on its card");
        await Choose(tamers.Name);
        await Press(Key.Escape);

        // With nothing else missing, the line is about the building itself. Once that is under way, another line says so.
        Arrange(session, () => capital.Buildings.Add(circle.Id));
        await LookAt(capital);
        await CheckNewsInTheList(goal, $"{tamers.Price} gold");
        RowOf(goal)!.Pressed!();
        await CheckTheListMarks(tamers);
        Check(CardOf(tamers).Words.StartsWith($"{ConstructionText.CostOf(tamers.Price, tamers.Turns)}\nYour goal\n", StringComparison.Ordinal), $"now it can be built, not \"{CardOf(tamers).Words}\"");
        await Choose(tamers.Name);
        await Press(Key.Escape);
        Check(player.Goal is not null && RowOf(goal) is null && RowOf($"Being built: {capital.Name}") is not null, $"one line says when it stands: {RowsInTheList()}");
        while (!capital.Buildings.Contains(tamers.Id))
        {
            await EndTurn();
        }

        Check(player.Goal is null && RowOf($"Built: {tamers.Name}") is not null, $"a goal that stands is none any more: {RowsInTheList()}");

        // What could begin at once for more gold can be a goal as well, and a saved game keeps it.
        BuildingDef library = content.Buildings["base:library"];
        Arrange(session, () => GiveGold(session, 0));
        await LookAt(capital);
        await Choose("Enter town");
        await ShowGuildOf(library);
        await Choose(library.Name);
        await CheckTheListMarks(library);
        Check(main.Message == $"Your goal: {library.Name}, {ConstructionText.CostOf(library.Price, library.Turns)}.", $"the top line says what it takes, not \"{main.Message}\"");
        await Press(Key.Escape);
        await Press(Key.F5);
        await Press(Key.F9);
        await WaitUntil(() => main.IsPlayersTurn);
        Check(main.Session != session && main.Session!.Truth.State.Players[main.Session.HumanPlayer].Goal == new BuildingGoal(capital.Id, library.Id), "a saved game keeps the goal");
        await LookAt(capital);
        await Choose("Enter town");
        await Press(Key.Escape);
        await CheckNewsInTheList($"For the {library.Name}", $"{library.Price} gold missing");
    }

    /// <summary>The first card of every guild is its main building, and the explanation of all that has to wait names every step with its price and its turns.</summary>
    private async Task ReadTheWayToEverything(Campaign campaign, Site town, string pictures)
    {
        GameContent content = campaign.Content;
        BuildingDef? longest = null;
        foreach (IGrouping<string, BuildingDef> district in campaign.BuildingsFor(town).GroupBy(building => building.District).ToArray())
        {
            await ShowGuildOf(district.First());
            BuildingCard[] cards = [.. Find<Button>(main.TownScreen).OfType<BuildingCard>()];
            Check(!district.Any(content.IsMain) || (content.IsMain(district.First()) && cards[0].Text == content.FirstOf(district.Key)!.Name), $"the list of '{district.Key}' begins with its main building, not with '{cards[0].Text}'");
            foreach (BuildingDef building in district.Where(building => campaign.WhyNot(town, building).Any(lack => lack.Kind == LackKind.Building)))
            {
                IReadOnlyList<BuildingDef> way = content.NeededFor(building, town.Buildings);
                string[] lines = CardOf(building).TooltipText.Split('\n');
                Check(way.Count > 1 && way.All(step => lines.Contains($"{step.Name}: {ConstructionText.CostOf(step.Price, step.Turns)}")), $"the explanation of '{building.Name}' names all {way.Count} steps, not \"{string.Join(" | ", lines)}\"");
                Check(lines.Contains($"What it takes: {EffectText.Gold(way.Sum(step => step.Price))} gold, at least {ConstructionText.Turns(Earliest(building))}"), $"and what they take together, not \"{string.Join(" | ", lines)}\"");
                Goods upkeep = Goods.Sum(way.Select(step => step.Needs));
                Check(lines[^1] == "A click makes it your goal." && lines[^2].StartsWith("Upkeep: ", StringComparison.Ordinal) == (upkeep != default) && (upkeep == default || lines[^2] == $"Upkeep: {EffectText.Amounts(0, upkeep)} per turn"),
                    $"and their upkeep on a line of its own, not \"{string.Join(" | ", lines)}\"");
                Check(building.Pays || !way.Any(step => step.Pays), $"nobody needs what only pays for '{building.Name}'");
                longest = longest is null || lines.Length > LinesOf(longest) ? building : longest;
            }

            int LinesOf(BuildingDef building) => content.NeededFor(building, town.Buildings).Count + 4;

            // Whatever does not wait for each other is built at the same time, like a hall and the workshops that need the one before.
            int Earliest(BuildingDef building) => building.Turns + content.NeededFor(building, town.Buildings).SkipLast(1).Select(Earliest).DefaultIfEmpty(0).Max();
        }

        // The longest explanation of all can still be read to its end.
        await ShowGuildOf(longest!);
        await ScrollTo(CardOf(longest!));
        await RestMouseOn(CardOf(longest!));
        Rect2 explanation = OpenExplanation();
        Check(main.GetViewport().GetVisibleRect().Grow(1).Encloses(explanation), $"all of the explanation of '{longest!.Name}' is on the screen, not only a part of {explanation}");
        await Photograph($"{pictures}longest-way");
    }

    /// <summary>Whatever spells or recruits a faction has, the explanation of all that has to wait fits on a screen with the largest text.</summary>
    private static void MeasureEveryWay()
    {
        const int MostLines = 16;
        const int Letters = 46;
        GameContent content = GameSession.LoadContent();
        IReadOnlyList<FactionDef> factions = content.ReadyMadeFactions();
        MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(factions.Count), factions), seed: 1);
        for (int start = 0; start < factions.Count; start++)
        {
            GameSession session = GameSession.OnMap(content, map, start, seed: 1, content.Rules.Difficulties.First(level => level.IsFair));
            PlayerView view = session.View;
            Site town = session.HumanPlaces.First(site => view.PlaceOf(site).HasGuilds);
            foreach (BuildingDef building in view.BuildingsFor(town).Where(building => view.WhyNot(town, building).Any(lack => lack.Kind == LackKind.Building)))
            {
                string[] lines = Widgets.Wrapped($"{BuildingText.Explain(view, town, building)}\nA click makes it your goal.", Letters).Split('\n');
                Check(lines.Length <= MostLines, $"the explanation of '{building.Name}' for {factions[start].Name} has {MostLines} lines at most, not {lines.Length}: {string.Join(" | ", lines)}");
            }
        }
    }

    /// <summary>
    /// A building can need two others that do not need each other. Whoever aims at it is led to the second one while the first one is
    /// under way. Only the best workshops do so in the game itself, so this scene has content of its own.
    /// </summary>
    private async Task BuildTwoWaysAtOnce(string pictures)
    {
        GameContent usual = GameSession.LoadContent();
        BuildingDef tamers = usual.Buildings["base:tamers"] with { Asks = [new AskDef(["base:summoning-circle"]), new AskDef(["base:stables"])] };
        GameContent content = usual with { Buildings = usual.Buildings.Values.ToFrozenDictionary(building => building.Id, building => building.Id == tamers.Id ? tamers : building) };
        MapFile map = GameSession.LoadMaps(content)[0];
        GameSession session = GameSession.OnMap(content, map, map.Starts.ToList().FindIndex(start => start.Faction.Name == "Order"), seed: 1, content.Rules.Difficulties.First(level => level.IsFair));
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Player player = session.Truth.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        (BuildingDef tower, BuildingDef circle, BuildingDef stables) = (content.Buildings["base:mages-tower"], content.Buildings["base:summoning-circle"], content.Buildings["base:stables"]);
        Arrange(session, () => GiveGold(session, 2000));
        await LookAt(capital);
        await Choose("Enter town");
        await ShowGuildOf(tamers);
        string[] lines = CardOf(tamers).TooltipText.Split('\n');
        int turns = Math.Max(tower.Turns + circle.Turns, stables.Turns) + tamers.Turns;
        Check(lines.Contains($"What it takes: {tower.Price + circle.Price + stables.Price + tamers.Price} gold, at least {ConstructionText.Turns(turns)}"), $"what can be built at the same time takes no longer, not \"{string.Join(" | ", lines)}\"");
        await RestMouseOn(CardOf(tamers));
        await Photograph($"{pictures}two-ways");
        await Choose(tamers.Name);
        await NextFrames();
        BuildingDef first = main.TownScreen.Marked!.Text == tower.Name ? tower : stables;
        BuildingDef second = first == tower ? stables : tower;
        await CheckTheListMarks(first);
        await Choose(first.Name);
        await ShowGuildOf(tamers);
        Check(CardOf(tamers).Words.StartsWith($"First: {second.Name}\n", StringComparison.Ordinal), $"while the {first.Name} is under way the card names the {second.Name}, not \"{CardOf(tamers).Words}\"");
        await Press(Key.Escape);
        await CheckNewsInTheList($"For the {tamers.Name}", $"{second.Name}, {second.Price} gold");
        RowOf($"For the {tamers.Name}")!.Pressed!();
        await CheckTheListMarks(second);
        await Choose(second.Name);
        await Press(Key.Escape);
        BuildingDef sooner = first.Turns <= second.Turns ? first : second;
        await CheckNewsInTheList($"For the {tamers.Name}", $"{sooner.Name}: {sooner.Turns} turns left");
    }

    /// <summary>Whatever the player aims at, and whatever comes next, both lines can be read to their ends.</summary>
    private void CheckThatGoalsFit(GameContent content, string goal)
    {
        Button row = Find<Button>(main.TurnList).Single(button => button.Text == goal);
        Label below = Find<Label>(row).Single();
        float room = row.Size.X - row.GetThemeStylebox("normal").GetMinimumSize().X;
        foreach (BuildingDef building in content.Buildings.Values)
        {
            Check(WidthOf(row, $"For the {building.Name}") <= room, $"the line for the goal '{building.Name}' is not cut off");
            foreach (string step in (string[])[$"{building.Name}, {building.Price} gold", $"{building.Name}: {building.Price} gold missing", $"{building.Name}: {ConstructionText.Turns(building.Turns)} left"])
            {
                Check(WidthOf(below, step) <= below.Size.X, $"\"{step}\" is not cut off");
            }
        }
    }

    /// <summary>How wide these words are in the letters of a control, without the margins around them.</summary>
    private static float WidthOf(Control control, string words) => control.GetThemeFont("font").GetStringSize(words, fontSize: control.GetThemeFontSize("font_size")).X;

    /// <summary>The list of the town marks a building. The plate in the picture is another matter: with the largest text there are plots that leave it hardly any room.</summary>
    private async Task CheckTheListMarks(BuildingDef building)
    {
        await NextFrames();
        Check(main.TownScreen.Town is not null && main.TownScreen.Marked?.Text == building.Name, $"the list marks the {building.Name}, not '{main.TownScreen.Marked?.Text}'");
    }

    /// <summary>Opens the list of the guild to which a building belongs. On a low screen the names of the guilds are only there while the picture has its turn.</summary>
    private async Task ShowGuildOf(BuildingDef building)
    {
        if (main.TownScreen.TabOf(TownPart.Picture) is { ButtonPressed: false } tab && tab.IsVisibleInTree())
        {
            await Open(TownPart.Picture);
        }

        await Choose(main.Session!.Content.Districts[building.District].Name);
    }

    private BuildingCard CardOf(BuildingDef building) => Find<Button>(main.TownScreen).OfType<BuildingCard>().Single(card => card.Text == building.Name);

    private TurnRow? RowOf(string text) => main.TurnList.Rows.FirstOrDefault(row => row.Text == text);

    private string RowsInTheList() => string.Join(" | ", main.TurnList.Rows.Select(row => $"{row.Text}: {row.Detail}"));
}
