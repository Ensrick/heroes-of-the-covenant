using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Runtime.CompilerServices;

namespace Covenant.Core.Definitions;

/// <content>What champions can become besides what they are.</content>
public sealed partial record GameContent
{
    /// <summary>
    /// What champions on a path can do. The strength of every army asks for it all the time, so each combination is only put together once.
    /// Records with other content have a table of their own.
    /// </summary>
    private static readonly ConditionalWeakTable<GameContent, ConcurrentDictionary<(string Unit, string Path, int Step), IReadOnlyList<AbilityDef>>> AbilitiesOnPaths = [];

    /// <summary>Without any nobody becomes anything else, and nothing in the game speaks of it.</summary>
    public FrozenDictionary<string, PathDef> Paths { get; init; } = FrozenDictionary<string, PathDef>.Empty;

    /// <summary>What a unit can do that is on a path: what all of its kind can, and what the steps give that it has taken. In the usual order.</summary>
    /// <param name="path">Id of the <see cref="PathDef"/>.</param>
    /// <param name="step">How many steps of it.</param>
    public IReadOnlyList<AbilityDef> AbilitiesOf(UnitDef unit, string path, int step) =>
        AbilitiesOnPaths.GetValue(this, _ => new()).GetOrAdd((unit.Id, path, step), key =>
        {
            PathStepDef[] steps = StepsOf(key.Path, key.Step);
            int better = steps.Sum(taken => taken.Better);
            IReadOnlyList<AbilityDef> own = AbilitiesOf(unit);
            IEnumerable<AbilityDef> learned = steps.SelectMany(taken => taken.Abilities ?? []).Distinct().Where(id => !own.Any(ability => ability.Id == id)).Select(id => Abilities[id]);
            return Sorted([.. own.Select(ability => better == 0 ? ability : ability.BetterBy(better)), .. learned]);
        });

    /// <summary>The mana that the steps of a path give at level 1.</summary>
    public int ManaOf(string path, int step) => StepsOf(path, step).Sum(taken => taken.Mana);

    /// <summary>
    /// Whether a building is there for the paths that it teaches. The hall of a guild is not: that its own champions learn more there is no
    /// reason to build it, and nothing changes about what else it is for.
    /// </summary>
    public bool IsAcademy(BuildingDef building) => building.Paths is { Count: > 0 } && !IsMain(WayTo(building)[0]);

    /// <summary>Whether the computer has to want a building for a reason, see <see cref="BuildingDef.IsService"/>.</summary>
    public bool IsService(BuildingDef building) => building.IsService || IsAcademy(building);

    private PathStepDef[] StepsOf(string path, int step) => Paths.TryGetValue(path, out PathDef? found) ? [.. found.Steps.Take(step)] : [];
}
