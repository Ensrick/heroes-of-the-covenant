using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content;

/// <summary>Rules a JSON schema cannot express: ranges and references between records.</summary>
internal static class ContentChecks
{
    public static IEnumerable<string> Run(GameContent content)
    {
        IEnumerable<string> problems = CheckRules(content.Rules);
        foreach (FaithDef faith in content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal))
        {
            problems = problems.Concat(CheckFaith(faith, content));
        }

        foreach (TerrainDef terrain in content.Terrains.Values.OrderBy(terrain => terrain.Id, StringComparer.Ordinal))
        {
            problems = problems
                .Concat(InRange(terrain.Id, "moveCost", terrain.MoveCost, 0, 1000))
                .Concat(IsColor(terrain.Id, terrain.Color));
        }

        foreach (UnitDef unit in content.Units.Values.OrderBy(unit => unit.Id, StringComparer.Ordinal))
        {
            problems = problems.Concat(CheckUnit(unit, content));
        }

        foreach (LairDef lair in content.Lairs.Values.OrderBy(lair => lair.Id, StringComparer.Ordinal))
        {
            problems = problems
                .Concat(InRange(lair.Id, "tier", lair.Tier, 1, LairDef.HighestTier))
                .Concat(InRange(lair.Id, "lootMinimum", lair.LootMinimum, 0, lair.LootMaximum))
                .Concat(InRange(lair.Id, "guards", lair.Guards.Count, 1, content.Rules.ArmyMaximumSquads))
                .Concat(CheckSquads(lair.Id, lair.Guards, content));
        }

        for (int tier = 1; tier <= LairDef.HighestTier; tier++)
        {
            int wanted = tier;
            problems = content.Lairs.Values.Any(lair => lair.Tier == wanted) ? problems : problems.Append($"There is no lair of tier {wanted}.");
        }

        return problems;
    }

    public static IEnumerable<string> CheckSquads(string id, IEnumerable<SquadSpec> squads, GameContent content)
    {
        foreach (SquadSpec squad in squads)
        {
            if (!content.Units.TryGetValue(squad.Unit, out UnitDef? unit))
            {
                yield return $"{id}: unknown unit '{squad.Unit}'.";
            }
            else if (squad.Level < 1 || squad.Level > Combat.MaximumLevel(content.Rules, unit))
            {
                yield return $"{id}: '{squad.Unit}' cannot be level {squad.Level}.";
            }
        }
    }

    private static IEnumerable<string> CheckRules(GameRules rules) =>
    [
        .. InRange("rules", "rollMinimum", rules.RollMinimum, 1, FixedMath.Whole),
        .. InRange("rules", "rollMaximum", rules.RollMaximum, FixedMath.Whole, 5 * FixedMath.Whole),
        .. InRange("rules", "criticalChance", rules.CriticalChance, 0, FixedMath.Whole),
        .. InRange("rules", "criticalDamage", rules.CriticalDamage, FixedMath.Whole, 5 * FixedMath.Whole),
        .. InRange("rules", "advantageDamage", rules.AdvantageDamage, FixedMath.Whole, 2 * FixedMath.Whole),
        .. InRange("rules", "troopGrowth", rules.TroopGrowth, 0, FixedMath.Whole),
        .. InRange("rules", "championGrowth", rules.ChampionGrowth, 0, FixedMath.Whole),
        .. InRange("rules", "healingPerTurn", rules.HealingPerTurn, 0, FixedMath.Whole),
        .. InRange("rules", "armyMaximumSquads", rules.ArmyMaximumSquads, 1, 20),
        .. InRange("rules", "pricingSquads", rules.PricingSquads, 1, 20),
        .. rules.LevelThresholds.Zip(rules.LevelThresholds.Skip(1)).Where(pair => pair.First >= pair.Second)
            .Select(pair => $"rules: level threshold {pair.Second} must be above {pair.First}."),
        .. rules.LevelThresholds.Count + 1 < Math.Max(rules.TroopMaximumLevel, rules.ChampionMaximumLevel)
            ? (string[])["rules: there are too few level thresholds for the highest level."]
            : [],
    ];

    private static IEnumerable<string> CheckFaith(FaithDef faith, GameContent content)
    {
        if (!content.Faiths.TryGetValue(faith.Opposes, out FaithDef? opposite))
        {
            yield return $"{faith.Id}: opposes unknown faith '{faith.Opposes}'.";
        }
        else if (opposite.Opposes != faith.Id)
        {
            yield return $"{faith.Id}: opposes {opposite.Id}, but {opposite.Id} opposes {opposite.Opposes}.";
        }

        IEnumerable<string> others = IsColor(faith.Id, faith.Color)
            .Concat(InRange(faith.Id, "startingArmy", faith.StartingArmy.Count, 0, content.Rules.ArmyMaximumSquads))
            .Concat(CheckSquads(faith.Id, faith.StartingArmy, content));
        foreach (string problem in others)
        {
            yield return problem;
        }
    }

    private static IEnumerable<string> CheckUnit(UnitDef unit, GameContent content) =>
    [
        .. content.Faiths.ContainsKey(unit.Faith) || unit.Faith == UnitDef.Neutral
            ? (string[])[]
            : [$"{unit.Id}: unknown faith '{unit.Faith}'."],
        .. InRange(unit.Id, "figures", unit.Figures, 1, UnitDef.MaximumFigures),
        .. InRange(unit.Id, "health", unit.Health, 100, 100_000),
        .. InRange(unit.Id, "armour", unit.Armour, 0, 300),
        .. InRange(unit.Id, "speed", unit.Speed, 500, 8000),
        .. InRange(unit.Id, "radius", unit.Radius, 200, 1500),
        .. InRange(unit.Id, "march", unit.March, 100, 3000),
        .. InRange(unit.Id, "melee.attack", unit.Melee.Attack, 10, 10_000),
        .. InRange(unit.Id, "melee.intervalMs", unit.Melee.IntervalMs, 200, 10_000),
        .. InRange(unit.Id, "melee.reach", unit.Melee.Reach, 100, 3000),
        .. unit.Ranged is { } ranged ? CheckRanged(unit.Id, ranged) : [],
        .. unit.Glyph.Length is 1 or 2 ? (string[])[] : [$"{unit.Id}: glyph must be one or two letters."],
    ];

    private static IEnumerable<string> CheckRanged(string id, RangedDef ranged) =>
    [
        .. InRange(id, "ranged.attack", ranged.Attack, 10, 10_000),
        .. InRange(id, "ranged.intervalMs", ranged.IntervalMs, 200, 10_000),
        .. InRange(id, "ranged.range", ranged.Range, 2000, 20_000),
        .. InRange(id, "ranged.shots", ranged.Shots, 1, 200),
        .. InRange(id, "ranged.projectileSpeed", ranged.ProjectileSpeed, 1000, 100_000),
    ];

    private static IEnumerable<string> InRange(string id, string field, int value, int minimum, int maximum) =>
        value >= minimum && value <= maximum ? [] : [$"{id}: {field} is {value}, outside {minimum} to {maximum}."];

    private static IEnumerable<string> IsColor(string id, string color) =>
        color.Length == 6 && color.All(char.IsAsciiHexDigit) ? [] : [$"{id}: color '{color}' must be six hex digits."];
}
