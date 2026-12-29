using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// What tells a player where to go: the goals in the list at the left, and the map that explains the game.
internal sealed partial class SmokeTest
{
    /// <summary>
    /// How to win is the first of the goals, from the first turn to the last. It names what the player knows and nothing else.
    /// </summary>
    private async Task ReadHowToWin()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        CampaignState state = session.Truth.State;
        Army army = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        Site capital = state.Sites.Single(site => site.Owner == rival.Owner);
        Check(Victory().Text == "Win: find Chaos" && main.TurnList.Rows.First(row => row.Kind is TurnRowKind.Victory or TurnRowKind.Goal) == Victory(), $"the first goal is to find the rival, not \"{Victory().Text}\"");

        // The view of the player says where nobody has been. The path there says how long it takes.
        await Pick(Victory().Text);
        await WaitUntil(() => !main.World.IsMoving);
        GridPoint lookout = main.World.Plan!.Path.Destination;
        Check(main.World.Selected == army && session.Truth.Map.Grid.TilesWithin(lookout, session.Content.Rules.Sight.Army).Any(tile => !session.View.IsExplored(tile)), "a click shows the way to land that nobody has seen");
        await Photograph("goal-look");

        // Somebody has seen a hamlet of theirs, but not where they live.
        Site hamlet = state.Sites.Where(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Hamlet).MaxBy(site => session.Truth.Map.Grid.Distance(site.Position, capital.Position))!;
        Arrange(session, () => (hamlet.Owner, rival.Position) = (rival.Owner, StepsFrom(session.Truth, capital.Position).First()));
        await ClickOn(army.Position);
        Check(Victory().Text == "Win: find the town of Chaos" && !Dangers().Any(), $"a hamlet shows that they are close, and not where, unlike \"{Victory().Text}\"");

        // Their capital and the army in front of it are in sight now.
        GridPoint home = army.Position;
        Torus grid = session.Truth.Map.Grid;
        Arrange(session, () => army.Position = grid.TilesWithin(capital.Position, 6 * Torus.StraightStep)
            .Where(tile => session.Truth.Map.TerrainAt(tile).IsPassable && session.Truth.SiteAt(tile) is null && session.Truth.ArmyAt(tile) is null).MaxBy(tile => grid.Distance(tile, rival.Position)));
        await LookAt(army.Position);
        await ClickOnArmy(army.Position);
        int ours = session.View.StrengthOf(army.Squads);
        string theirs = $"Strength {session.View.StrengthOf(capital.Defenders())}, your army {ours}";
        Check(Victory().Text == "Win: take the Capital of Chaos" && Victory().Detail == theirs, $"the capital to take has the strength of its defenders, not \"{Victory().Text}: {Victory().Detail}\"");
        Check(main.TurnList.Rows[0] is { Kind: TurnRowKind.Danger, Text: "Army of Chaos in sight" } danger && danger.Detail == $"Strength {session.View.StrengthOf(rival.Squads)}, your army {ours}", "an army of a rival comes before everything else");
        Check(main.TurnList.Rows[0].Hint.StartsWith("It could attack your ", StringComparison.Ordinal), $"it warns of an attack on an army as well, not \"{main.TurnList.Rows[0].Hint}\"");
        await Photograph("goal-capital");
        Check(!main.TurnList.Rows[0].Hint.Contains("mana", StringComparison.Ordinal), "nobody hears of mana that is still there");
        Arrange(session, () =>
        {
            rival.Squads.Add(Squad.Fresh(session.Content, state.TakeId(), "base:mage", level: 1));
            rival.Squads.ForEach(squad => squad.Mana = 0);
        });
        await ClickOnArmy(army.Position);
        (int now, int then) = (session.View.StrengthOf(rival.Squads), session.View.StrengthWhenRested(rival));
        Check(then > now && main.TurnList.Rows[0].Detail == $"Strength {now}, your army {ours}" && main.TurnList.Rows[0].Hint.EndsWith($" in its next turn. It will have its mana back by then, and a strength of at least {then}.", StringComparison.Ordinal),
            $"whoever has cast everything is stronger again when they attack, not \"{main.TurnList.Rows[0].Detail}: {main.TurnList.Rows[0].Hint}\"");
        await Pick("Win: take the Capital of Chaos");
        Check(main.Place?.Id == capital.Id, "a click shows the capital");
        await ReadAboutPeople(session);

