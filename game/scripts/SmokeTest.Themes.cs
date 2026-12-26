using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Everybody whom the player meets, and everybody who joins them, has a name and a line. Each place where one reads of them is in a
/// picture, and there is another one with the largest text.
/// </summary>
internal sealed partial class SmokeTest
{
    private async Task HearOfEverybody(string pictures)
    {
        await SeeBandsCome(pictures);
        await StopForABand(pictures);
        await FightABand(pictures);
        await LoseAPlaceToABand(pictures);
        await SeeWhoHoldsPlaces(pictures);
        await SeeWhoIsGone(pictures);
        await ReadOfRecruits(pictures);
    }

    /// <summary>
    /// A band comes out of the dark while the others move, when nobody would notice. The list says so once, a click on it leads there,
    /// and so does the message. Where many come at once, only the closest two do.
    /// </summary>
    private async Task SeeBandsCome(string pictures)
    {
        (GameSession session, Army ours) = await BeginWithBands();
        Army trolls = AddBand(session, "base:troll-cave", TilesAround(session, ours.Position).First(tile => !session.View.IsInSight(tile)), squads: 8, level: 5);
        Check(session.View.FindArmy(trolls.Id) is null && NewsOfBands().Length == 0, "nobody sees a band in the dark, or hears of it");
        await EndTurn();
        (string name, string line, int strength) = WordsOf(session, trolls);
        Check(session.View.FindArmy(trolls.Id) is not null && NewsOfBands().SequenceEqual([$"{name} in sight"]), $"the player hears of the band that has come, not of \"{string.Join(" | ", NewsOfBands())}\"");
        CheckTheMessageShows(main.Message);
        Check(
            main.Message.Contains($"{name} in sight, strength {strength}.", StringComparison.Ordinal) && main.Message.Contains(line, StringComparison.Ordinal) != main.Dialog.IsCrowded,
            $"the message says what one sees of it if there is room for that, not \"{main.Message}\"");
        await Photograph(pictures + "band-in-sight");
        await CheckNewsInTheList($"{name} in sight", $"Strength {strength}");
        await Pick($"{name} in sight");
        CheckTheMessageShows($"{name}, strength {strength}. {line}");
        await Photograph(pictures + "band-in-the-list");

        // The plate at the mouse has the same words, as long as there is room for them.
        await ReadThePlate(trolls.Position, $"{name}: strength {strength}", main.Dialog.IsCrowded ? string.Empty : line);
        await Photograph(pictures + "band-under-the-mouse");
        await ClickOnArmy(trolls.Position);
        CheckTheMessageShows($"{name}, strength {strength}. {line}");

        // The first ones are too weak now to attack. The others are strong and slow, so they come close and no farther.
        Arrange(session, () => trolls.Squads.RemoveRange(1, trolls.Squads.Count - 1));
        Arrange(session, () => trolls.Squads[0] = Squad.Fresh(session.Content, trolls.Squads[0].Id, "base:wolf", level: 1));
        GridPoint[] dark = [.. TilesAround(session, ours.Position).Where(tile => !session.View.IsInSight(tile)).Where((_, number) => number % 12 == 0).Take(3)];
        Army[] others = [.. ((string[])["base:cursed-keep", "base:old-barrow", "base:sunken-crypt"]).Zip(dark, (lair, tile) => AddBand(session, lair, tile, squads: 12, level: 5))];
        await EndTurn();
        Check(others.All(band => session.View.FindArmy(band.Id) is not null), $"the player sees all three, who have come to {string.Join(", ", others.Select(band => band.Position))}");
        Check(NewsOfBands().Length == 2 && !NewsOfBands().Contains($"{name} in sight"), $"of three new ones the player hears of two, and of the first one never again, not of \"{string.Join(" | ", NewsOfBands())}\"");
        CheckTheMessageShows(main.Message);
        await Photograph(pictures + "bands-in-sight");
    }

