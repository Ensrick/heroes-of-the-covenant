using Covenant.Core.Balance;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>Some champions heal their army with the mana that they did not need. It comes on top of the rest that everybody gets.</summary>
public sealed partial class Campaign
{
    /// <summary>The armies of a player with somebody who heals them, and how much health they give back. It has to be asked before their mana is back.</summary>
    private (Army Army, int Health)[] TendedBy(int player) =>
        [.. State.Armies.Where(army => army.Owner == player).Select(army => (Army: army, Health: army.Squads.Sum(TendingOf))).Where(tended => tended.Health > 0)];

    /// <summary>
    /// Whoever has the smallest part of their health left comes first, and gets all of it back before the next one gets any. Nobody
    /// who has fallen comes back by it.
    /// </summary>
    private void Tend(Army army, int health)
    {
        (Squad Squad, int Figure, int Full, int Share)[] wounded =
        [
            .. from squad in army.Squads
               let full = Combat.AtLevel(Content.Rules, Content.Units[squad.Unit], Content.Units[squad.Unit].Health, squad.Level)
               from figure in Enumerable.Range(0, squad.FigureHealth.Count)
               let share = FixedMath.MulDiv(squad.FigureHealth[figure], FixedMath.Whole, full)
               orderby share
               select (squad, figure, full, share),
        ];
        foreach ((Squad squad, int figure, int full, _) in wounded)
        {
            int given = Math.Min(health, full - squad.FigureHealth[figure]);
            squad.FigureHealth[figure] += given;
            health -= given;
        }
    }
}
