using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>How somebody begins to besiege a castle, and when that is over.</content>
public sealed partial class Campaign
{
    private string? Begin(Besiege order)
    {
        if (FindArmy(order.Army) is not { } army || !army.Obeys(State.ActivePlayer))
        {
            return "refusal.not-your-army";
        }

        if (State.Sites.Find(site => site.Id == order.Castle) is not { } castle || !CanBesiege(army, castle))
        {
            return "refusal.siege";
        }

        SiegeRules rules = Content.Rules.Sieges!;
        if (!Pay(army.Owner, rules.Price, at: null, by: army))
        {
            return "refusal.no-gold";
        }

        castle.Siege = new Siege(army.Owner, State.Turn + rules.Turns);
        _events.Add(new SiegeBegan(castle.Id, army.Owner, castle.Siege.Ready));
        return null;
    }

    /// <summary>At the end of every command: where nobody is left who besieges a castle, the equipment is lost.</summary>
    private void LiftSieges()
    {
        if (State.Pending is not null)
        {
            return;
        }

        foreach (Site castle in State.Sites)
        {
            if (castle.Siege is { } siege && !State.Armies.Exists(army => army.Obeys(siege.Player) && Map.Grid.AreAdjacent(army.Position, castle.Position)))
            {
                castle.Siege = null;
                _events.Add(new SiegeEnded(castle.Id, siege.Player));
            }
        }
    }
}
