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
                if (campaign.CanHoldArtifact(lair) && state.Artifacts.Find(artifact => artifact is { Bearer: null, Site: null }) is { } lost)
                {
                    lost.Site = lair.Id;
                }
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

    /// <summary>Where a band would like to go, the best first: to the closest prey that it can beat, or else anywhere nearby.</summary>
    internal static IEnumerable<GridPoint> GoalsOf(CampaignView campaign, Army band)
    {
        Torus grid = campaign.Map.Grid;
        WildRules rules = campaign.Content.Rules.Wild;
        long strength = (long)campaign.StrengthOf(band.Squads) * FixedMath.Whole;
        int[] costs = campaign.TravelCosts(band);
        foreach (GridPoint prey in Prey(campaign)
            .Where(prey => costs[grid.IndexOf(prey)] <= rules.Range && strength >= (long)campaign.StrengthOf(campaign.DefendersAt(prey)) * rules.FightOdds)
            .OrderBy(prey => costs[grid.IndexOf(prey)]))
        {
            yield return prey;
        }

        // The direction stays the same for the whole turn. The band follows it for as far as was drawn.
        Rng dice = Rng.ForPurpose(campaign.State.Seed, $"roam-{band.Id}", campaign.State.Turn);
        GridPoint way = new(dice.Between(-rules.Roam, rules.Roam), dice.Between(-rules.Roam, rules.Roam));
        GridPoint anywhere = grid.Offset(band.Position, way);
        if (campaign.FullMovement(band.Squads) - CampaignView.MovementLeft(band.Squads) < grid.Distance(default, way)
            && campaign.ArmyAt(anywhere) is null && campaign.SiteAt(anywhere) is null)
        {
            yield return anywhere;
        }
    }

    /// <summary>The armies and places of all players. An empty lair is nothing to hunt for.</summary>
    private static IEnumerable<GridPoint> Prey(CampaignView campaign) =>
        campaign.State.Armies.Where(army => army.Owner != Player.Nobody).Select(army => army.Position).Concat(
            campaign.State.Sites.Where(site => site.Owner != Player.Nobody && campaign.PlaceOf(site).Kind != PlaceKind.Lair && campaign.ArmyAt(site.Position) is null)
                .Select(site => site.Position));

    /// <summary>The usual creatures of a lair. The later it is, the more experienced they are.</summary>
    private static List<Squad> NewCreatures(Campaign campaign, PlaceDef lair)
    {
        GameRules rules = campaign.Content.Rules;
        int growth = campaign.State.Turn / rules.Wild.TurnsPerLevel;
        return [.. lair.Guards.Select(squad =>
            Squad.Fresh(campaign.Content, campaign.State.TakeId(), squad.Unit, Math.Max(squad.Level, Math.Min(squad.Level + growth, rules.Wild.HighestLevel))))];
    }
}
