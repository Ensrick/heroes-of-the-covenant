using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content;

/// <summary>
/// Whom everybody can have: the troops of every race that a faith has in a culture, with the numbers in which races and cultures
/// differ. A pack can check by it that it says what its author meant.
/// </summary>
public static class Offers
{
    private static readonly string[] Columns = ["culture", "faith", "race", "unit", "role", "figures", "health", "armour", "shoots", "speed", "speedWithCustoms", "march", "naturalArmour", "resistance", "gift", "learning"];

    /// <summary>What the columns are called, and then a line for each unit. Tabs stand between the columns. The order is always the same.</summary>
    public static IEnumerable<string> Lines(GameContent content)
    {
        yield return string.Join('\t', Columns);
        FaithDef[] faiths = [.. content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal)];
        foreach ((CultureDef culture, FaithDef faith) in content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal).SelectMany(_ => faiths, (culture, faith) => (culture, faith)))
        {
            foreach (string line in content.RacesFor(faith, culture).SelectMany(race => LinesOf(content, faith, culture, race)))
            {
                yield return line;
            }
        }
    }

    /// <summary>
    /// The same people with a faith and a culture that have these races. Those that are not there everywhere count first, or others
    /// would play in their place. They keep their own if no others have more of them, and change their culture only if no faith alone
    /// helps as much.
    /// </summary>
    public static FactionDef Under(GameContent content, FactionDef people, IReadOnlyList<string> races)
    {
        FaithDef[] faiths = [.. content.Faiths.Values.OrderBy(faith => faith.Id != people.Faith).ThenBy(faith => faith.Id, StringComparer.Ordinal)];
        (CultureDef culture, FaithDef faith) = content.Cultures.Values.OrderBy(culture => culture.Id != people.Culture).ThenBy(culture => culture.Id, StringComparer.Ordinal)
            .SelectMany(_ => faiths, (culture, faith) => (culture, faith))
            .MaxBy(home => CountIn(content.RacesFor(home.faith, home.culture)));
        return people with { Faith = faith.Id, Culture = culture.Id };

        (int Branches, int All) CountIn(IReadOnlyList<string> there) => (there.Count(race => races.Contains(race) && content.Races[race].Branch is not null), there.Count(races.Contains));
    }

    private static IEnumerable<string> LinesOf(GameContent content, FaithDef faith, CultureDef culture, string race)
    {
        // Nobody plays with a single pick, but further ones would change more than the customs do.
        FactionDef people = Factions.Create(content, "offers", faith, culture, [race]);
        foreach (UnitDef unit in content.RecruitsOf(people).Where(unit => unit.Conventional))
        {
            int speed = FixedMath.ApplyBasisPoints(unit.Speed, FixedMath.Whole + SquadChange.Sum(content.ChangesOf(people, unit)).Speed);
            yield return $"{culture.Id}\t{faith.Id}\t{race}\t{unit.Id}\t{unit.Role}\t{unit.Figures}\t{unit.Health}\t{unit.Armour}\t{(unit.Ranged is null ? "no" : "yes")}\t{unit.Speed}\t{speed}\t{unit.March}\t{unit.NaturalArmour}\t{Resistance(unit)}\t{unit.Gift?.Attack ?? 0}\t{content.LearningOf(unit)}";
        }

        // Only what the race has by nature, like "base:life=500 base:water=1500". What the faith gives is the same for everybody.
        static string Resistance(UnitDef unit) =>
            string.Join(' ', (unit.Resistance ?? new Dictionary<string, int>()).Where(entry => entry.Value != 0).OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => $"{entry.Key}={entry.Value}"));
    }
}
