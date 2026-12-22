using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>What anybody can tell about those who hold places that belong to nobody. They grow stronger until somebody beats them.</summary>
public partial class CampaignView
{
    /// <summary>Whether those who hold a place grow stronger as time goes by. Everybody else has to fight for that.</summary>
    public static bool AreGrowing(Site site) => site.Owner == Player.Nobody && site.Guards.Count > 0;

    /// <summary>Whether more creatures join them, too. That happens in dangerous lairs, as long as there is room.</summary>
    public bool AreJoinedByOthers(Site site) =>
        AreGrowing(site) && PlaceOf(site) is { Kind: PlaceKind.Lair } lair && site.Guards.Count < Content.Rules.Wild.SquadsPerTier * (lair.Tier - 1);

    /// <summary>
    /// Whether those who hold a place have grown stronger since a turn. Whoever has not seen them since then can expect it, but
    /// somebody else may have beaten them in the meantime.
    /// </summary>
    public bool HaveGrownSince(Site site, int turn)
    {
        WildRules rules = Content.Rules.Wild;
        return AreGrowing(site) && (IsBetween(rules.TurnsPerLevel) || (IsBetween(rules.TurnsPerSquad) && AreJoinedByOthers(site)));

        // They grow at the end of a turn.
        bool IsBetween(int turns) => (State.Turn - 1) / turns > (turn - 1) / turns;
    }
}
