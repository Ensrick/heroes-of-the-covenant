using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>The creatures that belong to nobody. They move into empty lairs, grow stronger there, set out from them in bands, and roam the world.</summary>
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

    /// <summary>
    /// Now and then, all who hold a place that belongs to nobody gain a level, and in the more dangerous lairs others join
    /// them, as long as there is room. They guard as much more gold as they are worth more, like newcomers. It happens everywhere
    /// at once, and the same creatures join in all lairs of a kind, so that no start is better off than others. Nobody hears of
    /// it: whoever wants to know has to look.
    /// </summary>
    internal static void GrowStronger(Campaign campaign)
    {
        CampaignState state = campaign.State;
        GameContent content = campaign.Content;
        if (state.Turn % content.Rules.Wild.TurnsPerLevel != 0)
        {
            return;
        }

        foreach (Site site in state.Sites.Where(CampaignView.AreGrowing))
        {
            PlaceDef place = campaign.PlaceOf(site);
            int before = site.Guards.Sum(campaign.WorthOf);
            site.Guards.ForEach(squad => campaign.Strengthen(squad, Math.Min(squad.Level + 1, Combat.MaximumLevel)));
            if (campaign.AreJoinedByOthers(site))
            {
                site.Guards.Add(Squad.Fresh(content, state.TakeId(), WhoJoins(campaign, place, state.Turn), site.Guards.Min(squad => squad.Level)));
            }

            // What is new counts, and not what is there by now. Or those whom an army has nearly beaten would bring the most. Where
            // usually nobody but the people themselves defends a place, guards on a map have no loot that could grow.
            int usual = place.Guards.Sum(squad => Combat.WorthOf(content.Rules, content.Units[squad.Unit], squad.Level));
            site.Loot += usual == 0 ? 0 : FixedMath.MulDiv(site.Guards.Sum(campaign.WorthOf) - before, place.UsualLoot, usual);
        }
    }

    /// <summary>The unit that joins the creatures in every lair of a kind at the end of a turn, if there is room.</summary>
    private static string WhoJoins(Campaign campaign, PlaceDef lair, int turn)
    {
        Rng dice = Rng.ForPurpose(campaign.State.Seed, $"growth-{lair.Id}", turn);
        IReadOnlyList<SquadSpec> kin = lair.DrawGuards(dice);
        return kin[dice.Next(kin.Count)].Unit;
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
            Campaign.ForgetDeeds(lair);
            Inhabitants creatures = Draw(campaign, lair, areJoined: true);
            lair.Loot = creatures.Loot;
            lair.Guards.AddRange(SquadsOf(campaign, creatures));
            lair.Folk = Themes.Draw(campaign.Content, state, lair);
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
        Army[] bands = [.. state.Armies.Where(army => army.Obeys(Player.Nobody))];
        if (!dice.Chance(rules.BandOdds) || bands.Length >= rules.BandsPerStart * state.Starts.Count
            || bands.Count(band => campaign.Map.Grid.ClosestTo(band.Position, state.Starts) == start) >= rules.BandsPerStart)
        {
            return;
        }

        (Site Lair, GridPoint? Tile)[] ready = [.. lairs
            .Where(lair => lair.Guards.Count > 0 && campaign.PlaceOf(lair) is { SendsBands: true } place && place.Tier * rules.TurnsPerTier <= state.Turn
                && campaign.Map.Grid.ClosestTo(lair.Position, state.Starts) == start)
            .Select(lair => (lair, campaign.FreeTileBeside(lair.Position, lair.Position))).Where(lair => lair.Item2 is not null)];
        if (ready.Length == 0)
        {
            return;
        }

        (Site home, GridPoint? tile) = ready[dice.Next(ready.Length)];
        int id = state.TakeId();
        List<Squad> squads = SquadsOf(campaign, Draw(campaign, home, areJoined: false, Themes.KinOf(campaign.Content, home)));
        Army band = new()
        {
            Id = id,
            Owner = Player.Nobody,
            Position = tile!.Value,
            Squads = squads,
            Folk = Themes.OfBandFrom(campaign.Content, home, squads[0].Unit),
        };
        state.Armies.Add(band);
        events.Add(new BandSetOut(band.Id, band.Position, [.. band.Squads.Select(squad => squad.Unit)]));
    }

    /// <summary>Where a band would like to go, the best first: to the closest prey that it can beat, or else anywhere nearby.</summary>
    /// <param name="costs">What it costs the band to get anywhere.</param>
    internal static IEnumerable<GridPoint> GoalsOf(CampaignView campaign, Army band, TravelField costs)
    {
        Torus grid = campaign.Map.Grid;
        WildRules rules = campaign.Content.Rules.Wild;
        foreach ((GridPoint prey, int _) in costs.Closest(Prey(campaign).Where(prey => costs.IsWithin(prey, rules.Range) && !campaign.IsShutTo(Player.Nobody, prey)), prey => prey)
            .Where(prey => (long)campaign.StrengthAt(prey.Item, band.Squads) * FixedMath.Whole >= (long)campaign.StrengthAt(prey.Item, campaign.DefendersAt(prey.Item)) * rules.FightOdds))
        {
            yield return prey;
        }

        // The direction stays the same for the whole turn. The band follows it for as far as was drawn.
        Rng dice = Rng.ForPurpose(campaign.State.Seed, $"roam-{band.Id}", campaign.State.Turn);
        int farthest = rules.Roam / Torus.StraightStep;
        GridPoint way = new(dice.Between(-farthest, farthest), dice.Between(-farthest, farthest));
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

    /// <param name="areJoined">Whether as many others have joined them as if they had always lived there. Nobody joins a band.</param>
    /// <param name="among">Some of the groups who can live there, if nobody else can come.</param>
    internal static Inhabitants Draw(Campaign campaign, Site lair, bool areJoined, IReadOnlyList<IReadOnlyList<SquadSpec>>? among = null)
    {
        PlaceDef place = campaign.PlaceOf(lair);
        int turn = campaign.State.Turn;
        int every = campaign.Content.Rules.Wild.TurnsPerLevel;
        int distance = campaign.State.Starts.Min(start => campaign.Map.Grid.Distance(start, lair.Position));
        Rng dice = Rng.ForPurpose(campaign.State.Seed, $"lair-{lair.Id}", turn);
        return Inhabitants.Draw(campaign.Content, place, distance, turn, dice, Enumerable.Range(1, areJoined ? turn / every : 0).Select(times => WhoJoins(campaign, place, times * every)), among);
    }

    internal static List<Squad> SquadsOf(Campaign campaign, Inhabitants creatures) =>
        [.. creatures.Squads.Select(squad => Squad.Fresh(campaign.Content, campaign.State.TakeId(), squad.Unit, squad.Level))];
}