    /// <summary>An army that marches on by itself stops before a band that it had not seen, and the message says who that is.</summary>
    private async Task StopForABand(string pictures)
    {
        (GameSession session, Army ours) = await BeginWithBands();
        GridPoint dark = TilesAround(session, ours.Position).First(tile => !session.View.IsInSight(tile) && session.View.PlanTravel(ours, tile) is not null);
        Army dead = AddBand(session, "base:old-barrow", dark, squads: 3, level: 2);
        await SendTo(await LookAtOpen(TilesAround(session, dark).Where(tile => session.View.IsInSight(tile))));
        (string name, string line, int strength) = WordsOf(session, dead);
        CheckTheMessageShows($"Your army has stopped. {name} in sight, strength {strength}. {line}");
        int lines = Find<Label>(main).Single(label => label.Text == main.Message).GetLineCount();
        Check(lines <= 3, $"that takes no more than three lines, not {lines}");
        await Photograph(pictures + "band-on-the-way");

        // Whoever has just read of it does not have to read it again.
        Arrange(session, () => dead.Squads.RemoveRange(1, dead.Squads.Count - 1));
        await EndTurn();
        Check(!NewsOfBands().Contains($"{name} in sight"), "nobody hears of the same band twice");
    }

    /// <summary>The window before a battle has the name and the line of a band, whoever attacks.</summary>
    private async Task FightABand(string pictures)
    {
        (GameSession session, Army ours) = await BeginWithBands();
        GridPoint beside = StepsFrom(session.Truth, ours.Position).First();
        Army ogres = AddBand(session, "base:ogre-den", beside, squads: 9, level: 5);
        await Press(Key.Enter);
        await WaitUntil(() => main.Dialog.Visible);
        await ReadOfABandBefore(session, ogres, pictures + "band-attacks");
        CheckWhereItIs($"Creatures attack your {session.HumanPlaces.Single().Name}!", session.HumanPlaces.Single());
        await Choose("Automatic");
        await Photograph(pictures + "band-after-the-battle");

        (session, ours) = await BeginWithBands();
        Army goblins = AddBand(session, "base:goblin-fort", TilesAround(session, ours.Position).First(tile => session.Truth.Map.Grid.StepsBetween(tile, ours.Position) == 3), squads: 2, level: 1);
        await SendToArmy(goblins.Position);
        await WaitUntil(() => main.Dialog.Visible);
        await ReadOfABandBefore(session, goblins, pictures + "band-attacked");
        await Choose("Automatic");
        await Choose("Continue");
    }

    /// <summary>What the player sees of a band can be read to its end. With the largest text it comes last, because the rest matters more.</summary>
    private async Task ReadOfABandBefore(GameSession session, Army band, string picture)
    {
        (string name, string line, int strength) = WordsOf(session, band);
        string[] words = [.. WordsInDialog()];
        Check(words.Any(text => text.StartsWith($"{name}: strength {strength}", StringComparison.Ordinal)), $"the window before the battle calls them \"{name}\", not \"{string.Join(" | ", words)}\"");
        await Photograph(picture);
        Label seen = Find<Label>(main.Dialog).Single(label => label.Text == line);
        ScrollContainer body = Find<ScrollContainer>(main.Dialog.Panel).First();
        if (!body.GetGlobalRect().Encloses(seen.GetGlobalRect()))
        {
            Check(main.Dialog.IsCrowded, $"the line of \"{name}\" at {seen.GetGlobalRect()} shows at once in the window at {body.GetGlobalRect()}");
            await ScrollTo(seen);
            while (!body.GetGlobalRect().Grow(1).Encloses(seen.GetGlobalRect()))
            {
                int before = body.ScrollVertical;
                await Click(body.GetGlobalRect().GetCenter(), MouseButton.WheelDown);
                Check(body.ScrollVertical > before, $"the mouse wheel scrolls on to the end of the line at {seen.GetGlobalRect()} in {body.GetGlobalRect()}");
            }

            await Photograph(picture + "-below");
        }

        CheckNothingIsCutOff(seen);
        Check(body.GetGlobalRect().Grow(1).Encloses(seen.GetGlobalRect()), $"all of the line at {seen.GetGlobalRect()} can be read in {body.GetGlobalRect()}");
    }

