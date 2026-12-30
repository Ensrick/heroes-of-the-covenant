using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>What raiders do to a place that nobody defends any more. See <see cref="Raids"/> for how they get there.</content>
public sealed partial class Campaign
{
    /// <summary>They take what there is and leave. Where others have done that lately, they may raze the place instead. It stays with its owner.</summary>
    private void Raid(Army raiders, Site site)
    {
        raiders.IsGoingHome = true;
        if (site.Owner != Player.Nobody && Content.Rules.Raids is { } rules && PlaceOf(site).Kind is PlaceKind.Village or PlaceKind.Hamlet)
        {
            bool isRazed = site.Ruins > 0 && Rng.ForPurpose(State.Seed, $"raze-{site.Id}", State.Turn).Chance(rules.RazeOdds);
            int gold = Math.Min(State.Players[site.Owner].Gold, rules.TakenTurns * WorthOfTurn(site));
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

    /// <summary>What a place brings its owner every turn, with a gold for each of the goods. Nothing while it is damaged.</summary>
    private int WorthOfTurn(Site site)
    {
        Goods yields = YieldsOf(site);
        return site.IsDamaged ? 0 : Math.Max(0, IncomeOf(site) + yields.Food + yields.Drink + yields.Armaments + yields.Crystal);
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
