using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// A first computer opponent. It spends its gold on troops and buildings and sends the troops to the army of its lord,
/// which goes for the closest fight it expects to win, and rests when it is worn out. It also moves the creatures that
/// roam the world.
/// </summary>
public static class CampaignAi
{
    /// <summary>
    /// Lets computer players take their turns until a human has something to do: a turn of their own, an
    /// attack to answer, or the end of the game. Their own defeat counts, as the others could go on for ever.
    /// </summary>
    public static IReadOnlyList<CampaignEvent> PlayUntilHumanIsNeeded(Campaign campaign)
    {
        List<CampaignEvent> events = [];
        CampaignState state = campaign.State;
        while (state is { Winner: null, Pending: null }
            && !campaign.IsHumanTurn
            && state.Players.Exists(player => player is { IsHuman: true, IsDefeated: false }))
        {
            events.AddRange(PlayTurn(campaign));
        }

        return events;
    }

    /// <summary>
    /// Plays the turn of the active player, or of the roaming creatures, and ends it. When it attacks a human player it
    /// stops with that battle pending, because they may want to lead the defence. Call it again afterwards to go on.
    /// </summary>
    /// <param name="builds">What the player is willing to build, or null for everything. Reports find out with it what a building is worth.</param>
    public static IReadOnlyList<CampaignEvent> PlayTurn(Campaign campaign, Predicate<BuildingDef>? builds = null)
    {
        List<CampaignEvent> events = [];
        int player = campaign.State.ActivePlayer;
        int? leading = null;
        if (player != Player.Nobody)
        {
            SpendGold(campaign, player, builds, events);

            // The lord goes first, so that the others know where to follow.
            leading = campaign.ArmyOfLord(player)?.Id;
        }

        foreach (int id in campaign.State.Armies.Where(army => army.Owner == player).Select(army => army.Id).OrderByDescending(id => id == leading).ToList())
        {
            // Every move either spends movement or ends in a battle, so this stops by itself.
            while (campaign.State.Winner is null && campaign.FindArmy(id) is { } army && ChooseTarget(campaign, army) is { } target)
            {
                events.AddRange(campaign.Execute(new MoveArmy(id, target)).Events);
                if (campaign.State.Pending is not { } battle)
                {
                    break;
                }

                int defender = campaign.OwnerAt(battle.Target);
                if (defender != Player.Nobody && campaign.State.Players[defender].IsHuman)
                {
                    return events;
                }

                events.AddRange(campaign.Execute(new FightAutomatically()).Events);
            }
        }

        if (campaign.State.Winner is null)
        {
            events.AddRange(campaign.Execute(new EndTurn()).Events);
        }

        return events;
    }

    /// <summary>
    /// Buys one thing after another, drawn by lot: a squad, or now and then a level of a building. A draw stays until it
    /// has been paid, so expensive things get their turn too. It stops when what is left of the gold would not last for
    /// the planned turns.
    /// </summary>
    private static void SpendGold(Campaign campaign, int player, Predicate<BuildingDef>? builds, List<CampaignEvent> events)
    {
        CampaignState state = campaign.State;
        OpponentRules rules = campaign.Content.Rules.Opponent;
        IReadOnlyList<UnitDef> troops = campaign.RecruitableTroops(player);
        GridPoint? lord = campaign.ArmyOfLord(player)?.Position;
        Site[] places = [.. state.Sites.Where(site => site.Owner == player).OrderBy(site => lord is { } at ? campaign.Map.Grid.Distance(at, site.Position) : 0)];
        while (true)
        {
            (Site Temple, BuildingDef Building)[] plans = [.. places.Where(site => !site.HasBuilt).SelectMany(site => campaign.BuildingsFor(site)
                .Where(building => Campaign.NextLevelOf(site, building) is not null && builds?.Invoke(building) != false)
                .Select(building => (site, building)))];
            int owned = state.Armies.Where(army => army.Owner == player).Sum(army => army.Squads.Count) + places.Sum(site => site.Buildings.Values.Sum());
            Rng dice = Rng.ForPurpose(state.Seed, $"purchase-{player}", owned);
            int perTurn = campaign.IncomeOf(player) - campaign.UpkeepOf(player);
            int price;
            CampaignCommand order;
            if (plans.Length > 0 && dice.Chance(rules.BuildingOdds))
            {
                (Site temple, BuildingDef building) = plans[dice.Next(plans.Length)];
                price = Campaign.NextLevelOf(temple, building)!.Price;
                order = new ConstructBuilding(temple.Id, building.Id);
            }
            else if (Array.Find(places, site => campaign.RecruitsLeftAt(site) > 0) is { } place)
            {
                UnitDef unit = troops[dice.Next(troops.Count)];
                price = unit.Price;
                perTurn -= campaign.UpkeepOf(player, unit);
                order = new RecruitSquad(place.Id, unit.Id);
            }
            else
            {
                return;
            }

            if (state.Players[player].Gold - price + ((long)perTurn * rules.PlannedTurns) < 0 || campaign.Execute(order) is not { IsDone: true } result)
            {
                return;
            }

            events.AddRange(result.Events);
        }
    }

