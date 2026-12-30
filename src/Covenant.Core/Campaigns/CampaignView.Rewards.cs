namespace Covenant.Core.Campaigns;

/// <content>What the lords of castles owe to those who made their land safer.</content>
public partial class CampaignView
{
    /// <summary>Whether a castle has a lord who would thank a player: one who lives in peace, or who serves them.</summary>
    public bool IsGratefulTo(Site castle, int player) => IsAtPeace(castle) || castle.Owner == player;

    /// <summary>Every lair for which a player can still get something, with the castle where an army of theirs has to come for that.</summary>
    public IEnumerable<(Site Castle, Site Lair)> RewardsFor(int player) =>
        from debt in State.Players[player].Debts
        let lair = State.Sites.Find(site => site.Id == debt.Lair)
        let castle = lair is null ? null : State.Sites.Find(site => site.Id == lair.Castle)
        where castle is not null && IsGratefulTo(castle, player)
        select (castle, lair);
}
