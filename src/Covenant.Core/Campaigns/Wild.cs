using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>The creatures that belong to nobody. They move into empty lairs, set out from them in bands, and roam the world.</summary>
internal static class Wild
{
    /// <summary>Turns until creatures move into a lair that is empty now.</summary>
    internal static int DrawRefillTurns(Campaign campaign, Site lair)
    {
        // The sum of three dice makes very short and very long times rare.
        Rng dice = Rng.ForPurpose(campaign.State.Seed, $"refill-{lair.Id}", campaign.State.Turn);
        int faces = ((campaign.Content.Rules.Wild.RefillTurns - 1) / 3) + 1;
        return 1 + dice.Next(faces) + dice.Next(faces) + dice.Next(faces);
    }

    /// <summary>What happens at the lairs once per round: creatures move into some of them, and set out from others.</summary>
    internal static void StirLairs(Campaign campaign, List<CampaignEvent> events)
    {
        CampaignState state = campaign.State;
        Site[] lairs = [.. state.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Lair)];
        foreach (Site lair in lairs.Where(lair => lair.EmptyUntil <= state.Turn))
        {
            if (campaign.ArmyAt(lair.Position) is { } army && army.Owner != Player.Nobody)
            {
                // Whoever wanted to move in has seen them. It does not matter whose lair it is, only who is there.
                lair.EmptyUntil = state.Turn + DrawRefillTurns(campaign, lair);
                continue;
            }

            events.Add(new LairFilled(lair.Id, lair.Owner));
            (lair.EmptyUntil, lair.Owner) = (null, Player.Nobody);
            Inhabitants creatures = Draw(campaign, lair);
            lair.Loot = creatures.Loot;
            lair.Guards.AddRange(SquadsOf(campaign, creatures));
            if (campaign.CanHoldArtifact(lair) && state.Artifacts.Find(artifact => artifact is { Bearer: null, Site: null }) is { } lost)
            {
                lost.Site = lair.Id;
            }
        }

        for (int start = 0; start < state.Starts.Count; start++)
        {
            SendBand(campaign, start, lairs, events);
        }
    }

    /// <summary>
    /// Now and then, a band sets out from one of the guarded lairs around a start. Every start has the same chance of it and
    /// the same limit, so nobody suffers more than others because there are more lairs around them.
    /// </summary>
    private static void SendBand(Campaign campaign, int start, Site[] lairs, List<CampaignEvent> events)
    {
        CampaignState state = campaign.State;
        WildRules rules = campaign.Content.Rules.Wild;
        Rng dice = Rng.ForPurpose(state.Seed, $"band-{start}", state.Turn);
        Army[] bands = [.. state.Armies.Where(army => army.Owner == Player.Nobody)];
        if (!dice.Chance(rules.BandOdds) || bands.Length >= rules.BandsPerStart * state.Starts.Count
            || bands.Count(band => ClosestStart(campaign, band.Position) == start) >= rules.BandsPerStart)
        {
            return;
        }

        (Site Lair, GridPoint? Tile)[] ready = [.. lairs
            .Where(lair => lair.Guards.Count > 0 && campaign.PlaceOf(lair).Tier * rules.TurnsPerTier <= state.Turn && ClosestStart(campaign, lair.Position) == start)
            .Select(lair => (lair, campaign.FreeTileBeside(lair.Position, lair.Position))).Where(lair => lair.Item2 is not null)];
        if (ready.Length == 0)
        {
            return;
        }

        (Site home, GridPoint? tile) = ready[dice.Next(ready.Length)];
        Army band = new() { Id = state.TakeId(), Owner = Player.Nobody, Position = tile!.Value, Squads = SquadsOf(campaign, Draw(campaign, home)) };
        state.Armies.Add(band);
        events.Add(new BandSetOut(band.Id, band.Position, [.. band.Squads.Select(squad => squad.Unit)]));
    }

    /// <returns>Its number.</returns>
    private static int ClosestStart(Campaign campaign, GridPoint point) =>
        campaign.State.Starts.Index().MinBy(start => campaign.Map.Grid.Distance(start.Item, point)).Index;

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

    private static Inhabitants Draw(Campaign campaign, Site lair) => Inhabitants.Draw(
        campaign.Content,
        campaign.PlaceOf(lair),
        campaign.State.Starts.Min(start => campaign.Map.Grid.Distance(start, lair.Position)),
        campaign.State.Turn,
        Rng.ForPurpose(campaign.State.Seed, $"lair-{lair.Id}", campaign.State.Turn));

    private static List<Squad> SquadsOf(Campaign campaign, Inhabitants creatures) =>
        [.. creatures.Squads.Select(squad => Squad.Fresh(campaign.Content, campaign.State.TakeId(), squad.Unit, squad.Level))];
}
