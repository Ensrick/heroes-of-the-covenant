namespace Covenant.Core.Campaigns;

/// <summary>What a player has in gold, and what that is enough for.</summary>
public partial class CampaignView
{
    public int GoldOf(int player) => State.Players[player].Gold;

    /// <summary>Whether a player has the gold for something now. Where and for whom makes no difference yet, because all of it lies together.</summary>
    /// <param name="at">The place of the player where it is bought. Null on the road.</param>
    /// <param name="by">The army that buys it, or for whose squads it is done. Null when the place itself buys, like recruits and buildings.</param>
    public bool CanPay(int player, int price, Site? at, Army? by) => GoldOf(player) >= price;
}
