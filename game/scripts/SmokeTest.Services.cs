using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// A tavern and the spies of the capital tell the player of armies and places that they do not see. A click on the line shows where
    /// that was, and the explanations of the buildings say what every step does.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task HearOfOthers(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        CampaignState state = campaign.State;
        Site capital = session.HumanPlaces.Single();
        Army rival = RivalOf(session);
        string theirs = session.NameOf(rival.Owner);

        // Each card says what the building is good for, and its explanation has the rest.
        Arrange(session, () =>
        {
            capital.Buildings.Add("base:thieves-hall-2");
            GiveGold(session, 1000);
        });
        await LookAt(capital);
        await Choose("Enter town");
        await Choose("Thieves' guild");
        foreach ((string id, string[] says, string explanation) in ((string, string[], string)[])
        [
            ("base:tavern", ["Draws travellers who visit you", "They tell what they saw on the way"], "No more of them come because of it."),
            ("base:intelligence", ["Warns of rivals up to 2 turns away"], "Whoever hides, like rogues and rangers, stays hidden from them"),
        ])
        {
            BuildingDef building = session.Content.Buildings[id];
            BuildingCard card = (BuildingCard)ButtonNamed(building.Name);

            // Every sentence begins on a line of its own, however many lines it needs.
            string written = string.Join(' ', card.Written);
            Check(says.All(line => written.Contains(line, StringComparison.Ordinal) && card.Written.Any(part => line.StartsWith(part, StringComparison.Ordinal))) && card.TooltipText.Contains(explanation, StringComparison.Ordinal),
                $"the card of the {building.Name} says what it does, not \"{string.Join(" | ", card.Written)}\" and \"{card.TooltipText}\"");
            await RestMouseOn(card);
            await Photograph($"{pictures}{id["base:".Length..]}-to-build");
        }

        // Out of the guild, and out of the town.
        await Press(Key.Escape);
        await Press(Key.Escape);
        Check(main.TownScreen.Town is null, "the player is back on the map");

        // A merchant has seen the army of the rival on the road and a town of theirs that the player does not know, and comes to the tavern.
        Traveller merchant = state.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant);
        Traveller band = state.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries);
        Site far = state.Sites.First(site => site.Owner == rival.Owner && session.View.SiteAt(site.Position) is null);
        GridPoint seen = StepsFrom(campaign, far.Position).First();
        GridPoint gate = StepsFrom(campaign, capital.Position).First(tile => campaign.ArmyAt(tile) is null);
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(["base:thieves-hall-3", "base:tavern", "base:tavern-2", "base:tavern-3"]);
            state.Travellers.RemoveAll(traveller => traveller != merchant && traveller != band);
            foreach (Traveller traveller in state.Travellers)
            {
                (traveller.Host, traveller.Site, traveller.Goal, traveller.Position, traveller.Until) = (session.HumanPlayer, null, capital.Id, gate, state.Turn + 1);
            }

            merchant.SeenArmies.Add(new SeenArmy(state.Turn, new Army { Id = rival.Id, Owner = rival.Owner, Position = seen, Squads = [.. rival.Squads] }));
            merchant.SeenPlaces.Add(new SeenSite(state.Turn, far));
        });
        int turn = state.Turn;
        int squads = rival.Squads.Count;
        await ScrollToTheEndOfTheList();
        await EndTurn();
        Check(main.Message.EndsWith($"Rumour: army of {theirs}.", StringComparison.Ordinal), $"the line at the top only names the first rumour, not \"{main.Message}\"");

        // Whoever comes out of a town finds that line empty, and only then the largest text leaves room for the list.
        await LookAt(capital);
        await Choose("Enter town");
        await Press(Key.Escape);
        await CheckNewsInTheList($"Rumour: army of {theirs}", $"On turn {turn} on the march, {squads} squads");
        Check(Find<ScrollContainer>(main.TurnList).Single().ScrollVertical == 0, "the list begins at its first line again in every turn, so nobody misses a warning there");
        await CheckNewsInTheList($"Rumour: {far.Name}", $"On turn {turn} it belonged to {theirs}");
        Check(session.View.SiteAt(far.Position) is { } known && session.View.SeenOn(known) == turn, $"the player remembers {far.Name} as it was on turn {turn}");
        await Photograph(pictures + "rumours");
        await Choose($"Rumour: army of {theirs}");
        Check(main.World.Pointed == seen, $"a click shows where the army was, {seen} and not {main.World.Pointed}");
        await WaitUntil(() => !main.World.IsMoving);
        await Photograph(pictures + "rumour-place");

        // One more squad waits there than in any other place, and the window has room for all of them.
        Check(session.View.MercenariesAt(capital).Count == session.Content.Rules.Travellers.Squads + 1, "the third step brings another squad");
        await LookAt(capital);
        await Choose("Travellers");
        await Photograph(pictures + "tavern-hire");
        await Press(Key.Escape);

        // The army of the rival comes closer than two turns, but not into sight.
        Arrange(session, () =>
        {
            state.Travellers.Clear();
            capital.Buildings.AddRange(["base:intelligence", "base:intelligence-2"]);
        });
        Torus grid = campaign.Map.Grid;
        GridPoint hiding = Enumerable.Range(0, grid.Count).Select(grid.PointAt)
            .Where(tile => campaign.Map.TerrainAt(tile).IsPassable && !session.View.IsInSight(tile) && campaign.SiteAt(tile) is null && campaign.ArmyAt(tile) is null)
            .OrderBy(tile => grid.Distance(tile, capital.Position)).First(tile =>
            {
                rival.Position = tile;
                return campaign.WarningsFor(session.HumanPlayer).Count > 0;
            });
        Arrange(session, () => rival.Position = hiding);
        SpyWarning warning = session.View.WarningsFor(session.HumanPlayer).Single();
        Check(session.View.ArmyAt(hiding) is null && warning.Strength is not null, "the player does not see the army of which the spies warn");
        await LookAt(capital);
        string turns = warning.Turns == 1 ? "1 turn" : $"{warning.Turns} turns";
        Check(main.PlacePanel.Words.Contains($"Spies: army of {theirs} {turns} away, strength about {warning.Strength}.", StringComparison.Ordinal) != main.Dialog.IsCrowded,
            $"the panel of the town warns of it, unless the text is so large that only the list has room for it, not \"{main.PlacePanel.Words}\"");
        await CheckNewsInTheList($"Spies: army of {theirs}", $"{turns} from {capital.Name}\nStrength about {warning.Strength}");
        await Photograph(pictures + "spies");
        await Choose($"Spies: army of {theirs}");
        Check(main.World.Pointed == hiding, $"a click shows where the army is, {hiding} and not {main.World.Pointed}");
        await WaitUntil(() => !main.World.IsMoving);
        await Photograph(pictures + "spies-place");

        // Whoever takes to the woods with nobody but rangers is not told of, and nobody is while the town is damaged.
        Squad[] before = [.. rival.Squads];
        Arrange(session, () =>
        {
            rival.Squads.Clear();
            rival.Squads.Add(Squad.Fresh(session.Content, state.TakeId(), "base:ranger", level: 1));
        });
        await LookAt(capital);
        Check(!WarnsOfAnybody(), "nobody tells of an army that hides");
        Arrange(session, () =>
        {
            rival.Squads.Clear();
            rival.Squads.AddRange(before);
        });
        await LookAt(capital);
        Check(WarnsOfAnybody(), "the spies warn of it again as soon as others march with it");
        Arrange(session, () => capital.IsResting = true);
        await LookAt(capital);
        Check(!WarnsOfAnybody() && !main.PlacePanel.Words.Contains("Spies: ", StringComparison.Ordinal), "the spies of a damaged town say nothing");

        bool WarnsOfAnybody() => main.TurnList.Rows.Any(row => row.Text.StartsWith("Spies: ", StringComparison.Ordinal));
    }

    /// <summary>Opens all of the list at the left, and scrolls to its last line.</summary>
    private async Task ScrollToTheEndOfTheList()
    {
        await ShowAllOfTheList();
        await ScrollTo(Find<Button>(main.TurnList).Last());
        Check(Find<ScrollContainer>(main.TurnList).Single().ScrollVertical > 0 || !main.Dialog.IsCrowded, "with the largest text the whole list is longer than its room");
    }

    /// <summary>With the largest text the list is folded away, and with a lot of news its last line can stand for the rest of it.</summary>
    private async Task ShowAllOfTheList()
    {
        foreach (string way in (string[])["To do: ", "and "])
        {
            if (Find<Button>(main.TurnList).SingleOrDefault(button => button.IsVisibleInTree() && button.Text.StartsWith(way, StringComparison.Ordinal)) is { ButtonPressed: false } more)
            {
                await ScrollTo(more);
                await Click(more.GetGlobalRect().GetCenter());
            }
        }
    }
}
