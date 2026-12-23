namespace Covenant.Core.Campaigns;

/// <summary>What an army buys from mercenaries and merchants on the road. The prices are the same as at a place, and the player pays them from the same gold.</summary>
public sealed partial class Campaign
{
    /// <summary>The army of the player whose turn it is, or null if it is somebody else's or does not exist.</summary>
    private Army? OwnArmy(int id) => State.ActivePlayer != Player.Nobody && FindArmy(id) is { } army && army.Owner == State.ActivePlayer ? army : null;

    private string? Hire(HireOnTheRoad order)
    {
        if (OwnArmy(order.Army) is not { } army)
        {
            return "refusal.not-your-army";
        }

        if (MercenariesWith(army).FirstOrDefault(candidate => candidate.Id == order.Squad) is not { } squad)
        {
            return "refusal.no-mercenary";
        }

        Player player = State.Players[army.Owner];
        int price = WorthOf(squad);
        if (player.Gold < price)
        {
            return "refusal.no-gold";
        }

        if (!HasRoom(army))
        {
            return "refusal.army-full";
        }

        player.Gold -= price;
        army.Squads.Add(squad);
        LeaveBand(squad);
        _events.Add(new MercenaryHired(army.Owner, null, army.Id, army.Position, squad.Id, squad.Unit));
        return null;
    }

    private string? Buy(BuyArtifactOnTheRoad order)
    {
        if (OwnArmy(order.Army) is not { } army)
        {
            return "refusal.not-your-army";
        }

        if (MerchantsWith(army).FirstOrDefault(merchant => merchant.Artifact == order.Artifact) is not { } seller)
        {
            return "refusal.not-for-sale";
        }

        if (!HasChampion(army))
        {
            return "refusal.no-champion-here";
        }

        Player player = State.Players[army.Owner];
        int price = Content.Artifacts[order.Artifact].Price;
        if (player.Gold < price)
        {
            return "refusal.no-gold";
        }

        player.Gold -= price;
        seller.Artifact = null;
        Artifact bought = new() { Id = order.Artifact };
        State.Artifacts.Add(bought);
        _events.Add(new ArtifactBought(army.Owner, null, order.Artifact));
        Give([bought], army);
        return null;
    }

    private string? Buy(BuySetOnTheRoad order) => OwnArmy(order.Army) is not { } army ? "refusal.not-your-army"
        : Buy(MerchantsWith(army), SetOffersFor(army), order.Number, army, site: null);

    private string? Deal(BuyTradeOnTheRoad order) => OwnArmy(order.Army) is not { } army ? "refusal.not-your-army"
        : MerchantsWith(army).Count == 0 ? "refusal.no-merchant"
        : Deal(army.Owner, site: null);
}
