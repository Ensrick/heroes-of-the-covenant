namespace Covenant.Core.Campaigns;

/// <content>The order in which the squads of an army stand. It is the order of <see cref="Army.Squads"/>, so it is saved with them.</content>
public sealed partial class Campaign
{
    private string? Arrange(ArrangeArmy order)
    {
        if (State.ActivePlayer == Player.Nobody || FindArmy(order.Army) is not { } army || army.Owner != State.ActivePlayer
            || army.Squads.Find(squad => squad.Id == order.Squad) is not { } moved)
        {
            return "refusal.not-your-army";
        }

        army.Squads.Remove(moved);
        army.Squads.Insert(Math.Clamp(order.Place, 0, army.Squads.Count), moved);
        return null;
    }
}
