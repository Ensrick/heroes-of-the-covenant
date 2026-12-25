using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using static Covenant.Content.ContentChecks;

namespace Covenant.Content;

/// <summary>Whether the numbers of wide swings, and of creatures who crash through a crowd, make sense.</summary>
internal static class LargeCreatureChecks
{
    /// <summary>Radius of the smallest bodies that somebody fights, in milli-tiles.</summary>
    private const int SmallBody = 300;

    public static IEnumerable<string> Of(UnitDef unit) =>
    [
        .. unit.Melee.Sweep is { } sweep ? CheckSweep(unit.Id, "melee.sweep", sweep, unit) : [],
        .. unit.Crash is { } crash ? CheckCrash(unit, crash) : [],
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