    private static GridPoint? ChooseTarget(Campaign campaign, Army army)
    {
        if (army.Owner == Player.Nobody)
        {
            return Wild.ChooseTarget(campaign, army);
        }

        if (campaign.ArmyOfLord(army.Owner) is { } lead && lead != army
            && lead.Squads.Count + army.Squads.Count <= campaign.Content.Rules.ArmyMaximumSquads
            && campaign.PlanTravel(army, lead.Position) is { ReachableSteps: > 0 })
        {
            return lead.Position;
        }

        int strength = campaign.StrengthOf(army.Squads);
        int full = army.Squads.Sum(campaign.WorthOf);
        int perTurn = campaign.IncomeOf(army.Owner) - campaign.UpkeepOf(army.Owner);
        bool isWorn = (long)strength * FixedMath.Whole < (long)full * campaign.Content.Rules.Opponent.Rested;
        if (isWorn && campaign.State.Players[army.Owner].Gold + perTurn >= 0)
        {
            // Without the gold for it nobody would heal, so waiting would only make things worse.
            return null;
        }

        // Whoever spends more than they earn looks for temples and villages first. A full army has nothing left to wait
        // for, so it goes for its rivals.
        bool isShort = perTurn < 0;
        bool isFull = army.Squads.Count >= campaign.Content.Rules.ArmyMaximumSquads;
        (bool IsSecondChoice, int Cost) best = (true, int.MaxValue);
        GridPoint? found = null;
        foreach ((GridPoint position, long needed) in Targets(campaign, army.Owner))
        {
            if ((long)strength * FixedMath.Whole < needed || campaign.PlanTravel(army, position) is not { ReachableSteps: > 0 } plan)
            {
                continue;
            }

            bool isFirstChoice = (isShort && campaign.SiteAt(position) is { } site && campaign.PlaceOf(site).Income > 0)
                || (isFull && campaign.OwnerAt(position) != Player.Nobody);
            (bool, int) candidate = (!isFirstChoice, plan.Path.TotalCost);
            if (candidate.CompareTo(best) < 0)
            {
                best = candidate;
                found = position;
            }
        }

        return found;
    }

    /// <summary>Everything that could be attacked, and the strength an army should have for it, in basis points.</summary>
    private static IEnumerable<(GridPoint Position, long Needed)> Targets(Campaign campaign, int owner)
    {
        OpponentRules rules = campaign.Content.Rules.Opponent;
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner != owner))
        {
            yield return (army.Position, campaign.StrengthOf(army.Squads) * (long)(army.Owner == Player.Nobody ? rules.SiteOdds : rules.RivalOdds));
        }

        // A lair that was emptied by someone else is not worth the way.
        foreach (Site site in campaign.State.Sites.Where(site => site.Owner != owner && campaign.ArmyAt(site.Position) is null
            && (site.Loot > 0 || campaign.PlaceOf(site).Kind != PlaceKind.Lair)))
        {
            yield return (site.Position, campaign.StrengthOf(site.Guards) * (long)rules.SiteOdds);
        }
    }
}
