using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>When a computer player builds a tavern. No lot decides it.</summary>
internal static class TavernLots
{
    /// <summary>
    /// The next step of a tavern, once none of the player's followers is left who could join: mercenaries need no follower. Everything
    /// else that it needs has to stand there already, so nobody builds a hall for it, and one town has all steps. There has to be enough
    /// gold for the dearest one who can be hired as well, because a tavern without gold for its guests is good for nothing.
    /// </summary>
    /// <param name="home">The town where the player builds what helps the whole realm.</param>
    /// <param name="builds">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <returns>Null for nothing.</returns>
    public static ConstructBuilding? ChooseBuilding(CampaignView campaign, int player, Site home, Predicate<BuildingDef>? builds)
    {
        GameContent content = campaign.Content;
        if (content.Rules.Travellers.Bands == 0 || campaign.State.Sites.Exists(site => site.Owner == player && (site != home && site.Buildings.Exists(IsTavern) || site.UnderWay.Exists(work => work.Building is { } building && IsTavern(building)))))
        {
            return null;
        }

        BuildingDef? next = campaign.OffersAt(home).Where(building => building.Hosts is not null && builds?.Invoke(building) != false).OrderBy(building => building.Price).ThenBy(building => building.Id, StringComparer.Ordinal).FirstOrDefault();
        if (next is null)
        {
            return null;
        }

        int dearest = content.Units.Values.Where(unit => unit.Mercenary).Select(unit => unit.Price).DefaultIfEmpty().Max();
        int perTurn = Math.Min(campaign.NetIncomeOf(player), campaign.NetIncomeOnceBuilt(home, next));
        return CampaignAi.CanAfford(campaign, player, next.Price + dearest, perTurn) ? new ConstructBuilding(home.Id, next.Id) : null;

        bool IsTavern(string building) => content.Buildings[building].Hosts is not null;
    }
}
