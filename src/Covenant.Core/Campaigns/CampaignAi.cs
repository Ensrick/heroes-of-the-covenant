using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// A first computer opponent. It spends its gold on troops and buildings and sends the troops to the army of its lord,
/// which goes for the closest fight it expects to win. It also moves the creatures that roam the world.
/// </summary>
public static class CampaignAi
{
    /// <summary>
    /// Whether it is up to the computer to go on. A human may have something to do first: a turn of their own, an attack to
    /// answer, or the end of the game. Their own defeat counts, as the others could go on for ever.
    /// </summary>
    public static bool IsToMove(Campaign campaign) =>
        campaign.State.Winner is null && !campaign.IsHumanTurn && !campaign.IsHumanAttacked
            && campaign.State.Players.Exists(player => player is { IsHuman: true, IsDefeated: false });

    /// <summary>
    /// Plays the turn of the active player, or of the roaming creatures, and ends it. When it attacks a human player it
    /// stops with that battle pending, because they may want to lead the defence. Call it again afterwards to go on.
    /// </summary>
    /// <param name="builds">What the player is willing to build, or null for everything. Reports find out with it what a building is worth.</param>
    public static IReadOnlyList<CampaignEvent> PlayTurn(Campaign campaign, Predicate<BuildingDef>? builds = null)
    {
        List<CampaignEvent> events = [];
        int player = campaign.State.ActivePlayer;
        while (campaign.State.Winner is null && campaign.State.ActivePlayer == player && !campaign.IsHumanAttacked)
        {
            events.AddRange(Step(campaign, builds));
        }

        return events;
    }

    /// <summary>Carries out one command of the active player, or of the roaming creatures.</summary>
    /// <param name="builds">See <see cref="PlayTurn"/>.</param>
    public static IReadOnlyList<CampaignEvent> Step(Campaign campaign, Predicate<BuildingDef>? builds = null)
    {
        int player = campaign.State.ActivePlayer;
        CommandResult result = campaign.Execute(Decide(player == Player.Nobody ? campaign : campaign.ViewOf(player), builds));

        // A command that was refused once would be refused for ever.
        return result.IsDone ? result.Events : campaign.Execute(new EndTurn()).Events;
    }

    /// <summary>
    /// What the active player, or the roaming creatures, should do next. Armies march one tile at a time, so that whatever
    /// they meet can change the plan. The same view always gives the same answer.
    /// </summary>
    /// <param name="campaign">The view of the active player. Only the creatures may know everything, because they do not use it.</param>
    /// <param name="builds">See <see cref="PlayTurn"/>.</param>
    public static CampaignCommand Decide(CampaignView campaign, Predicate<BuildingDef>? builds = null)
    {
        if (campaign.State.Pending is not null)
        {
            return new FightAutomatically();
        }

        int player = campaign.State.ActivePlayer;
        int? leading = null;
        if (player != Player.Nobody)
        {
            if (ChoosePurchase(campaign, player, builds) is { } purchase)
            {
                return purchase;
            }

            // The lord goes first, so that the others know where to follow.
            leading = campaign.ArmyOfLord(player)?.Id;
        }

        // Every step costs movement, so a turn always comes to its end.
        return campaign.State.Armies
            .Where(army => army.Owner == player && CampaignView.MovementLeft(army.Squads) > 0)
            .OrderByDescending(army => army.Id == leading)
            .Select(army => ChooseStep(campaign, army))
            .FirstOrDefault(step => step is not null) ?? (CampaignCommand)new EndTurn();
    }

