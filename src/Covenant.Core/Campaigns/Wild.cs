using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>The creatures that belong to nobody. They move into empty lairs, set out from them in bands, and roam the world.</summary>
internal static class Wild
{
    /// <summary>Turns until new creatures move into a lair that has just been cleared.</summary>
    internal static int DrawRefillTurns(Campaign campaign, Site lair)
    {
        // The sum of three dice makes very short and very long times rare.
        Rng dice = Rng.ForPurpose(campaign.State.Seed, $"refill-{lair.Id}", campaign.State.Turn);
        int faces = ((campaign.Content.Rules.Wild.RefillTurns - 1) / 3) + 1;
        return 1 + dice.Next(faces) + dice.Next(faces) + dice.Next(faces);
    }

    /// <summary>What the lairs do once per round: fill again, or send out a band.</summary>
    internal static void StirLairs(Campaign campaign, List<CampaignEvent> events)
    {
        CampaignState state = campaign.State;
        WildRules rules = campaign.Content.Rules.Wild;
        int bands = state.Armies.Count(army => army.Owner == Player.Nobody);
        foreach (Site lair in state.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Lair))
        {
            PlaceDef place = campaign.PlaceOf(lair);
            Rng dice = Rng.ForPurpose(state.Seed, $"lair-{lair.Id}", state.Turn);
            if (lair.EmptyUntil <= state.Turn && campaign.ArmyAt(lair.Position) is null)
            {
                events.Add(new LairFilled(lair.Id, lair.Owner));
                lair.EmptyUntil = null;
                lair.Owner = Player.Nobody;
                lair.Loot = dice.Between(place.LootMinimum, place.LootMaximum);
                lair.Guards.AddRange(NewCreatures(campaign, place));
            }
            else if (lair.Guards.Count > 0
                && place.Tier * rules.TurnsPerTier <= state.Turn
                && bands < rules.BandsPerPlayer * state.Players.Count
                && dice.Chance(rules.BandOdds)
                && campaign.FreeTileBeside(lair.Position, lair.Position) is { } tile)
            {
                Army band = new() { Id = state.TakeId(), Owner = Player.Nobody, Position = tile, Squads = NewCreatures(campaign, place) };
                state.Armies.Add(band);
                bands++;
                events.Add(new BandSetOut(band.Id, tile, [.. band.Squads.Select(squad => squad.Unit)]));
            }
        }
    }

    /// <summary>Where a band goes: to the closest prey that it can beat, or else anywhere nearby. Null when it stays.</summary>
    internal static GridPoint? ChooseTarget(Campaign campaign, Army band)
    {
        WildRules rules = campaign.Content.Rules.Wild;
        long strength = (long)campaign.StrengthOf(band.Squads) * FixedMath.Whole;
        GridPoint? closest = null;
        int shortest = rules.Range + 1;
        foreach (GridPoint prey in Prey(campaign).Where(prey => campaign.Map.Grid.Distance(band.Position, prey) <= 2 * rules.Range))
        {
            if (strength >= (long)campaign.StrengthOf(campaign.DefendersAt(prey)) * rules.FightOdds
                && campaign.PlanTravel(band, prey) is { ReachableSteps: > 0 } plan
                && plan.Path.TotalCost < shortest)
            {
                shortest = plan.Path.TotalCost;
                closest = prey;
            }
        }

        if (closest is not null || Campaign.MovementLeft(band.Squads) < campaign.FullMovement(band.Squads))
        {
            return closest;
        }

        Rng dice = Rng.ForPurpose(campaign.State.Seed, $"roam-{band.Id}", campaign.State.Turn);
        GridPoint anywhere = campaign.Map.Grid.Offset(band.Position, new GridPoint(dice.Between(-rules.Roam, rules.Roam), dice.Between(-rules.Roam, rules.Roam)));
        bool isFree = campaign.ArmyAt(anywhere) is null && campaign.SiteAt(anywhere) is null;
        return isFree && campaign.PlanTravel(band, anywhere) is { ReachableSteps: > 0 } ? anywhere : null;
    }

    /// <summary>The armies and places of all players. An empty lair is nothing to hunt for.</summary>
    private static IEnumerable<GridPoint> Prey(Campaign campaign) =>
        campaign.State.Armies.Where(army => army.Owner != Player.Nobody).Select(army => army.Position).Concat(
            campaign.State.Sites.Where(site => site.Owner != Player.Nobody && campaign.PlaceOf(site).Kind != PlaceKind.Lair && campaign.ArmyAt(site.Position) is null)
                .Select(site => site.Position));

    /// <summary>The usual creatures of a lair. The later it is, the more experienced they are.</summary>
    private static List<Squad> NewCreatures(Campaign campaign, PlaceDef lair)
    {
        GameRules rules = campaign.Content.Rules;
        int growth = campaign.State.Turn / rules.Wild.TurnsPerLevel;
        return [.. lair.Guards.Select(squad =>
            Squad.Fresh(campaign.Content, campaign.State.TakeId(), squad.Unit, Math.Max(squad.Level, Math.Min(squad.Level + growth, rules.TroopMaximumLevel))))];
    }
}
