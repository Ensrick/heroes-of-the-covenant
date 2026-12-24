using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>Who casts in the reports. Everything about spells is measured with the same body, so that the numbers stay comparable.</summary>
internal static class Casters
{
    /// <summary>
    /// The first champion whom everybody begins with, with the mana of the cheapest champion who has any. Whoever it is, they fight as
    /// always, so only the spells make a difference. In a pack where nobody casts they have no mana, and then no spell is measured.
    /// </summary>
    public static UnitDef Of(GameContent content)
    {
        UnitDef champion = content.Rules.StartingArmy.Select(squad => content.Units[squad.Unit]).First(unit => unit.Role == UnitRole.Champion);
        return champion with { Mana = content.Units.Values.Where(unit => unit.Mana > 0).OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal).FirstOrDefault()?.Mana ?? 0 };
    }
}
