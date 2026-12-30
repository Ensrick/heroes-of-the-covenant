using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>
/// What raiders do to a place that nobody defends any more, and what players can do to one that they have just conquered. See <see cref="Raids"/> for how
/// raiders get there.
/// </content>
public sealed partial class Campaign
{
    /// <summary>They take what there is and leave. Where that is little, because others have been here or the owner is poor, they may raze the place instead. It stays with its owner.</summary>
    private void Raid(Army raiders, Site site)
    {
        raiders.IsGoingHome = true;
        if (site.Owner != Player.Nobody && Content.Rules.Raids is { } rules && PlaceOf(site).Kind is PlaceKind.Village or PlaceKind.Hamlet)
        {
            int all = SpoilsAt(site);
            int gold = Math.Min(State.Players[site.Owner].Gold, all);
            bool isRazed = (site.IsDamaged || gold * 2 < all) && Rng.ForPurpose(State.Seed, $"raze-{site.Id}", State.Turn).Chance(rules.RazeOdds);
            Earn(site.Owner, -gold, GoldReason.Theft, to: null);
            raiders.Booty += gold;
            LayWaste(site, isRazed ? rules.RazedTurns : rules.PillagedTurns);
            if (isRazed)
            {
                Scatter(site, site.Owner);
            }

            _events.Add(new PlaceRaided(site.Id, site.Owner, gold, isRazed, site.Ruins));
        }

        // Nobody stays at a place of somebody else.
        MakeRoom(raiders);
    }

    /// <summary>The new owner takes what there is. Nobody comes to defend the place before it is repaired, and whoever still lives in one that is razed flees.</summary>
    private string? Sack(SackPlace order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || !CanSack(site))
        {
            return "refusal.sack";
        }

        RaidRules rules = Content.Rules.Raids!;
        int gold = SpoilsAt(site);
        Earn(site.Owner, gold, GoldReason.Loot, to: State.Armies.Find(army => army.Owner == site.Owner && army.Position == site.Position));
        LayWaste(site, order.IsRazed ? rules.RazedTurns : rules.PillagedTurns);
        site.IsResting = true;
        site.TakenOn = null;
        int safe = State.Turn + site.Ruins;
        (site.HomeBack, site.RidersBack) = (site.HomeBack is { } home ? Math.Max(home, safe) : null, site.RidersBack is { } riders ? Math.Max(riders, safe) : null);
        if (order.IsRazed)
        {
            Scatter(site, site.TakenFrom ?? Player.Nobody);
        }

        _events.Add(new PlaceSacked(site.Id, site.Owner, gold, order.IsRazed, site.Ruins));
        return null;
    }

    /// <summary>A place that is worse off already stays so.</summary>
    private void LayWaste(Site site, int turns)
    {
        int longer = Math.Max(0, turns - site.Ruins);
        LetWorkStandStill(site, longer);
        LetStudiesStandStill(site, longer);
        site.Ruins += longer;
    }

    /// <summary>When nobody is left of the raiders, whoever has beaten them gets what they carried.</summary>
    /// <returns>How much that was.</returns>
    private int TakeFromRaiders(Army raiders, int winner, Army? to)
    {
        int gold = raiders.Booty;
        raiders.Booty = 0;
        if (winner == Player.Nobody || gold == 0)
        {
            return 0;
        }

        Earn(winner, gold, GoldReason.Loot, to);
        return gold;
    }
}
