namespace Covenant.Core.Campaigns;

/// <summary>
/// The only place that changes what a player has in gold. All of it lies together today. But settlements and armies will have gold of their own
/// one day, so whoever knows where something is paid, and which army pays or gets it, says so already.
/// </summary>
public sealed partial class Campaign
{
    /// <summary>
    /// Leaves a player with exactly this much gold, whatever they had. New games begin with it, and tests and reports set up what they need.
    /// The rules themselves only know <see cref="Pay"/> and <see cref="Earn"/>.
    /// </summary>
    public void GiveGold(int player, int gold) => State.Players[player].Gold = gold;

    /// <summary>Takes the price of something, all of it or nothing. See <see cref="CampaignView.CanPay"/>.</summary>
    /// <returns>False if there is too little gold.</returns>
    private bool Pay(int player, int price, Site? at, Army? by)
    {
        AssertOwn(player, at, by);
        if (!CanPay(player, price, at, by))
        {
            return false;
        }

        State.Players[player].Gold -= price;
        return true;
    }

    /// <summary>Gold comes to a player, or is taken from them when it is less than nothing. Nobody ever has less than none.</summary>
    /// <param name="reason">Where it comes from. All gold is the same today, so nothing asks for it yet.</param>
    /// <param name="to">The army that gets it. Null when no army does.</param>
    /// <returns>How much was missing, when more was to be taken than there was.</returns>
    private int Earn(int player, int gold, GoldReason reason, Army? to)
    {
        AssertOwn(player, at: null, to);
        Player who = State.Players[player];
        int left = who.Gold + gold;
        who.Gold = Math.Max(0, left);
        return Math.Max(0, -left);
    }

    /// <summary>Nothing would tell today if a rule named the place or the army of somebody else. So this does.</summary>
    private static void AssertOwn(int player, Site? at, Army? army)
    {
        if ((at is not null && at.Owner != player) || (army is not null && army.Owner != player))
        {
            throw new InvalidOperationException("Gold only moves at places and with armies of the player whose gold it is.");
        }
    }
}

/// <summary>Why gold comes to a player or is taken from them, when they buy nothing.</summary>
internal enum GoldReason
{
    /// <summary>What the places of a realm pay in a turn, with what is left over sold and what is missing bought.</summary>
    Upkeep,

    /// <summary>It lay at a place that an army has taken.</summary>
    Loot,

    /// <summary>The lord of a castle has given it, for something that the player did.</summary>
    Reward,

    /// <summary>A champion has stolen it.</summary>
    Theft,

    /// <summary>Something that was being built is called off.</summary>
    Refund,

    /// <summary>The maker of the map has planned it.</summary>
    Event,
}