    /// <summary>A band has taken a place that nobody guarded. The news say which one, and it speaks for the place from then on.</summary>
    private async Task LoseAPlaceToABand(string pictures)
    {
        (GameSession session, Army ours) = await BeginWithBands();

        // Hardly anybody goes there, so there is little other news.
        Site fields = session.Truth.State.Sites.Where(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Hamlet).MinBy(site => session.Truth.Map.Grid.Distance(site.Position, session.HumanStart))!;
        GridPoint beside = StepsFrom(session.Truth, fields.Position).First();
        Army riders = AddBand(session, "base:rider-camp", beside, squads: 4, level: 3);
        string name = WordsOf(session, riders).Name;
        Arrange(session, () =>
        {
            fields.Guards.Clear();
            fields.Owner = session.HumanPlayer;
        });
        await EndTurn();
        await CheckNewsInTheList($"Creatures took {fields.Name}", name);
        Check(main.Message.Contains($"Creatures took {fields.Name}: {name}.", StringComparison.Ordinal), $"and so does the message, not \"{main.Message}\"");
        Check(fields.Folk == riders.Folk && fields.Guards.Count == 4, "they stay there as who they were");
        await Photograph(pictures + "band-took-a-place");
        Arrange(session, () => ours.Position = TilesAround(session, fields.Position).First(tile => session.Truth.Map.Grid.StepsBetween(tile, fields.Position) >= 3));
        await ReadOfThoseAt(session, fields, pictures + "band-at-a-place");
    }

