using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Finds mistakes in what the schools of guilds teach, and in whom they take in.</summary>
internal static class SchoolChecks
{
    /// <summary>What a school teaches at one step, together with all those before it.</summary>
    public static IEnumerable<string> CheckSchool(BuildingDef building, GameContent content)
    {
        if (building.Studies is null && !building.Masters)
        {
            yield break;
        }

        IReadOnlyList<string> studies = building.Studies ?? [];
        foreach (string skill in studies.Where(skill => !content.Skills.ContainsKey(skill)).Distinct())
        {
            yield return $"{building.Id}: teaches unknown skill '{skill}'.";
        }

        BuildingDef[] before = [.. Before(building, content)];
        if (studies.Distinct().Count() < studies.Count || studies.Intersect(before.SelectMany(step => step.Studies ?? [])).Any())
        {
            yield return $"{building.Id}: 'studies' names what is new there, so no skill twice, and none that something before it teaches.";
        }

        if (!building.Masters && studies.Count == 0)
        {
            yield return $"{building.Id}: 'studies' says what champions can study there, and it is empty.";
        }

        if (building.Masters && (before.Any(step => step.Masters) || (studies.Count == 0 && !before.Any(step => step.Studies is { Count: > 0 }))))
        {
            yield return $"{building.Id}: 'masters' is for one step of a school, and something has to be taught there or before it.";
        }

        if (content.Districts.ContainsKey(building.District) && !content.HasStudents(building.District))
        {
            yield return $"{building.Id}: no champion belongs to '{building.District}', so nobody can study there.";
        }
    }

    /// <summary>A champion who comes with a guild is taught by that one, and nobody but champions studies.</summary>
    public static IEnumerable<string> CheckStudent(UnitDef unit, GameContent content) =>
        unit.Guild is not { } guild ? []
        : unit.Role != UnitRole.Champion || unit.District is not null ? [$"{unit.Id}: 'guild' is for a hero who comes without a district, and says whose school teaches them."]
        : content.Districts.ContainsKey(guild) ? [] : [$"{unit.Id}: unknown guild '{guild}'."];

    /// <summary>What only schools teach has to be taught at one of them.</summary>
    public static IEnumerable<string> CheckSkill(SkillDef skill, GameContent content) =>
        skill.SchoolOnly && !content.Buildings.Values.Any(building => building.Studies?.Contains(skill.Id) == true)
            ? [$"{skill.Id}: 'schoolOnly' says that only schools teach it, and none does."] : [];

    /// <summary>All that a building extends. What it extends is of a lower tier, so this comes to an end even where the rest is wrong.</summary>
    internal static IEnumerable<BuildingDef> Before(BuildingDef building, GameContent content)
    {
        while (building.After is { } before && content.Buildings.TryGetValue(before, out BuildingDef? extended) && extended.Tier < building.Tier)
        {
            yield return building = extended;
        }
    }
}