        // Far away again, the player remembers it. Without anybody weaker there is something to grow strong for.
        Arrange(session, () =>
        {
            army.Position = home;
            army.Squads.RemoveRange(1, army.Squads.Count - 1);
            army.Squads[0].FigureHealth[0] = 1;
        });
        await LookAt(home);
        await ClickOnArmy(home);
        Check(Victory().Text == "Win: take the Capital of Chaos" && Victory().Hint.Contains("on turn 1", StringComparison.Ordinal) && !Dangers().Any(),
            $"the player remembers what they have seen, and when, not \"{Victory().Text}: {Victory().Hint}\" with {Dangers().Count()} armies in sight");
        await WaitUntil(() => main.HaveCaptainsAnswered);
        TurnRow strong = main.TurnList.Rows.SkipWhile(row => row != Victory()).ElementAt(1);
        Check(strong.Text.StartsWith("Grow strong for: ", StringComparison.Ordinal) && strong.Detail.StartsWith("Strength ", StringComparison.Ordinal) && !main.TurnList.Rows.Any(row => row.Text.StartsWith("Easy to take", StringComparison.Ordinal)), $"the closest place with guards is something to grow strong for, and comes next, not \"{strong.Text}: {strong.Detail}\"");
        await Photograph("goal-weak");

        // The capital has fallen, but not its lord. The army in front of it is all that is left to beat, as far as the player knows.
        Arrange(session, () =>
        {
            capital.Owner = session.HumanPlayer;
            LeaveUndefended(capital);
        });
        await ClickOnArmy(home);
        Check(Victory().Text == "Win: beat the army of Chaos" && Victory().Detail.StartsWith($"Strength {session.View.StrengthOf(rival.Squads)}, your army ", StringComparison.Ordinal),
            $"their last army is the way to victory, not \"{Victory().Text}: {Victory().Detail}\"");
        await Photograph("goal-army");

