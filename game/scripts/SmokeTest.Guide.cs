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
        string theirs = $"Strength {session.View.StrengthOf(capital.Guards)}, your army {ours}";
        Check(Victory().Text == "Win: take the Capital of Chaos" && Victory().Detail == theirs, $"the capital to take has the strength of its guards, not \"{Victory().Text}: {Victory().Detail}\"");
        Check(main.TurnList.Rows[0] is { Kind: TurnRowKind.Danger, Text: "Army of Chaos in sight" } danger && danger.Detail == $"Strength {session.View.StrengthOf(rival.Squads)}, your army {ours}", "an army of a rival comes before everything else");
        await Photograph("goal-capital");
        await Pick("Win: take the Capital of Chaos");
        Check(main.Place?.Id == capital.Id, "a click shows the capital");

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
        TurnRow strong = main.TurnList.Rows.Single(row => row.Text.StartsWith("Grow strong for: ", StringComparison.Ordinal));
        Check(strong.Detail.StartsWith("Strength ", StringComparison.Ordinal) && !main.TurnList.Rows.Any(row => row.Text.StartsWith("Weaker than you", StringComparison.Ordinal)), $"the closest place with guards is something to grow strong for, not \"{strong.Detail}\"");
        await Photograph("goal-weak");
        await FaceManyRivals();
    }

    /// <summary>The list says how many rivals are left. Those who are out of the game do not count any more.</summary>
    private async Task FaceManyRivals()
    {
        GameContent content = GameSession.LoadContent();
        MapFile map = MapGenerator.Generate(content, new MapSettings(96, [.. content.ReadyMadeFactions().Take(4)]), seed: 3);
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
        Check(Victory().Text.StartsWith("Win: take ", StringComparison.Ordinal) && Victory().Detail.EndsWith("2 of 3 rivals left", StringComparison.Ordinal), $"one of them is out of the game: \"{Victory().Text}: {Victory().Detail}\"");
        await Photograph("goal-rivals");
    }

    /// <summary>A temple alone calls nobody. The list leads to the buildings that do, one after the other, until somebody can join.</summary>
    private async Task CallTheFirstCreatures()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        const string Creatures = "Creatures need: Summoning circle";
        Site capital = session.HumanPlaces.Single();
        Site temple = TempleOf(session);
        PlaceDef place = session.Truth.PlaceOf(temple);
        TurnRow free = main.TurnList.Rows.Single(row => row.Text.StartsWith("Free a temple: ", StringComparison.Ordinal));
        Check(free.Hint.Contains($"It pays {EffectText.Amounts(place.Income, place.Yields)} per turn.", StringComparison.Ordinal) && free.Hint.Contains("Summoning circle", StringComparison.Ordinal),
            $"the list says what the temple pays and what creatures need, not \"{free.Hint}\"");

        Arrange(session, () => (temple.Owner, session.Truth.State.Players[session.HumanPlayer].Gold) = (session.HumanPlayer, 1000));
        await LookAt(capital);
        TurnRow call = main.TurnList.Rows.Single(row => row.Text == Creatures);
        Check(call.Detail == $"First Mages' tower in {capital.Name}, 75 gold" && main.TurnList.Rows.First(row => row.Kind == TurnRowKind.Goal) == call, $"the temple leads to what creatures need: \"{call.Detail}\"");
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
            Arrange(session, () => capital.HasBuilt = false);
            await LookAt(capital);
        }

        Check(!main.TurnList.Rows.Any(row => row.Text == Creatures) && session.View.RecruitableTroops(temple).Count > 0, "once somebody can join, the list has done its work");
        await LookAt(temple);
        await Choose("Recruit");
        Check(WordsInDialog().Any(text => text.EndsWith("Only magical creatures come here.", StringComparison.Ordinal)) && ButtonNamed("Lion") is { Disabled: false }, "the first creature can join at the temple");
        await Photograph("temple-creature");
        await Choose("Back");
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
