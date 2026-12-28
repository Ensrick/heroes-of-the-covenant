using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using static Covenant.Content.ContentChecks;

namespace Covenant.Content;

/// <summary>Whether the abilities of champions make sense.</summary>
internal static class AbilityChecks
{
    /// <summary>For so many orders there is room beside a champion in a battle. More would be hard to choose from as well.</summary>
    internal const int MostOrders = 2;

    public static IEnumerable<string> Run(GameContent content) => content.Abilities.Values.OrderBy(ability => ability.Id, StringComparer.Ordinal).SelectMany(ability => Check(ability, content))
        .Concat(content.Units.Values.OrderBy(unit => unit.Id, StringComparer.Ordinal).SelectMany(unit => CheckRoom(unit, content)))
        .Concat(content.Rules.Deeds is { } deeds ? CheckDeeds(deeds) : []);

    private static IEnumerable<string> CheckDeeds(DeedRules deeds) =>
    [
        .. InRange("rules", "deeds.reach", deeds.Reach, Torus.DiagonalStep, 1000),
        .. InRange("rules", "deeds.movement", deeds.Movement, 0, 2000),
        .. deeds.Odds.Count is >= 1 and <= 8 && deeds.Odds.Zip(deeds.Odds.Skip(1)).All(pair => pair.First > pair.Second)
            ? (string[])[] : ["rules: deeds.odds needs 1 to 8 numbers that fall."],
        .. deeds.Odds.SelectMany(odds => InRange("rules", "deeds.odds", odds, 1, FixedMath.Whole)),
        .. InRange("rules", "deeds.harm", deeds.Harm, 0, 9000),
        .. InRange("rules", "deeds.watch", deeds.Watch, 0, SaveFile.LongestWatch),
        .. InRange("rules", "deeds.stolenTurns", deeds.StolenTurns, 1, 20),
        .. InRange("rules", "deeds.sabotagedTurns", deeds.SabotagedTurns, 1, SaveFile.LongestRest),
        .. InRange("rules", "deeds.lairShare", deeds.LairShare, 0, FixedMath.Whole),
        .. InRange("rules", "deeds.lairMost", deeds.LairMost, 0, 100_000),
        .. InRange("rules", "deeds.strongLair", deeds.StrongLair, 1, 100),
        .. deeds.EasierAt.Zip(deeds.EasierAt.Skip(1)).All(pair => pair.First < pair.Second) ? (string[])[] : ["rules: deeds.easierAt needs levels that rise."],
        .. deeds.EasierAt.SelectMany(level => InRange("rules", "deeds.easierAt", level, 2, Combat.MaximumLevel)),
    ];

    private static IEnumerable<string> CheckRoom(UnitDef unit, GameContent content)
    {
        int orders = content.AbilitiesOf(unit).Count(ability => ability.Kind == AbilityKind.Order);
        return orders > MostOrders ? [$"{unit.Id}: has {orders} abilities for orders, and there is room for {MostOrders}."] : [];
    }

    private static IEnumerable<string> Check(AbilityDef ability, GameContent content) =>
    [
        .. ability.Units.Count == 0 ? (string[])[$"{ability.Id}: is for nobody."] : [],
        .. ability.Units.Where(unit => !content.Units.ContainsKey(unit)).Select(unit => $"{ability.Id}: is for the unknown unit '{unit}'."),
        .. ability.Units.Where(id => content.Units.TryGetValue(id, out UnitDef? unit) && (unit.Role != UnitRole.Champion || unit.Figures != 1))
            .Select(unit => $"{ability.Id}: is for champions, who fight alone, and {unit} does not."),
        .. ability.Kind switch
        {
            AbilityKind.Order => [.. CheckInBattle(ability), .. CheckOrder(ability, content)],
            AbilityKind.Battle => [.. CheckInBattle(ability), .. CheckByItself(ability)],
            AbilityKind.March => CheckOnTheMap(ability),
            _ => CheckDeed(ability, content),
        },
    ];

    private static IEnumerable<string> CheckInBattle(AbilityDef ability) =>
    [
        .. InRange(ability.Id, "worth", ability.Worth, 1, 1000),
        .. InRange(ability.Id, "radius", ability.Radius, 0, 15_000),
        .. CheckChange(ability.Id, "change", ability.Change),
        .. ability.Change is { Supply: not 0 } ? (string[])[$"{ability.Id}: change.supply is how many shots somebody brings to a battle, which no ability can change any more."] : [],
        .. NotFor(ability.Id, "battles", ("quiet", ability.Quiet != 0), ("tends", ability.Tends != 0), ("deed", ability.Deed is not null)),
    ];