    /// <summary>The panel of a place says who holds it for nobody, and the plate at the mouse calls them the same.</summary>
    private async Task SeeWhoHoldsPlaces(string pictures)
    {
        (GameSession session, Army ours) = await BeginWithBands();
        Site site = LairNear(session);
        StandBeside(session, ours, site);
        await ReadOfThoseAt(session, site, pictures + "words-lair");
        Arrange(session, () => site.Guards.AddRange([.. Enumerable.Range(0, session.Content.Rules.Opponent.FullArmy - site.Guards.Count).Select(_ => Squad.Fresh(session.Content, session.Truth.State.TakeId(), site.Guards[0].Unit, level: 3))]));
        await ReadOfThoseAt(session, site, pictures + "words-full-lair");
        foreach (PlaceKind kind in (PlaceKind[])[PlaceKind.Village, PlaceKind.Temple, PlaceKind.Hamlet, PlaceKind.Town])
        {
            // Creatures hold a village of nobody, and its own people hold a town. A capital has more of them, and always belongs to somebody.
            PlaceDef place = session.Content.Places.Values.Where(place => place.Kind == kind).OrderBy(place => place.Home?.Count ?? 0).ThenBy(place => place.Id, StringComparer.Ordinal).First();
            Arrange(session, () =>
            {
                (site.Place, site.Name, site.Folk) = (place.Id, place.Name, null);
                LeaveUndefended(site);
                site.Guards.AddRange(place.Guards.Select(guard => Squad.Fresh(session.Content, session.Truth.State.TakeId(), guard.Unit, guard.Level)));
                site.Home.AddRange((kind == PlaceKind.Town ? place.Home ?? [] : []).Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1)));
            });
            await ReadOfThoseAt(session, site, $"{pictures}words-{kind.ToString().ToLowerInvariant()}");
        }
    }

    /// <summary>
    /// Whoever wins a lair reads what is left there, in the window after the battle and in the panel. So does whoever walks into one that is
    /// empty already.
    /// </summary>
    private async Task SeeWhoIsGone(string pictures)
    {
        (GameSession session, Army ours) = await BeginWithBands();
        Site lair = LairNear(session);
        Arrange(session, () =>
        {
            lair.Guards.RemoveRange(1, lair.Guards.Count - 1);
            lair.Guards[0] = Squad.Fresh(session.Content, lair.Guards[0].Id, lair.Guards[0].Unit, level: 1);
            Squad[] rested = [.. ours.Squads.Select(squad => Squad.Fresh(session.Content, squad.Id, squad.Unit, level: 5))];
            ours.Squads.Clear();
            ours.Squads.AddRange(rested);
            ours.Position = StepsFrom(session.Truth, lair.Position).First();
        });
        string name = Themes.Of(session.Content, lair)!.Name;
        await ClickOn(lair.Position, with: MouseButton.Right);
        await ClickOn(lair.Position, above: -32, MouseButton.Right);
        await WaitUntil(() => main.Dialog.Visible);
        Check(WordsInDialog().Any(text => text.StartsWith($"{name}: strength ", StringComparison.Ordinal)), $"a lair is known by those who live there, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "words-lair-attacked");
        await Choose("Automatic");
        string line = Themes.LineAt(session.Content, lair);
        Check(line.Length > 0 && SaidInDialog($"{lair.Name} is empty now.") && SaidInDialog(line), $"the window after the battle says what is left, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "words-lair-won");
        await Choose("Continue");
        await ReadOfAnEmptyLair(lair, line, pictures + "words-empty-lair");

        // Nobody has fought for this one.
        Site other = session.Truth.State.Sites.First(site => site != lair && session.Truth.PlaceOf(site).Kind == PlaceKind.Lair && site.Place != lair.Place);
        Arrange(session, () =>
        {
            other.Guards.Clear();
            ours.Squads.ForEach(squad => squad.Movement = session.Truth.FullMovement(ours.Squads));
            ours.Position = StepsFrom(session.Truth, other.Position).First();
        });
        line = Themes.LineAt(session.Content, other);
        await ClickOn(other.Position, with: MouseButton.Right);
        await ClickOn(other.Position, above: -32, MouseButton.Right);
        await WaitUntil(() => main.World.Answer is not null);
        Check(OnOneLine(main.World.Answer!.Detail) == line, $"whoever walks in reads it on the map, not \"{main.World.Answer.Detail}\"");
        await Photograph(pictures + "words-lair-entered");
        CheckThePlates();
    }

    private async Task ReadOfAnEmptyLair(Site lair, string line, string picture)
    {
        await ClickOn(lair.Position);
        Check(main.PlacePanel.Words.StartsWith($"{line}\nEmpty. ", StringComparison.Ordinal), $"the panel of an empty lair says what is left there, not \"{main.PlacePanel.Words}\"");
        await Photograph(picture);
        CheckNothingIsCutOff(Find<Label>(main.PlacePanel).Single(label => label.Text == main.PlacePanel.Words));
    }

    /// <summary>The explanation of whoever can join ends with a line about them, and the message says it once they have come.</summary>
    private async Task ReadOfRecruits(string pictures)
    {
        // Only one can join in a turn.
        foreach (UnitRole role in (UnitRole[])[UnitRole.Infantry, UnitRole.Champion])
        {
            GameSession game = (await BeginWithBands()).Session;
            Site capital = game.HumanPlaces.First();
            Arrange(game, () => GiveGold(game, game.Truth.GoldOf(game.HumanPlayer) + 2000));
            UnitDef unit = game.View.RecruitableTroops(capital).First(troop => troop.Role == role);
            await LookAt(capital);
            await Choose("Recruit");
            string line = Themes.ForRecruit(game.Content, unit, game.View.PeopleOf(capital), game.Truth.State.Players[game.HumanPlayer].Faction, capital.Id);
            string hint = ButtonNamed(unit.Name).TooltipText;
            Check(line.Length > 0 && hint.EndsWith($"\n\n{line}", StringComparison.Ordinal) != main.Dialog.IsCrowded, $"the explanation of {unit.Name} ends with a line about them if there is room for it, not \"{hint}\"");
            string who = role.ToString().ToLowerInvariant();
            await RestMouseOn(ButtonNamed(unit.Name));
            CheckTheExplanationShows();
            await Photograph($"{pictures}words-recruit-{who}");
            await Choose(unit.Name);
            Check(main.Message.StartsWith($"New at {capital.Name}: {unit.Name}.", StringComparison.Ordinal) && main.Message.EndsWith($" {line}", StringComparison.Ordinal), $"the message says it when they join, not \"{main.Message}\"");
            CheckTheMessageShows(main.Message);
            await Photograph($"{pictures}words-recruited-{who}");
        }

        // Troops who come by an event are no recruits, but they have words, too.
        (GameSession session, Army ours) = await BeginWithBands();
        CampaignState state = session.Truth.State;
        string[] friends = ["base:bandit", "base:goblin"];
        state.Events.Add(new MapEvent("test:friends", "Friends", ours.Position.X, ours.Position.Y, new EventCause(Turn: state.Turn + 1), new EventEffect("Somebody waits for you.", Troops: [.. friends.Select(unit => new SquadSpec(unit))])));
        await Press(Key.Enter);
        await WaitUntil(() => main.Dialog.Visible);
        foreach (string unit in friends)
        {
            string line = Themes.ForRecruit(session.Content, session.Content.Units[unit], people: null, state.Players[session.HumanPlayer].Faction, "test:friends");
            Check(SaidInDialog($"{NameOf(unit)}: {line}"), $"the window of an event has a line for each of those who come, not \"{string.Join(" | ", WordsInDialog())}\"");
        }

        await Photograph(pictures + "words-friends");
        await Choose("Continue");
    }

    /// <summary>A click on a place, and the mouse on it. The panel has the name and the line, or its explanation, and the plate has the name.</summary>
    private async Task ReadOfThoseAt(GameSession session, Site site, string picture)
    {
        (string name, string line) = (Themes.Of(session.Content, site)!.Name, Themes.LineAt(session.Content, site));
        List<Squad> defenders = site.Defenders();
        await ClickOn(site.Position);
        bool isTight = main.Dialog.IsCrowded;
        Check(line.Length > 0 && main.PlacePanel.Words.Split('\n')[0] == $"{name}. {line}" != isTight, $"the panel of {site.Name} says who is there if there is room for it, not \"{main.PlacePanel.Words}\"");
        Check(main.PlacePanel.Explanation.Contains($"{name}. {line}", StringComparison.Ordinal) == isTight, $"where there is no room for it, the explanation of the name does, not \"{main.PlacePanel.Explanation}\"");
        string many = isTight || session.View.PlaceOf(site).Kind == PlaceKind.Lair ? string.Empty : defenders.Count == 1 ? ", 1 defender" : $", {defenders.Count} defenders";
        await ReadThePlate(site.Position, $"{name}{many}: strength {session.View.StrengthOf(defenders)}", string.Empty);
        await Photograph(picture);
        CheckNothingIsCutOff(Find<Label>(main.PlacePanel).Single(label => label.Text == main.PlacePanel.Words));
        Check(main.TurnList.Visible || defenders.Count > 7, $"above the panel of {site.Name} with one row of defenders there is still room for the list");
        if (isTight)
        {
            await RestMouseOn(Find<Label>(main.PlacePanel).First(label => label.Text.StartsWith(site.Name, StringComparison.Ordinal)));
            CheckTheExplanationShows();
            await Photograph(picture + "-hint");
        }
    }

    /// <summary>Rests the mouse on a tile.</summary>
    /// <param name="line">What the plate says of a band, in as many lines as it takes. Empty if it says nothing of the kind.</param>
    private async Task ReadThePlate(GridPoint tile, string title, string line)
    {
        await LookAt(tile);
        await MoveMouse(main.Session!.View.SiteAt(tile) is null ? main.World.ArmyOnScreen(tile) : main.World.ToScreen(tile), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        MapNote note = main.World.HoverNote!;
        Check(note.Title == title && OnOneLine(note.Detail).EndsWith(line, StringComparison.Ordinal) && (line.Length > 0 || !note.Detail.Contains('\n')), $"the plate says \"{title}\" and \"{line}\", not \"{note.Title}\" and \"{note.Detail}\"");
        await NextFrames();
        CheckThePlates();
    }

    /// <summary>No edge of the screen covers a plate, and no panel does. With the largest text there can be so little room that a corner without words lies below one.</summary>
    private void CheckThePlates()
    {
        float hidden = main.Dialog.IsCrowded ? 0.03f : 0;
        Check(
            main.World.Plates.Count > 0 && main.World.Plates.All(plate => main.World.FreeArea().Encloses(plate) && main.World.Panels().Sum(panel => panel.Intersection(plate).Area) <= hidden * plate.Area),
            $"nothing hides a part of the plates at {string.Join(", ", main.World.Plates)}: {main.World.FreeArea()} is free, and the panels are at {string.Join(", ", main.World.Panels())}");
    }

    private void CheckTheExplanationShows() =>
        Check(main.GetViewport().GetVisibleRect().Encloses(OpenExplanation()), $"all of the explanation at {OpenExplanation()} is on the screen");

    /// <summary>A text has room for all its lines, and its panel for the text.</summary>
    private void CheckNothingIsCutOff(Label label) => Check(
        label.Size.Y + 1 >= label.GetMinimumSize().Y && label.GetVisibleLineCount() == label.GetLineCount() && main.GetViewport().GetVisibleRect().Encloses(label.GetGlobalRect()),
        $"all {label.GetLineCount()} lines of \"{label.Text}\" show at {label.GetGlobalRect()}, not {label.GetVisibleLineCount()}");

    private static string OnOneLine(string text) => text.Replace('\n', ' ');

    /// <summary>What the list at the left says of bands that have come into sight.</summary>
    private string[] NewsOfBands() => [.. main.TurnList.Rows.Where(row => row.Kind == TurnRowKind.News && row.Text.EndsWith(" in sight", StringComparison.Ordinal)).Select(row => row.Text)];

    /// <summary>
    /// A new game without mercenaries and merchants, who would be news as well. Nobody defends their home in the capital, or no band
    /// would dare to come close.
    /// </summary>
    private async Task<(GameSession Session, Army Ours)> BeginWithBands()
    {
        GameSession session = NewGame("Order");
        Arrange(session, () =>
        {
            session.Truth.State.Travellers.Clear();
            session.HumanPlaces.Single().Home.Clear();
        });
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        return (session, session.HumanArmies.Single());
    }

    private static (string Name, string Line, int Strength) WordsOf(GameSession session, Army band) =>
        (Themes.Of(session.Content, band)!.Name, Themes.LineOf(session.Content, band), session.Truth.StrengthOf(band.Squads));

    /// <summary>A band as if it had set out from a lair of some kind.</summary>
    private static Army AddBand(GameSession session, string lair, GridPoint tile, int squads, int level)
    {
        CampaignState state = session.Truth.State;
        PlaceDef home = session.Content.Places[lair];
        string unit = home.Guards[0].Unit;
        Army band = new()
        {
            Id = state.TakeId(),
            Owner = Player.Nobody,
            Position = tile,
            Folk = Themes.Best(session.Content, home.Id, home.Name, unit)[0].Id,
            Squads = [.. Enumerable.Range(0, squads).Select(_ => Squad.Fresh(session.Content, state.TakeId(), unit, level))],
        };
        Arrange(session, () => state.Armies.Add(band));
        return band;
    }

    private static Site LairNear(GameSession session) => session.Truth.State.Sites.Where(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Lair && site.Guards.Count > 0)
        .MinBy(site => session.Truth.Map.Grid.Distance(site.Position, session.HumanStart))!;

    /// <summary>So close that the army sees all of the place, and so far away that neither stands in front of the other.</summary>
    private static void StandBeside(GameSession session, Army army, Site site) =>
        Arrange(session, () => army.Position = TilesAround(session, site.Position).First(tile => session.Truth.Map.Grid.StepsBetween(tile, site.Position) >= 4));

    /// <summary>Tiles where an army can stand, the closest first.</summary>
    private static IEnumerable<GridPoint> TilesAround(GameSession session, GridPoint point)
    {
        Torus grid = session.Truth.Map.Grid;
        return grid.TilesWithin(point, 20 * Torus.StraightStep).OrderBy(tile => grid.Distance(point, tile))
            .Where(tile => tile != point && session.Truth.Map.TerrainAt(tile).IsPassable && session.Truth.SiteAt(tile) is null && session.Truth.ArmyAt(tile) is null);
    }
}