        // Out of sight, somebody is still left to beat. A hamlet of theirs does not mean that there is another town.
        GridPoint[] watched = [.. session.HumanArmies.Select(own => own.Position), .. session.HumanPlaces.Select(site => site.Position)];
        Arrange(session, () => rival.Position = Enumerable.Range(0, grid.Count).Select(grid.PointAt)
            .Where(tile => session.Truth.Map.TerrainAt(tile).IsPassable && session.Truth.SiteAt(tile) is null && session.Truth.ArmyAt(tile) is null)
            .MaxBy(tile => watched.Min(own => grid.Distance(own, tile))));
        await ClickOnArmy(home);
        Check(Victory().Text == "Win: beat the last of Chaos" && Victory().Hint.Contains("Their first town is yours", StringComparison.Ordinal), $"without a town that the player knows, somebody is still left to beat, not \"{Victory().Text}: {Victory().Hint}\"");
        await FaceManyRivals();
    }

    /// <summary>The list says how many rivals are left. Those who are out of the game do not count any more.</summary>
    private async Task FaceManyRivals()
    {
        GameContent content = GameSession.LoadContent();
        MapFile map = MapGenerator.Generate(content, new MapSettings(96, Factions.ForGame(content, 4, seed: 3)), seed: 3);
        GameSession session = GameSession.OnMap(content, map, start: 0, seed: 3, content.Rules.Difficulties.First(level => level.IsFair));
        main.StartSession(session);
        await NextFrames();
        Check(Victory().Text == "Win: find your rivals" && Victory().Detail.EndsWith("3 rivals left", StringComparison.Ordinal), $"the list counts the rivals: \"{Victory().Text}: {Victory().Detail}\"");

        CampaignState state = session.Truth.State;
        Site capital = state.Sites.First(site => site.Owner == 1);
        Arrange(session, () =>
        {
            state.Players[2].IsDefeated = true;
            state.Armies.RemoveAll(army => army.Owner == 2);
            session.HumanArmies.First().Position = StepsFrom(session.Truth, capital.Position).Last();
        });
        await LookAt(session.HumanArmies.First().Position);
        await ClickOnArmy(session.HumanArmies.First().Position);
        Check(Victory().Text.StartsWith("Win: take ", StringComparison.Ordinal) && Victory().Detail == $"Strength {session.View.StrengthOf(session.Truth.DefendersAt(capital.Position))}, yours {session.View.StrengthOf(session.HumanArmies.First().Squads)}. 2 rivals left", $"one of them is out of the game: \"{Victory().Text}: {Victory().Detail}\"");
        await Photograph("goal-rivals");

        // The player remembers that town, but its owner has lost everything since then.
        Arrange(session, () =>
        {
            state.Players[1].IsDefeated = true;
            state.Armies.RemoveAll(army => army.Owner == 1);
            session.HumanArmies.First().Position = StepsFrom(session.Truth, session.HumanStart).Last();
        });
        await LookAt(session.HumanArmies.First().Position);
        await ClickOnArmy(session.HumanArmies.First().Position);
        Check(Victory().Text == $"Win: find {session.NameOf(3)}" && Victory().Detail.EndsWith("1 rival left", StringComparison.Ordinal), $"nobody has to take a town of someone who is out of the game: \"{Victory().Text}: {Victory().Detail}\"");
    }

    /// <summary>A temple alone calls nobody. The list leads to the buildings that do, one after the other, until somebody can join.</summary>
    private async Task CallTheFirstCreatures()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        const string Creatures = "Call magical creatures";
        Site capital = session.HumanPlaces.Single();
        Site temple = TempleOf(session);
        PlaceDef place = session.Truth.PlaceOf(temple);
        TurnRow free = main.TurnList.Rows.Single(row => row.Text.StartsWith("Free a temple: ", StringComparison.Ordinal));
        Check(free.Hint.Contains($"It pays {EffectText.Amounts(place.Income, place.Yields)} per turn.", StringComparison.Ordinal) && free.Hint.Contains("Summoning circle", StringComparison.Ordinal),
            $"the list says what the temple pays and what creatures need, not \"{free.Hint}\"");

        Arrange(session, () =>
        {
            temple.Owner = session.HumanPlayer;
            GiveGold(session, 1000);
        });
        await LookAt(capital);
        TurnRow call = main.TurnList.Rows.Single(row => row.Text == Creatures);
        Check(call.Detail == "Mages' tower, then Summoning circle" && call.Hint.Contains("It costs 75 gold and takes 4 turns.", StringComparison.Ordinal) && main.TurnList.Rows.First(row => row.Kind == TurnRowKind.Goal) == call, $"the temple leads to what creatures need: \"{call.Detail}\"");
        await Photograph("goal-creatures");
        foreach (string building in (string[])["Mages' tower", "Summoning circle"])
        {
            await PickGoal(Creatures);
            Check(main.TownScreen.Town == capital && ButtonNamed(building) is { Disabled: false }, $"a click opens the town where {building} can be built");
            if (building == "Mages' tower")
            {
                await Photograph("goal-creatures-town");
            }

            await Choose(building);
            await Press(Key.Escape);
            Check(main.TurnList.Rows.Single(row => row.Text == Creatures).Detail.Contains(" turns left", StringComparison.Ordinal), "the list knows that it is under way");
            LetItStand(session, capital);
            await LookAt(capital);
        }

        Check(!main.TurnList.Rows.Any(row => row.Text == Creatures) && session.View.RecruitableTroops(temple).Count > 0, "once somebody can join, the list has done its work");
        await LookAt(temple);
        await Choose("Recruit");
        Check(WordsInDialog().Any(text => text.Contains("Only magical creatures come here.", StringComparison.Ordinal) && !text.Contains(" comes once ", StringComparison.Ordinal)) && ButtonNamed(TitleOf(session.View.RecruitableTroops(temple)[0], temple)) is ChoiceButton { State: ChoiceState.Now }, "the first creature can join at the temple");
        await Photograph("temple-creature");
        await Choose("Back");
    }

    /// <summary>
    /// The first map begins with a click and explains the game, a few short texts at the right moments. They can be passed over
    /// quickly and turned off.
    /// </summary>
    private async Task LearnTheGame()
    {
        main.StartSession(NewGame("Order"));
        Settings.Explains = true;
        await Press(Key.Escape);
        await Choose("New game");
        await Choose("First Steps");
        GameSession session = main.Session!;
        MapEvent[] lessons = [.. session.Map.Events.Where(planned => planned.When.Player == session.HumanPlayer)];
        Check(session.Map.Name == "First Steps" && session.HumanPlayer == 0 && session.Truth.State.Turn == 1, "one click begins the map with the sides that it has");
        Check(main.Dialog.Visible && WordsInDialog().Contains(lessons[0].Name) && WordsInDialog().Contains(lessons[0].Then.Message), "the map explains the first step at once");
        CheckIsInSight(TempleOf(session).Position, "the temple of which the text speaks");
        await Photograph("lesson-march");
        await Press(Key.Enter);
        Check(!main.Dialog.Visible && main.IsPlayersTurn && main.World.Selected is not null, "Enter passes over a text, and the player can go on");
        await FindWhatTheTextSpokeOf(TempleOf(session));
        await SaveAndLoad();
        Check(!main.Dialog.Visible, "nobody reads the same text twice");

        // The temple comes first, then turn after turn. A window opens as soon as something is over.
        session = main.Session!;
        Site temple = TempleOf(session);
        foreach ((string picture, Action<CampaignState> change) in ((string, Action<CampaignState>)[])
        [
            ("lesson-build", _ => temple.Owner = session.HumanPlayer),
            ("lesson-recruit", state => state.Turn = 2),
            ("lesson-swords", state => state.Turn = 3),
            ("lesson-goods", _ => OneOf(PlaceKind.Hamlet).Owner = session.HumanPlayer),
            ("lesson-followers", _ => OneOf(PlaceKind.Village).Owner = session.HumanPlayer),
            ("lesson-rival", state => state.Turn = 8),
        ])
        {
            Arrange(session, () =>
            {
                change(session.Truth.State);
                session.HumanArmies.Single().Squads.ForEach(squad => squad.Movement = session.Content.Units[squad.Unit].March);
            });
            await SendTo((await OpenTilesNear(session.Truth, session.HumanArmies.Single().Position)).First());
            MapEvent lesson = session.Map.Events.Single(planned => planned.Id == $"north-{picture["lesson-".Length..]}");
            Check(main.Dialog.Visible && WordsInDialog().Contains(lesson.Then.Message), $"{picture}: the text comes at the right moment");
            await Photograph(picture);
            await Press(picture == "lesson-swords" ? Key.Escape : Key.Enter);
            Check(!main.Dialog.Visible, $"{picture}: one key is enough to go on");
        }

        await Press(Key.Escape);
        await Choose("Journal");
        Check(lessons.All(lesson => WordsInDialog().Any(text => text.Contains(lesson.Then.Message, StringComparison.Ordinal))), "the journal keeps all of them");
        await Choose("Back");
        await Press(Key.Escape);

        // Whoever knows the game already turns them off with one click, and on again in the options.
        await Choose("New game");
        await Choose("First Steps");
        await Choose(Dialog.NoMoreLessons);
        Check(!Settings.Explains && !main.Dialog.Visible, "one click ends all explanations");
        await Press(Key.Escape);
        await Choose("Options");
        await Photograph("options-explain");
        await Choose("Explain the game while you play");
        Check(Settings.Explains, "the options bring them back");
        Settings.Explains = false;
        await Choose("Back");
        await Press(Key.Escape);

        Site OneOf(PlaceKind kind) => session.Truth.State.Sites.Where(site => session.Truth.PlaceOf(site).Kind == kind)
            .MinBy(site => session.Truth.Map.Grid.Distance(site.Position, session.HumanStart))!;
    }

    /// <summary>With the largest text the longest explanation still leaves some of the map in sight.</summary>
    private async Task ReadLargeLessons()
    {
        Settings.Explains = true;
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await Photograph("large-lesson");
        CheckItCoversNothing(leavesTheLine: true);
        Check(Find<Button>(main.Dialog).All(button => main.GetViewport().GetVisibleRect().Encloses(button.GetGlobalRect())), "both answers are on the screen");
        await Press(Key.Enter);
        Check(main.Overview.Visible && main.TurnList.Visible, "what has made room for it is back afterwards");
        Settings.Explains = false;
        await Press(Key.F1);
        await Choose(HowToPlay.Title);
        await Photograph("large-how-to-play");
        await Press(Key.Escape);
        await Press(Key.Escape);

        // At a village nearly everybody waits for a building in a town, and nobody has a line to spare for that.
        Site village = session.Truth.State.Sites.Where(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Village).MinBy(site => session.Truth.Map.Grid.Distance(site.Position, session.HumanStart))!;
        Arrange(session, () => village.Owner = session.HumanPlayer);
        await LookAt(village);
        await Choose("Recruit");
        UnitDef waiting = session.Truth.RecruitsAt(village).Except(session.Truth.RecruitableTroops(village)).First(unit => !unit.Elite && unit.Race == session.FactionOf(session.HumanPlayer)!.LeadingRace);
        await ReadAbout(TitleOf(waiting, village));
        await Photograph("large-recruit-village");
        Check(PanelOfRecruit?.Action is { Disabled: false } missing && missing.Text.EndsWith(" in a town of yours", StringComparison.Ordinal), $"the panel in the window of a village says where to build what is missing, not \"{PanelOfRecruit?.Action?.Text}\"");
        await Press(Key.Escape);
        Campaign campaign = session.Truth;
        Site capital = campaign.State.Sites.Single(site => site.Owner == session.HumanPlayer && campaign.PlaceOf(site).HasGuilds);
        Arrange(session, () => capital.Buildings.AddRange([.. campaign.BuildingsFor(capital).Select(building => building.Id).Except(capital.Buildings)]));
        await Choose("Recruit");
        Check(PanelOfRecruit?.Action?.Text.Contains(" in a town of yours", StringComparison.Ordinal) == false, "nobody waits for a building any more, so the window does not speak of one");
        await Press(Key.Escape);

        // Even folded away, the list warns of an army and says how the game is won.
        GridPoint home = session.HumanArmies.Single().Position;
        Arrange(session, () => RivalOf(session).Position = StepsFrom(session.Truth, home).Last());
        await ClickOnArmy(home);
        await Photograph("large-danger");
        string[] shown = [.. Find<Button>(main.TurnList).Select(button => button.Text)];
        Check(shown is [_, "Army of Chaos in sight", "Move: your lord's army", "Win: find Chaos"], $"a folded list still shows an army of a rival, what to do next and how to win, not \"{string.Join(", ", shown)}\"");
    }

    /// <summary>The top line says where the gold goes: what armies cost at home, and what they cost on the march.</summary>
    private async Task ReadWhereTheGoldGoes()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        (int player, Army army) = (session.HumanPlayer, session.HumanArmies.Single());
        (int home, int away) = (session.View.NetIncomeWithArmies(player, areAway: false), session.View.NetIncomeWithArmies(player, areAway: true));
        SignLabel gold = main.Stores.First();
        Check(away < home && gold.Text.EndsWith($"({home:+0;-0;0})", StringComparison.Ordinal), "the first army stands in the capital");
        Check(gold.TooltipText.Contains($"All armies there: {home:+0;-0;0} gold per turn\nAll armies away: {away:+0;-0;0} gold per turn\nRight now: {home:+0;-0;0}", StringComparison.Ordinal),
            $"the gold says what armies cost at home and away, not \"{gold.TooltipText}\"");
        await RestMouseOn(gold);
        await Photograph("gold-explained");
        await SendTo((await OpenTilesNear(session.Truth, army.Position)).First());
        Check(gold.Text.EndsWith($"({away:+0;-0;0})", StringComparison.Ordinal) && gold.TooltipText.Contains($"Right now: {away:+0;-0;0}", StringComparison.Ordinal), $"one step out of the capital costs that much, not \"{gold.Text}\"");
        Goods needs = session.View.NeedsWithArmies(player, areAway: true);
        SignLabel drink = main.Stores.ElementAt(2);
        Check(drink.TooltipText.Contains($"with all of them away {needs.Drink}.", StringComparison.Ordinal), $"so does the drink, not \"{drink.TooltipText}\"");
    }

    /// <summary>Clicks a line of the list, and opens the rest of the list first if the line is not in sight.</summary>
    private async Task PickGoal(string text)
    {
        await NextFrames();
        if (!ButtonsNamed(text).Any())
        {
            await Click(Find<Button>(main.TurnList).Single(row => row.Text.StartsWith("and ", StringComparison.Ordinal)).GetGlobalRect().GetCenter());
        }

        await Pick(text);
    }

    private TurnRow Victory() => main.TurnList.Rows.Single(row => row.Kind == TurnRowKind.Victory);

    private IEnumerable<TurnRow> Dangers() => main.TurnList.Rows.Where(row => row.Kind == TurnRowKind.Danger);
}
