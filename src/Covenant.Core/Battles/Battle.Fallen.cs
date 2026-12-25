using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>Who is dead, and who is only injured, once the last figure of a squad has fallen.</content>
public sealed partial class Battle
{
    /// <summary>
    /// Whether somebody who went down in a battle that is over lives after all: they were only injured, and their side has won. After a
    /// battle without a winner nobody is left to look after them.
    /// </summary>
    public bool Recovers(BattleSquad fallen) => fallen.IsInjured && HasLost(1 - fallen.Side);

    /// <summary>
    /// Decides at once what has become of a squad, so that everybody can see it while the battle goes on. Its dice come from the seed
    /// of the battle and the id of the squad alone. So they change no others, and are the same whenever it falls.
    /// </summary>
    private void Fall(BattleSquad squad)
    {
        squad.IsInjured = Rng.ForPurpose(_seed, "injured", squad.SquadId).Chance(_rules.Injuries.ChanceOf(squad.Unit, squad.Level));
        _events.Add(new SquadFell(squad.Index, squad.IsInjured));
    }
}
