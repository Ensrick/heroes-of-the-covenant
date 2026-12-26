using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using static Covenant.Content.ContentChecks;

namespace Covenant.Content;

/// <summary>Whether the numbers of wide swings and of blows in turn make sense, and those of creatures who crash through a crowd or breathe.</summary>
internal static class LargeCreatureChecks
{
    /// <summary>Radius of the smallest bodies that somebody fights, in milli-tiles.</summary>
    private const int SmallBody = 300;

    /// <summary>With more blows than this nobody could tell any more in what order they come.</summary>
    private const int MostBlows = 6;

    /// <summary>What a card has room for.</summary>
    private const int LongestName = 24;

    public static IEnumerable<string> Of(UnitDef unit, GameContent content) =>
    [
        .. unit.Melee.Sweep is { } sweep ? CheckSweep(unit.Id, "melee.sweep", sweep, unit) : [],
        .. unit.Melee.Blows is { } blows ? CheckBlows(unit, blows) : [],
        .. unit.Crash is { } crash ? CheckCrash(unit, crash) : [],
        .. unit.Breath is { } breath ? CheckBreath(unit, breath, content) : [],
    ];

    /// <summary>How many small bodies stand shoulder to shoulder in an arc as far away as a blow reaches, with as many again in a second row.</summary>
    private static int RoomIn(UnitDef unit, int arc) => 2 * (1 + (int)(2L * 355 * (unit.Radius + unit.Melee.Reach) * arc / (113L * 360 * 2 * SmallBody)));

    /// <param name="id">What has the swing, and <paramref name="field"/> is the name that it has there.</param>
    /// <param name="unit">Who swings.</param>
    public static IEnumerable<string> CheckSweep(string id, string field, SweepDef sweep, UnitDef unit) =>
    [
        .. InRange(id, $"{field}.arc", sweep.Arc, 30, 360),
        .. InRange(id, $"{field}.targets", sweep.Targets, 2, 12),
        .. InRange(id, $"{field}.share", sweep.Share, FixedMath.Whole / 10, FixedMath.Whole),
        .. sweep.Arc is >= 30 and <= 360 && sweep.Targets > RoomIn(unit, sweep.Arc)
            ? (string[])[$"{id}: {field}.targets is {sweep.Targets}, but only {RoomIn(unit, sweep.Arc)} have room within its reach and its arc."] : [],
    ];

    /// <summary>Prices, captains and cards only ask for the attack of the unit, so its blows have to be that on average.</summary>
    private static IEnumerable<string> CheckBlows(UnitDef unit, IReadOnlyList<BlowDef> blows)
    {
        (long sum, long whole) = (blows.Sum(blow => (long)blow.Attack), (long)blows.Count * FixedMath.Whole);
        return
        [
            .. blows.Count is < 2 or > MostBlows ? (string[])[$"{unit.Id}: melee.blows needs 2 to {MostBlows} blows, and there {(blows.Count == 1 ? "is 1" : $"are {blows.Count}")}."] : [],
            .. blows.Where(blow => blow.Name.Length is 0 or > LongestName || !blow.Name.All(letter => letter is (>= 'a' and <= 'z') or '-'))
                .Select(blow => $"{unit.Id}: the blow '{blow.Name}' needs a name of 1 to {LongestName} small letters from a to z and hyphens."),
            .. blows.GroupBy(blow => blow.Name).Where(same => same.Count() > 1).Select(same => $"{unit.Id}: melee.blows names '{same.Key}' twice."),
            .. blows.SelectMany(blow => InRange(unit.Id, $"melee.blows, attack of '{blow.Name}',", blow.Attack, FixedMath.Whole / 10, 3 * FixedMath.Whole)),
            .. blows.SelectMany(blow => InRange(unit.Id, $"melee.blows, force of '{blow.Name}',", blow.Force ?? 0, 0, 5 * FixedMath.Whole)),
            .. sum == whole ? (string[])[] : [$"{unit.Id}: the attack of all melee.blows together is {sum}. It has to be {whole}, so that melee.attack is what they do on average."],
            .. unit.Melee.Sweep is null
                ? blows.Where(blow => !blow.Sweeps).Select(blow => $"{unit.Id}: no blow sweeps without a melee.sweep, so '{blow.Name}' does not have to say it.")
                : blows.Any(blow => blow.Sweeps) ? [] : (string[])[$"{unit.Id}: none of melee.blows sweeps, so there is no use for a melee.sweep."],
        ];
    }

    /// <summary>All of this is for creatures. Soldiers with it would burn each other, and riders never stand still for long enough.</summary>
    private static IEnumerable<string> CheckBreath(UnitDef unit, BreathDef breath, GameContent content) =>
    [
        .. unit.Role == UnitRole.Creature ? (string[])[] : [$"{unit.Id}: only a creature can have a breath."],
        .. unit.Charge is not null ? (string[])[$"{unit.Id}: whoever charges like a rider cannot have a breath as well."] : [],
        .. breath.Name.Trim().Length > 0 && breath.Name.Length <= LongestName ? (string[])[] : [$"{unit.Id}: breath.name has {breath.Name.Trim().Length} letters. It needs at least one, and there is room for {LongestName}."],
        .. breath.Name.Any(char.IsControl) ? (string[])[$"{unit.Id}: breath.name stands in the middle of a sentence, so it cannot have a line break or a tab."] : [],
        .. content.Elements.ContainsKey(breath.Element) ? (string[])[] : [$"{unit.Id}: unknown element '{breath.Element}'."],
        .. InRange(unit.Id, "breath.damage", breath.Damage, 10, 10_000),
        .. InRange(unit.Id, "breath.range", breath.Range, 1000, 8000),
        .. InRange(unit.Id, "breath.width", breath.Width, 500, 4000),
        .. InRange(unit.Id, "breath.windUpMs", breath.WindUpMs, 300, 3000),
        .. InRange(unit.Id, "breath.lastsMs", breath.LastsMs, 100, 3000),
        .. InRange(unit.Id, "breath.pauseMs", breath.PauseMs, 5000, 60_000),
        .. InRange(unit.Id, "breath.enemies", breath.Enemies, 1, 12),
    ];

    private static IEnumerable<string> CheckCrash(UnitDef unit, CrashDef crash) =>
    [
        .. InRange(unit.Id, "crash.impact", crash.Impact, 10, 10_000),
        .. InRange(unit.Id, "crash.run", crash.Run, 1000, 6000),
        .. InRange(unit.Id, "crash.speed", crash.Speed, unit.Speed, 8000),
        .. InRange(unit.Id, "crash.leanMs", crash.LeanMs, 200, 3000),
        .. InRange(unit.Id, "crash.pauseMs", crash.PauseMs, 3000, 60_000),
        .. InRange(unit.Id, "crash.enemies", crash.Enemies, 2, 12),
        .. unit.Charge is not null ? (string[])[$"{unit.Id}: whoever charges like a rider cannot crash through a crowd as well."] : [],
    ];
}
