using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Who leads a faction when a game begins, for a picture of them.</summary>
internal static class Lords
{
    /// <param name="army">What the faction starts with. Its first champion is the lord.</param>
    /// <returns>Null for an army without a champion.</returns>
    public static Person? Of(GameContent content, FactionDef faction, IReadOnlyList<SquadSpec> army, Stills stills)
    {
        if (army.Select(squad => content.Units[content.VersionFor(faction, squad.Unit)]).FirstOrDefault(unit => unit.Role == UnitRole.Champion) is not { } lord)
        {
            return null;
        }

        Color cloth = new(faction.Color);
        return new Person(BattleActor.LookOf(lord), cloth, stills.Of(content.Sprites.GetValueOrDefault(lord.Id), cloth), IsLeader: true);
    }
}
