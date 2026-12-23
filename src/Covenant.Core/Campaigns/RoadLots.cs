using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>
/// What a computer player can buy from mercenaries and merchants whom its armies pass on the road. It never goes out of its way
/// for them, but it thinks again after every few tiles, so it meets whoever is beside its way.
/// </summary>
internal static class RoadLots
{
    /// <summary>Every squad for which the army that stands with it has room.</summary>
    public static IEnumerable<(CampaignCommand Order, Squad Squad)> Mercenaries(CampaignView campaign, int player) => ArmiesOf(campaign, player)
        .Where(campaign.HasRoom).SelectMany(army => campaign.MercenariesWith(army), (army, squad) => ((CampaignCommand)new HireOnTheRoad(army.Id, squad.Id), squad));

    /// <summary>Every artifact that a champion in the army there could take.</summary>
    public static IEnumerable<(CampaignCommand Order, ArtifactDef Artifact)> Artifacts(CampaignView campaign, int player) => ArmiesOf(campaign, player)
        .Where(campaign.HasChampion).SelectMany(
            army => campaign.MerchantsWith(army).Select(merchant => merchant.Artifact).OfType<string>(),
            (army, artifact) => ((CampaignCommand)new BuyArtifactOnTheRoad(army.Id, artifact), campaign.Content.Artifacts[artifact]));

    /// <returns>Null while no merchant is with any army.</returns>
    public static CampaignCommand? Deal(CampaignView campaign, int player) =>
        ArmiesOf(campaign, player).FirstOrDefault(army => campaign.MerchantsWith(army).Count > 0) is { } buyer ? new BuyTradeOnTheRoad(buyer.Id) : null;

    private static IEnumerable<Army> ArmiesOf(CampaignView campaign, int player) => campaign.State.Armies.Where(army => army.Owner == player);
}
