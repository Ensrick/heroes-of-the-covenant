using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content;

/// <summary>
/// Whom everybody can have: the troops of every race that a faith has in a culture, with the numbers in which races and cultures
/// differ. A pack can check by it that it says what its author meant.
/// </summary>
public static class Offers
{
    private static readonly string[] Columns = ["culture", "faith", "race", "unit", "role", "figures", "health", "armour", "shoots", "speed", "speedWithCustoms", "march"];

    /// <summary>What the columns are called, and then a line for each unit. Tabs stand between the columns. The order is always the same.</summary>
    public static IEnumerable<string> Lines(GameContent content) =>
        (from culture in content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal)
         from faith in content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal)
         from race in content.RacesFor(faith, culture)

         // Nobody plays with a single pick, but further ones would change more than the customs do.
         let people = Factions.Create(content, "offers", faith, culture, [race])
         from unit in content.RecruitsOf(people).Where(unit => unit.Conventional)
         let customs = SquadChange.Sum(content.ChangesOf(people, unit))
         select (object[])
         [
             culture.Id, faith.Id, race, unit.Id, unit.Role, unit.Figures, unit.Health, unit.Armour, unit.Ranged is null ? "no" : "yes",
             unit.Speed, FixedMath.ApplyBasisPoints(unit.Speed, FixedMath.Whole + customs.Speed), unit.March,
         ]).Prepend(Columns).Select(line => string.Join('\t', line));
}
