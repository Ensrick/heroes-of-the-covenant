using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// Whether everybody who takes the place of somebody else can do that, see <see cref="UnitDef.Replaces"/>. For each faction it has to be
/// clear who is there and who is not, whatever other packs add.
/// </summary>
internal static class ReplacementChecks
{
    public static IEnumerable<string> Run(GameContent content)
    {
        UnitDef[] all = [.. content.Units.Values.Where(unit => unit.Replaces is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        string[] wrong = [.. all.SelectMany(unit => CheckOne(unit, content))];
        return wrong.Length > 0 ? wrong : CheckEverybody(all, content);
    }

    private static IEnumerable<string> CheckOne(UnitDef unit, GameContent content)
    {
        if (!content.Units.TryGetValue(unit.Replaces!, out UnitDef? before) || before == unit)
        {
            yield return $"{unit.Id}: 'replaces' names another unit, and '{unit.Replaces}' is none.";
            yield break;
        }

        if (before.Type is { } type && type != before.Id)
        {
            yield return $"{unit.Id}: '{before.Id}' is the version that one race has of '{type}'. Whoever takes that place replaces '{type}'.";
        }

        if (before.Replaces is { } first)
        {
            yield return $"{unit.Id}: replaces '{before.Id}', which takes the place of '{first}' itself. Both can replace '{first}', each for its own factions.";
        }

        if (unit.Conventional || unit.Follows is not { Count: > 0 })
        {
            yield return $"{unit.Id}: 'replaces' needs 'follows', which says for whom, and cannot be for everybody.";
        }

        if (unit.Role == UnitRole.Champion || before.Role == UnitRole.Champion)
        {
            yield return $"{unit.Id}: only a squad can take the place of another one, and no hero is one.";
        }

        if (unit.Building != before.Building)
        {
            yield return $"{unit.Id}: comes from '{before.Building ?? "no building"}' like '{before.Id}', whose place it takes, and not from '{unit.Building}'.";
        }
    }

    /// <summary>Goes through all faiths and cultures, because the same faction can fit several entries of different packs.</summary>
    private static IEnumerable<string> CheckEverybody(IReadOnlyList<UnitDef> all, GameContent content)
    {
        HashSet<(string, string)> told = [];
        foreach (FactionDef people in content.Faiths.Keys.Order(StringComparer.Ordinal)
            .SelectMany(_ => content.Cultures.Keys.Order(StringComparer.Ordinal), (faith, culture) => new FactionDef(string.Empty, string.Empty, string.Empty, faith, culture, [])))
        {
            UnitDef[] here = [.. all.Where(unit => unit.IsFor(people))];
            foreach (UnitDef unit in here.Where(unit => content.Units[unit.Replaces!] is { Conventional: false } before && !before.IsFor(people) && told.Add((unit.Id, before.Id))))
            {
                yield return $"{unit.Id}: replaces '{unit.Replaces}', whom nobody of '{people.Faith}' and '{people.Culture}' could recruit in any case.";
            }

            foreach (IGrouping<string?, UnitDef> same in here.GroupBy(unit => unit.Replaces).Where(same => same.Count() > 1))
            {
                string names = string.Join(", ", same.Select(unit => $"'{unit.Id}'"));
                if (told.Add((names, same.Key!)))
                {
                    yield return $"'{same.Key}' can have one unit in its place and not several, but for '{people.Faith}' and '{people.Culture}' there are {names}.";
                }
            }
        }
    }
}
