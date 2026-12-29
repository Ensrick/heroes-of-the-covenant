using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>How close to a name on the map there can still be something that belongs to it, like the sword beside it.</summary>
    private const float NameMargin = 40;

    /// <summary>
    /// The army of the player goes to mercenaries on the road and hires all of them there. Then it goes after a merchant who
    /// does not wait, and buys from them.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task DealOnTheRoad(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        CampaignState state = campaign.State;
        Player player = state.Players[session.HumanPlayer];
        Army army = session.HumanArmies.Single();
        Traveller band = state.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries);
        Traveller merchant = state.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant && traveller.Artifact is not null);
        GridPoint road = await FindARoad(session, army);
        Arrange(session, () =>
        {
            GiveGold(session, 2000);
            (band.Goal, band.Position, band.Until) = (null, road, state.Turn + 5);
            band.Squads.Clear();
            band.Squads.AddRange(((string[])["base:bandit", "base:goblin", "base:wolf-rider"]).Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level: 2, culture: Squad.OfNoPeople)));
        });

        // From afar, the map says who they are and what it takes.
        await ClickOnTravellers(road);
        Check(!main.Dialog.Visible && main.Message == "Mercenaries are there." && main.World.Answer is { Title: "Too far away to deal with them", Detail: "Right-click to send the army there" },
            $"a click from afar says why nobody can be hired, not \"{main.Message}\" and \"{main.World.Answer}\"");
        await Photograph(pictures + "road-far");

        // The first right-click shows the way, and the second one goes there.
        await ClickOnTravellers(road, MouseButton.Right);
        Check(main.World.Plan?.Path.Destination == road && main.World.GoalNote is not null, "a right-click on them shows the way");
        await ClickOnTravellers(road, MouseButton.Right);
        await WaitUntil(() => main.Dialog.Visible);
        (Squad bandits, Squad goblins, Squad rider) = (band.Squads[0], band.Squads[1], band.Squads[2]);
        int price = campaign.WorthOf(rider);
        Check(SaidInDialog("Travellers on the road") && ButtonNamed(OnCard(rider)).Text.Contains($"\n{price} gold, ", StringComparison.Ordinal)
            && WordsInDialog().Any(words => words.Contains($"Mercenaries are here: {TitleOf(bandits)}, {TitleOf(goblins)}, {TitleOf(rider)}. They go on when your turn ends.", StringComparison.Ordinal)),
            $"whoever comes to them sees who can be hired, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "road-mercenaries");
        string line = Themes.ForRecruit(session.Content, session.Content.Units[rider.Unit], people: null, player.Faction, $"hired-{rider.Id}");
        await RestMouseOn(ButtonNamed(OnCard(rider)));
        Check(line.Length > 0 && ButtonNamed(OnCard(rider)).TooltipText.EndsWith($"\n\n{line}", StringComparison.Ordinal) != main.Dialog.IsCrowded,
            $"the explanation ends with a line about them if there is room for it, not \"{ButtonNamed(OnCard(rider)).TooltipText}\"");
        CheckTheExplanationShows();
        await Photograph(pictures + "road-mercenary");

        // The window opens again as long as somebody is left.
        await Choose(OnCard(rider));
        Check(player.Gold == 2000 - price && army.Squads.Contains(rider) && band.Squads.Count == 2 && main.Message == $"Hired: {TitleOf(rider)}. {line}", $"a mercenary joins the army on the road, not \"{main.Message}\"");
        Check(main.Dialog.Visible && !ButtonsNamed(OnCard(rider)).Any() && ButtonNamed(OnCard(goblins)).IsVisibleInTree(), "the others can still be hired");
        await Choose("Back");
        await CheckNewsInTheList("Mercenaries on the road", "Beside your lord's army");
        await Photograph(pictures + "road-beside");

        // Whoever has too little gold reads why.
        Arrange(session, () => GiveGold(session, 5));
        await ClickOnTravellers(band.Position);
        Check(ButtonNamed(OnCard(bandits)).Disabled && ButtonNamed(OnCard(goblins)).Disabled, "nobody comes along without gold");
        await Photograph(pictures + "road-too-dear");
        await Press(Key.Escape);
        int before = army.Squads.Count;
        Arrange(session, () => GiveGold(session, 2000));

        // Nobody is left of them in the end, and others come from far away.
        await Pick("Mercenaries on the road");
        await Choose(OnCard(bandits));
        await Choose(OnCard(goblins));
        Check(!main.Dialog.Visible && army.Squads.Count == before + 2 && band.Position != road && session.View.TravellersWith(army).Count == 0, "with the last one the whole band has joined");

        await GoAfterAMerchant(session, army, merchant, pictures);
        await LoseThem(session, army, band, pictures);
        await KeepToTheOrders(session, army, band);
    }

    /// <summary>The army is too tired to reach the merchant in this turn. The merchant walks on, the goal goes along, and they meet.</summary>
    private async Task GoAfterAMerchant(GameSession session, Army army, Traveller merchant, string pictures)
    {
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        ArtifactDef artifact = session.Content.Artifacts[merchant.Artifact!];
        GridPoint road = await FindARoad(session, army);
        Kit axes = new(2, WeaponShape.Axe, Grip.BothHands);
        Arrange(session, () =>
        {
            army.Squads.ForEach(squad => squad.Movement = 0);
            (merchant.Host, merchant.Goal, merchant.Position, merchant.Until) = (session.HumanPlayer, session.HumanPlaces.Single().Id, road, state.Turn + 3);
            merchant.Sets.Clear();
            merchant.Sets.Add(axes);
        });
        await ClickOnTravellers(road, MouseButton.Right);
        await ClickOnTravellers(road, MouseButton.Right);
        Check(!main.Dialog.Visible && main.World.Plan?.Path.Destination == road && main.World.IsUnderWay, "the way to them stays marked when it is too long for this turn");
        await Photograph(pictures + "road-goal");
        for (int turn = 0; turn < 9 && !main.Dialog.Visible; turn++)
        {
            await Press(Key.Enter);
            await WaitUntil(() => main.IsPlayersTurn || main.Dialog.Visible);
            Check(main.Dialog.Visible || main.World.Plan?.Path.Destination == merchant.Position, $"the goal goes along with the merchant to {merchant.Position}, and is not at {main.World.Plan?.Path.Destination}");
        }

        Check(SaidInDialog("Travellers on the road") && session.View.TravellersWith(army).Count > 0 && merchant.Position != road, "the army catches up with the merchant, who has gone on, and the window opens by itself");
        Check(ButtonNamed(artifact.Name).TooltipText.EndsWith("A champion in your army here takes it", StringComparison.Ordinal), "it says who takes an artifact on the road");
        await Photograph(pictures + "road-merchant");
        int gold = player.Gold;
        await Choose(artifact.Name);
        Check(player.Gold == gold - artifact.Price && state.Artifacts.Single(bought => bought.Id == artifact.Id).Bearer == player.Lord && main.Message == $"Bought: {artifact.Name}. A champion of the army here carries it now.",
            $"a champion of the army takes the artifact at once, not \"{main.Message}\"");
        await Choose("Weapons and armour, +2");
        Check(session.View.NewSetsOf(session.HumanPlayer).Single().Set == axes && merchant.Sets.Count == 0, "the merchant sells weapons on the road, too");
        await Choose($"Better trade for {session.Content.Rules.Travellers.TradeTurns} turns");
        Check(player.TradeDeal == session.Content.Rules.Travellers.TradeTurns && main.Dialog.Visible, "and better trade");
        await Choose("Back");
        await Photograph(pictures + "road-bought");
    }

    /// <summary>
    /// Mercenaries whom the army follows get out of sight, so it goes to where they were. Then they come to a village of the
    /// computer, where the player cannot deal with them, so it stops.
    /// </summary>
    private async Task LoseThem(GameSession session, Army army, Traveller band, string pictures)
    {
        CampaignState state = session.Truth.State;
        int rival = 1 - session.HumanPlayer;
        GridPoint far = state.Sites.First(site => site.Owner == rival).Position;
        await GoAfter(session, army, band, () => (band.Host, band.Goal, band.Position, band.Until) = (rival, null, far, state.Turn + 9));
        await EndTurn();
        await CheckNewsInTheList("Mercenaries out of sight", "Your army goes to where they were");
        await Photograph(pictures + "road-lost");
        await Press(Key.S);

        Site village = state.Sites.Where(site => site.Owner == Player.Nobody && session.Truth.PlaceOf(site).IsSettled).MinBy(site => session.Truth.Map.Grid.Distance(site.Position, army.Position))!;
        await GoAfter(session, army, band, () =>
        {
            village.Owner = rival;
            (band.Host, band.Goal, band.Position, band.Until) = (rival, village.Id, StepsFrom(session.Truth, village.Position).First(), state.Turn + 1);
        });
        await EndTurn();
        Check(band.Site == village.Id && main.World.Plan is null, "the army no longer follows those who have come to a place of somebody else");
        await CheckNewsInTheList($"Mercenaries at {village.Name}", "There they only deal with its owner");
        await ClickOnTravellers(village.Position);
        Check(!main.Dialog.Visible && main.World.Answer is { Title: "You cannot deal with them here", Detail: "At a place they only deal with its owner" }, $"a click on them says so, too, not \"{main.World.Answer}\"");
        await Photograph(pictures + "road-their-place");
    }

    /// <summary>
    /// What an army must not do because of those on the road: walk away from those who come to its own tile, go after them although
    /// it was told to stay, join another army, or be kept from a place where they stand.
    /// </summary>
    private async Task KeepToTheOrders(GameSession session, Army army, Traveller band)
    {
        Campaign campaign = session.Truth;
        CampaignState state = campaign.State;
        int rival = 1 - session.HumanPlayer;
        Site capital = session.HumanPlaces.Single();
        Site away = state.Sites.First(site => site.Owner == rival);
        Site temple = state.Sites.Single(site => site.Id == band.Site);
        Arrange(session, () =>
        {
            temple.Owner = Player.Nobody;
            foreach (Traveller other in state.Travellers.Where(other => other != band))
            {
                // Without anybody to hire. If the rival hired all of them there, a new band would set out for the player.
                (other.Host, other.Site, other.Goal, other.Position, other.Until) = (rival, null, away.Id, away.Position, state.Turn + 999);
                other.Squads.Clear();
            }
        });

        // They walk one step, and that is onto the tile of the army that goes after them.
        await GoAfter(session, army, band, () =>
        {
            (GridPoint from, int turns) = StepsFrom(campaign, army.Position)
                .Select(from => (From: from, Path: Pathfinder.Find(campaign.Map, from, capital.Position)!))
                .Where(way => way.Path.Steps.Count > 1 && way.Path.Steps[0].Point == army.Position)
                .SelectMany(way => Enumerable.Range(1, 50).Select(turns => (way.From, way.Path.Steps, Turns: turns, Pace: (way.Path.TotalCost + turns - 1) / turns)))
                .Where(way => way.Steps[0].Cost <= way.Pace && way.Pace < way.Steps[0].Cost + way.Steps[1].Cost).Select(way => (way.From, way.Turns)).First();
            (band.Host, band.Goal, band.Position, band.Until) = (session.HumanPlayer, capital.Id, from, state.Turn + turns);
        });
        await Press(Key.Enter);
        await WaitUntil(() => main.IsPlayersTurn || main.Dialog.Visible);
        Check(band.Position == army.Position && SaidInDialog("Travellers on the road"), $"the window opens when those whom an army follows come to its own tile {army.Position}, and they are on {band.Position}");
        await Press(Key.Escape);
        Check(!main.Dialog.Visible && main.World.Plan is null, "and the army does not walk away from them");

        // On a road they go farther in a turn than over open ground, and are still the same.
        await GoAfter(session, army, band, () =>
        {
            Torus grid = campaign.Map.Grid;
            int march = session.Content.Rules.Travellers.March / Torus.StraightStep;
            (band.Host, band.Goal, band.Until) = (rival, away.Id, state.Turn + 999);
            band.Position = Enumerable.Range(0, grid.Count).Select(grid.PointAt).First(tile => session.View.IsInSight(tile) && grid.StepsBetween(tile, band.Position) == march + 1
                && campaign.Map.TerrainAt(tile).IsPassable && campaign.SiteAt(tile) is null && campaign.ArmyAt(tile) is null);
        });
        await EndTurn();
        Check(main.World.Plan?.Path.Destination == band.Position, $"the goal goes along with somebody who has gone far on a road, to {band.Position} and not to {main.World.Plan?.Path.Destination}");

        // Whoever was told to stay stays, although those whom the army followed stood on this tile.
        await GoAfter(session, army, band, () => (band.Host, band.Goal, band.Until) = (rival, away.Id, state.Turn + 999));
        await EndTurn();
        GridPoint road = band.Position;
        Check(main.World.Plan?.Path.Destination == road, "the goal stays with those who have not moved");
        await ClickOnTravellers(road, MouseButton.Right);
        Check(army.Position == road && SaidInDialog("Travellers on the road"), "the army has reached them");
        await Press(Key.Escape);
        await Press(Key.S);
        Arrange(session, () => band.Until = state.Turn + (Pathfinder.Find(campaign.Map, road, away.Position)!.TotalCost / (5 * Torus.StraightStep)));
        for (int turn = 0; turn < 2; turn++)
        {
            await EndTurn();
            Check(band.Position != road && army.Position == road && main.World.Plan is null && !main.TurnList.Rows.Any(row => row.Text.StartsWith("Mercenaries", StringComparison.Ordinal)),
                $"an army that stays does not go after them, and is on {army.Position}, not {road}, while they are on {band.Position} and the list has \"{string.Join(" | ", main.TurnList.Rows.Select(row => row.Text))}\"");
        }

        // They pass a place. Whoever right-clicks that wants to go there.
        Arrange(session, () =>
        {
            (band.Goal, band.Position, band.Until) = (null, temple.Position, state.Turn + 999);
            army.Position = StepsFrom(campaign, temple.Position).First(tile => campaign.ArmyAt(tile) is null);
        });
        await ClickOn(temple.Position, with: MouseButton.Right);
        Check(!main.Dialog.Visible && main.World.Plan?.Path.Destination == temple.Position, "a right-click on a place shows the way there, whoever stands on its tile");

        // They come to the capital, where somebody stands already. The owner hears of them, and everybody stays where they are.
        await GoAfter(session, army, band, () =>
        {
            state.Armies.Add(new Army { Id = state.TakeId(), Owner = session.HumanPlayer, Position = capital.Position, Squads = [Squad.Fresh(session.Content, state.TakeId(), "base:light-infantry", level: 1)] });
            (band.Host, band.Goal, band.Position, band.Until) = (session.HumanPlayer, capital.Id, StepsFrom(campaign, capital.Position).First(tile => campaign.ArmyAt(tile) is null), state.Turn + 1);
        });
        await EndTurn();
        await CheckNewsInTheList($"Mercenaries at {capital.Name}", $"Until turn {state.Turn + campaign.StayAt(capital) - 1}");
        GridPoint here = army.Position;
        Check(band.Site == capital.Id && main.World.Plan is null, "the army does not follow them to where it would join another one");
        await EndTurn();
        Check(army.Position == here && session.HumanArmies.Count() == 2, $"both armies stay where they are, not on {army.Position}");
    }

    /// <summary>The player sends the army to those on the road, but it is too tired to reach them in this turn. Then something else happens to them.</summary>
    private async Task GoAfter(GameSession session, Army army, Traveller travellers, Action then)
    {
        GridPoint road = await FindARoad(session, army);
        Arrange(session, () =>
        {
            // Whatever the merchant has sold could let the army go farther than its squads can.
            session.Truth.State.Artifacts.Clear();
            army.Squads.ForEach(squad => squad.Movement = 0);
            (travellers.Site, travellers.Goal, travellers.Position) = (null, null, road);
        });
        await ClickOnTravellers(road, MouseButton.Right);
        await ClickOnTravellers(road, MouseButton.Right);
        Check(!main.Dialog.Visible && main.World.Plan?.Path.Destination == road && main.World.IsUnderWay,
            $"the army is on its way to those on {road}, not to {main.World.Plan?.Path.Destination}, and nobody asks \"{string.Join(" | ", WordsInDialog())}\" or says \"{main.Message}\"");
        Arrange(session, then);
    }

    /// <summary>
    /// A tile without a place nearby that an army reaches in one turn, but not in one or two steps. Whoever stands there must not
    /// be behind a name, because a click on it means its place.
    /// </summary>
    private async Task<GridPoint> FindARoad(GameSession session, Army army)
    {
        Torus grid = session.Truth.Map.Grid;
        return (await OpenTilesNear(session.Truth, army.Position)).First(tile => grid.StepsBetween(tile, army.Position) > 2
            && !session.Truth.State.Sites.Exists(site => grid.StepsBetween(site.Position, tile) <= 1)
            && !main.World.Names.Select(name => name.Box).Concat(main.World.Flags).Any(box => box.Grow(NameMargin).HasPoint(main.World.TravellerOnScreen(tile)))
            && session.View.PlanTravel(army, tile) is { } plan && plan.Path.TotalCost <= session.View.FullMovement(army.Squads));
    }

    private async Task ClickOnTravellers(GridPoint tile, MouseButton with = MouseButton.Left)
    {
        await LookAt(tile);
        await Click(main.World.TravellerOnScreen(tile), with);
        await WaitUntil(() => !main.IsArriving);
    }
}