    private static IEnumerable<string> CheckOnTheMap(AbilityDef ability) =>
    [
        .. (ability.Quiet != 0, ability.Tends != 0) switch
        {
            (false, false) => (string[])[$"{ability.Id}: does nothing."],
            (true, true) => [$"{ability.Id}: has 'quiet' and 'tends', and one ability is one thing."],
            (true, _) => InRange(ability.Id, "quiet", ability.Quiet, 1, FixedMath.Whole - 1),
            _ => InRange(ability.Id, "tends", ability.Tends, 1, 1000),
        },
        .. NotFor(ability.Id, "a march", ("deed", ability.Deed is not null)),
        .. NothingForBattles(ability),
    ];

    private static IEnumerable<string> CheckDeed(AbilityDef ability, GameContent content) =>
    [
        .. ability.Deed is null ? (string[])[$"{ability.Id}: needs 'deed', which says what it does."] : [],
        .. content.Rules.Deeds is null ? (string[])[$"{ability.Id}: is a deed, and the rules have no 'deeds'."] : [],
        .. NotFor(ability.Id, "deeds", ("quiet", ability.Quiet != 0), ("tends", ability.Tends != 0)),
        .. NothingForBattles(ability),
    ];

    /// <summary>Its worth is what it adds to the strength of an army in battle, so on the map there is none.</summary>
    private static IEnumerable<string> NothingForBattles(AbilityDef ability) =>
    [
        .. NotFor(
            ability.Id, "the map", ("worth", ability.Worth != 0), ("radius", ability.Radius != 0), ("durationMs", ability.DurationMs != 0), ("change", ability.Change is not null),
            ("worst", ability.Worst is not null), ("sweep", ability.Sweep is not null), ("force", ability.Force is not null), ("spared", ability.Spared != 0),
            ("whileFightingMs", ability.WhileFightingMs != 0), ("hide", ability.Hide is not null)),
    ];

    private static IEnumerable<string> CheckOrder(AbilityDef ability, GameContent content) =>
    [
        .. ability is { Change: null, Worst: null, Sweep: null, Force: null, Hide: null } ? (string[])[$"{ability.Id}: does nothing."] : [],
        .. InRange(ability.Id, "durationMs", ability.DurationMs, 1000, 60_000),
        .. InRange(ability.Id, "force", ability.Force ?? FixedMath.Whole, FixedMath.Whole / 10, 5 * FixedMath.Whole),
        .. ability.Sweep is { } sweep ? ability.Units.Where(content.Units.ContainsKey).SelectMany(unit => LargeCreatureChecks.CheckSweep(ability.Id, "sweep", sweep, content.Units[unit])).Distinct() : [],
        .. ability.Hide is { } hide ? CheckHide(ability.Id, hide) : [],
        .. ability is { Radius: > 0, Change: null, Worst: null } ? (string[])[$"{ability.Id}: 'radius' says whom 'change' and 'worst' reach, and there is neither."] : [],
        .. NotFor(ability.Id, "orders", ("spared", ability.Spared != 0), ("whileFightingMs", ability.WhileFightingMs != 0)),
    ];

    private static IEnumerable<string> CheckByItself(AbilityDef ability) =>
    [
        .. ability is { Change: null, Spared: 0 } ? (string[])[$"{ability.Id}: does nothing."] : [],
        .. ability.Radius < BattleReach ? (string[])[$"{ability.Id}: 'radius' has to be at least {BattleReach}, because it helps those around its champion."] : [],
        .. InRange(ability.Id, "spared", ability.Spared, 0, 9000),
        .. InRange(ability.Id, "whileFightingMs", ability.WhileFightingMs, 0, 10_000),
        .. NotFor(
            ability.Id, "what works by itself", ("durationMs", ability.DurationMs != 0), ("worst", ability.Worst is not null), ("sweep", ability.Sweep is not null),
            ("force", ability.Force is not null), ("hide", ability.Hide is not null)),
    ];

    /// <summary>Whoever helps those around them has to reach somebody.</summary>
    private const int BattleReach = 1000;

    private static IEnumerable<string> CheckHide(string id, HideDef hide) =>
    [
        .. InRange(id, "hide.clear", hide.Clear, 0, 10_000),
        .. InRange(id, "hide.unhurtMs", hide.UnhurtMs, 0, 10_000),
        .. InRange(id, "hide.strikesHardMs", hide.StrikesHardMs, 0, 10_000),
    ];

    private static IEnumerable<string> NotFor(string id, string whom, params (string Field, bool IsThere)[] fields) =>
        fields.Where(field => field.IsThere).Select(field => $"{id}: '{field.Field}' is not for {whom}.");
}