    /// <summary>
    /// The next thing to buy. What soon pays for itself comes first. Everything else is drawn by lot: a squad, or now and
    /// then a level of a building. A draw stays until it has been paid, so expensive things get their turn too.
    /// </summary>
    /// <returns>Null when there is too little gold, or what is left of it would not last for the planned turns.</returns>
    private static CampaignCommand? ChoosePurchase(CampaignView campaign, int player, Predicate<BuildingDef>? builds)
    {
        CampaignState state = campaign.State;
        OpponentRules rules = campaign.Content.Rules.Opponent;
        GridPoint? lord = campaign.ArmyOfLord(player)?.Position;
        Site[] places = [.. state.Sites.Where(site => site.Owner == player).OrderBy(site => lord is { } at ? campaign.Map.Grid.Distance(at, site.Position) : 0)];
        ILookup<bool, Project> projects = places.Where(site => !site.HasBuilt)
            .SelectMany(site => campaign.BuildingsFor(site), (site, building) => (Temple: site, Building: building, Level: CampaignView.NextLevelOf(site, building)))
            .Where(next => next.Level is not null && builds?.Invoke(next.Building) != false)
            .Select(next => new Project(next.Temple, next.Building, next.Level!)).ToLookup(project => project.Level.OnlyPays);
        if (ChooseInvestment(campaign, player, projects[true]) is { } investment)
        {
            return investment;
        }

        Project[] others = [.. projects[false]];
        int owned = state.Armies.Where(army => army.Owner == player).Sum(army => army.Squads.Count) + places.Sum(site => site.Buildings.Values.Sum());
        Rng dice = Rng.ForPurpose(state.Seed, $"purchase-{player}", owned);
        int price;
        int perTurn;
        CampaignCommand purchase;
        if (others.Length > 0 && dice.Chance(rules.BuildingOdds))
        {
            Project project = others[dice.Next(others.Length)];
            price = project.Level.Price;
            perTurn = campaign.NetIncomeOf(project.Temple, project.Level);
            purchase = new ConstructBuilding(project.Temple.Id, project.Building.Id);
        }
        else if (Array.Find(places, site => campaign.RecruitsLeftAt(site) > 0) is { } place)
        {
            IReadOnlyList<UnitDef> troops = campaign.RecruitableTroops(player);
            UnitDef unit = troops[dice.Next(troops.Count)];
            price = unit.Price;
            perTurn = campaign.NetIncomeOf(player, unit);
            purchase = new RecruitSquad(place.Id, unit.Id);
        }
        else
        {
            return null;
        }

        int left = state.Players[player].Gold - price;
        return left >= 0 && left + ((long)perTurn * rules.PlannedTurns) >= 0 ? purchase : null;
    }

    /// <summary>The project that pays for itself the fastest, if there is the gold for it and it takes no longer than the rules say.</summary>
    private static ConstructBuilding? ChooseInvestment(CampaignView campaign, int player, IEnumerable<Project> projects)
    {
        Project[] offers = [.. projects.Where(project => project.Level.Price <= campaign.State.Players[player].Gold)];
        if (offers.Length == 0)
        {
            return null;
        }

        int before = campaign.NetIncomeOf(player);
        return offers.Select(offer => (Offer: offer, Gain: (long)campaign.NetIncomeOf(offer.Temple, offer.Level) - before))
            .Where(choice => choice.Gain * campaign.Content.Rules.Opponent.Payback >= choice.Offer.Level.Price)
            .OrderByDescending(choice => choice.Gain * FixedMath.Whole / choice.Offer.Level.Price)
            .Select(choice => new ConstructBuilding(choice.Offer.Temple.Id, choice.Offer.Building.Id))
            .FirstOrDefault();
    }

    private static MoveArmy? ChooseStep(CampaignView campaign, Army army)
    {
        // Only a friend in the way can stop a rested army, and then it looks for something else to do. Whoever has marched
        // already stays until tomorrow, because a step towards another goal would lead away from the best one.
        bool isRested = CampaignView.MovementLeft(army.Squads) >= campaign.FullMovement(army.Squads);
        IEnumerable<GridPoint> goals = army.Owner == Player.Nobody ? Wild.GoalsOf(campaign, army) : GoalsOf(campaign, army);
        TravelPlan? plan = goals.Select(goal => campaign.PlanTravel(army, goal)).FirstOrDefault(plan => plan is not null && (plan.ReachableSteps > 0 || !isRested));
        if (plan is null or { ReachableSteps: 0 })
        {
            return null;
        }

        // Nobody can stop where a friend stands. The last tile in reach is always free, or the goal itself.
        List<GridPoint> way = [.. plan.Path.Steps.Take(plan.ReachableSteps).Select(step => step.Point)];
        int stop = way.FindIndex(tile => campaign.ArmyAt(tile) is null);
        return new MoveArmy(army.Id, stop < 0 ? way[^1] : way[stop]);
    }

