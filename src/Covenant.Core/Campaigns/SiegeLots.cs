using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>How computer players besiege castles: like humans, before those that they would dare to attack.</summary>
internal static class SiegeLots
{
    /// <summary>Whether there is any way for a player to attack whoever is on a tile. Before a shut gate that takes gold for siege equipment.</summary>
    public static bool CanTry(CampaignView campaign, int player, GridPoint tile) => campaign.SiteAt(tile) is not { } castle || !campaign.IsShutTo(player, castle)
        || (castle.Siege is { } siege ? siege.Player == player : CampaignAi.CanAfford(campaign, player, campaign.Content.Rules.Sieges!.Price, perTurn: 0));

    /// <summary>The order to besiege a castle, for the first army that stands beside one and is strong enough. Null if there is none.</summary>
    public static Besiege? Choose(CampaignView campaign, int player, Threats threats) => (
        from army in campaign.State.Armies
        where army.Obeys(player)
        from castle in campaign.State.Sites
        where campaign.CanBesiege(army, castle) && CanTry(campaign, player, castle.Position) && Stays(campaign, army, castle, threats)
        select new Besiege(army.Id, castle.Id)).FirstOrDefault();

    /// <summary>The castle that an army besieges and does not give up. Null if it is free to go anywhere.</summary>
    public static Site? HoldOf(CampaignView campaign, Army army, Threats threats) =>
        campaign.BesiegedBy(army) is { } castle && Stays(campaign, army, castle, threats) ? castle : null;

    private static bool Stays(CampaignView campaign, Army army, Site castle, Threats threats) =>
        CampaignAi.Dares(campaign, army, castle) && !threats.IsDangerous(army.Position, army);
}
