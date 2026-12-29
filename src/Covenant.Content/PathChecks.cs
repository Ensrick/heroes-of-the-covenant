using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using static Covenant.Content.ContentChecks;

namespace Covenant.Content;

/// <summary>Whether champions can take the paths of the content, and whether each step gives them something.</summary>
internal static class PathChecks
{
    public static IEnumerable<string> Run(GameContent content) => content.Paths.Values.OrderBy(path => path.Id, StringComparer.Ordinal).SelectMany(path => Check(path, content))
        .Concat(content.Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal).SelectMany(building => CheckLessons(building, content)));

    private static IEnumerable<string> Check(PathDef path, GameContent content)
    {
        foreach (string unit in path.Units.Where(id => !content.Units.TryGetValue(id, out UnitDef? unit) || unit.Role != UnitRole.Champion || unit.Figures != 1).Distinct())
        {
            yield return $"{path.Id}: is for champions, who fight alone, and '{unit}' is none.";
        }

        UnitDef[] units = [.. path.Units.Distinct().Where(content.Units.ContainsKey).Select(unit => content.Units[unit])];
        if (path.Name.Length == 0 || path.Units.Count == 0 || units.Length < path.Units.Count || path.Steps.Count == 0)
        {
            yield return $"{path.Id}: needs a name, champions who can take it, none of them twice, and at least one step.";
        }

        if (path.Guild is { } guild && (!content.Districts.ContainsKey(guild) || Array.Exists(units, unit => unit.SchoolDistrict == guild)))
        {
            yield return $"{path.Id}: 'guild' names another guild whose schools teach them as well, and '{guild}' is none.";
        }

        string[] learned = [.. path.Steps.SelectMany(step => step.Abilities ?? [])];
        foreach (string ability in learned.Where(id => !content.Abilities.ContainsKey(id)).Distinct())
        {
            yield return $"{path.Id}: unknown ability '{ability}'.";
        }

        if (learned.Distinct().Count() < learned.Length || Array.Exists(units, unit => content.AbilitiesOf(unit).Any(ability => learned.Contains(ability.Id))))
        {
            yield return $"{path.Id}: 'abilities' names what is new to all who take it, so nothing twice, and nothing that their kind can do already.";
        }

        for (int number = 1; number <= path.Steps.Count; number++)
        {
            PathStepDef step = path.Steps[number - 1];
            foreach (string problem in InRange(path.Id, $"step {number}, mana", step.Mana, 0, 1000).Concat(InRange(path.Id, $"step {number}, better", step.Better, 0, FixedMath.Whole)))
            {
                yield return problem;
            }

            if (step.Abilities is not { Count: > 0 } && step.Mana == 0 && step.Better == 0)
            {
                yield return $"{path.Id}: step {number} gives nothing.";
            }

            if (!content.Buildings.Values.Any(building => building.Paths?.Contains(new PathLesson(path.Id, number)) == true))
            {
                yield return $"{path.Id}: no building teaches step {number}.";
            }
        }

        if (path.Steps.Any(step => step.Better > 0) && Array.Exists(units, unit => content.AbilitiesOf(unit).Count == 0))
        {
            yield return $"{path.Id}: 'better' is for those whose kind can do something.";
        }

        // More would make files of games that nobody can load.
        if (content.Rules.Deeds is { } deeds && deeds.DamagedTurns(path.Steps.Sum(step => Math.Clamp(step.Better, 0, FixedMath.Whole))) > SaveFile.LongestRest
            && Array.Exists(units, unit => content.AbilitiesOf(unit).Any(ability => ability.Deed == DeedKind.Sabotage)))
        {
            yield return $"{path.Id}: with 'better' they damage a place for more than {SaveFile.LongestRest} turns.";
        }

        AbilityDef[] others = [.. learned.Where(content.Abilities.ContainsKey).Select(id => content.Abilities[id])];
        foreach (UnitDef unit in units)
        {
            int orders = content.AbilitiesOf(unit).Concat(others).DistinctBy(ability => ability.Id).Count(ability => ability.Kind == AbilityKind.Order);
            if (orders > AbilityChecks.MostOrders)
            {
                yield return $"{path.Id}: {unit.Id} has {orders} abilities for orders with it, and there is room for {AbilityChecks.MostOrders}.";
            }

            foreach (string problem in others.Where(ability => ability.Sweep is not null).SelectMany(ability => LargeCreatureChecks.CheckSweep(path.Id, $"the sweep of {ability.Id} for {unit.Id}", ability.Sweep!, unit)))
            {
                yield return problem;
            }

            // Both of them come from the mana that is left, and theirs comes only from the path.
            int tends = path.Steps.Index().FirstOrDefault(step => step.Item.Abilities?.Any(id => content.Abilities.TryGetValue(id, out AbilityDef? ability) && ability.Tends > 0) == true, (-1, null!)).Index;
            bool hasMana = unit.Mana > 0 || path.Steps.Take(tends + 1).Any(step => step.Mana > 0);
            bool usesMana = unit.Mana > 0 || others.Concat(content.AbilitiesOf(unit)).Any(ability => ability.Tends > 0);
            if ((tends >= 0 && !hasMana) || (!usesMana && path.Steps.Any(step => step.Mana > 0)))
            {
                yield return $"{path.Id}: {unit.Id} has no mana. Whoever heals with it needs some from the path, and nobody else has a use for it.";
            }
        }
    }

    private static IEnumerable<string> CheckLessons(BuildingDef building, GameContent content)
    {
        IReadOnlyList<PathLesson> lessons = building.Paths ?? [];
        if (building.Paths is { Count: 0 } || lessons.DistinctBy(lesson => lesson.Path).Count() < lessons.Count)
        {
            yield return $"{building.Id}: 'paths' names each path once, with the step that champions learn there.";
        }

        foreach (PathLesson lesson in lessons)
        {
            if (!content.Paths.TryGetValue(lesson.Path, out PathDef? path) || lesson.Step < 1 || lesson.Step > path.Steps.Count)
            {
                yield return $"{building.Id}: teaches step {lesson.Step} of '{lesson.Path}', and there is none.";
            }
            else if (lesson.Step > 1 && !SchoolChecks.Before(building, content).Any(before => before.Paths?.Contains(lesson with { Step = lesson.Step - 1 }) == true))
            {
                yield return $"{building.Id}: teaches step {lesson.Step} of {lesson.Path}, so it has to extend a building that teaches the one before it.";
            }
        }
    }
}