    /// <summary>Where an army would like to go, the best first. It heals on the way, so it never waits for that.</summary>
    private static IEnumerable<GridPoint> GoalsOf(CampaignView campaign, Army army)
    {
        GameRules rules = campaign.Content.Rules;
        if (campaign.ArmyOfLord(army.Owner) is { } lead && lead != army && lead.Squads.Count + army.Squads.Count <= rules.ArmyMaximumSquads)
        {
            yield return lead.Position;
        }

        long strength = (long)campaign.StrengthOf(army.Squads) * FixedMath.Whole;
        int perTurn = campaign.NetIncomeOf(army.Owner);

        // Whoever runs out of gold looks for temples and villages first. A full army has nothing left to wait for, so it
        // goes for its rivals, wherever they are, and so does everybody in the end. Until then they take what they know of
        // before they look around.
        bool isShort = campaign.State.Players[army.Owner].Gold + ((long)perTurn * rules.Opponent.PlannedTurns) < 0;
        bool isHunting = army.Squads.Count >= rules.ArmyMaximumSquads || campaign.State.Turn > rules.Opponent.Patience;
        int[] costs = campaign.TravelCosts(army);
        ILookup<bool, GridPoint> targets = Targets(campaign, army.Owner)
            .Where(target => strength >= target.Needed && CostOf(target.Position) < Pathfinder.Unreachable)
            .Select(target => target.Position).OrderBy(CostOf).ToLookup(IsFirstChoice);
        IEnumerable<GridPoint> lookouts = campaign.State.Armies.Exists(IsCatchingUp) ? [] : Scout.Lookouts(campaign, costs);
        foreach (GridPoint goal in targets[true].Concat(isHunting ? lookouts.Concat(targets[false]) : targets[false].Concat(lookouts)))
        {
            yield return goal;
        }

        int CostOf(GridPoint tile) => costs[campaign.Map.Grid.IndexOf(tile)];

        // Those who follow their lord would never reach them if the lord only looked around all the time.
        bool IsCatchingUp(Army other) => other.Owner == army.Owner && other != army && army == campaign.ArmyOfLord(army.Owner)
            && other.Squads.Count + army.Squads.Count <= rules.ArmyMaximumSquads && CostOf(other.Position) <= 2 * campaign.FullMovement(other.Squads);

        bool IsFirstChoice(GridPoint tile) =>
            (isShort && campaign.SiteAt(tile) is { } site && campaign.PlaceOf(site).Kind != PlaceKind.Lair) || (isHunting && campaign.OwnerAt(tile) != Player.Nobody);
    }

    /// <summary>Everything that could be attacked, and the strength an army should have for it, in basis points.</summary>
    private static IEnumerable<(GridPoint Position, long Needed)> Targets(CampaignView campaign, int owner)
    {
        OpponentRules rules = campaign.Content.Rules.Opponent;
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner != owner))
        {
            yield return (army.Position, campaign.StrengthOf(campaign.DefendersAt(army.Position)) * (long)(army.Owner == Player.Nobody ? rules.SiteOdds : rules.RivalOdds));
        }

        // A lair that was emptied by someone else is not worth the way.
        foreach (Site site in campaign.State.Sites.Where(site => site.Owner != owner && campaign.ArmyAt(site.Position) is null
            && (site.EmptyUntil is null || campaign.PlaceOf(site).Kind != PlaceKind.Lair)))
        {
            yield return (site.Position, campaign.StrengthOf(site.Guards) * (long)rules.SiteOdds);
        }
    }

    /// <param name="Level">The level that comes next.</param>
    private readonly record struct Project(Site Temple, BuildingDef Building, BuildingLevel Level);
}
