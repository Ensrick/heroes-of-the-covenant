using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>The workshops of the content by what they make, for tests that need some.</summary>
internal static class Workshops
{
    /// <summary>What stands in a town whose workshops for these kinds have so many steps. Their halls are not among it, because no squad ever asks for them.</summary>
    public static string[] Of(int steps, GearKinds kinds = GearKinds.All) =>
        [.. Kit.Kinds.Where(kind => kinds.Include(kind)).SelectMany(kind => Enumerable.Range(1, steps).Select(step => $"{BranchOf(kind)}{(step == 1 ? string.Empty : $"-{step}")}"))];

    /// <summary>The first building of those that make things of one kind.</summary>
    public static string BranchOf(GearKind kind) => kind switch
    {
        GearKind.Weapon => "base:weaponsmith",
        GearKind.Armour => "base:armourer",
        GearKind.Bow => "base:bowyer",
        _ => "base:fletcher",
    };

    /// <summary>What a squad of level 1 pays for one step of everything that it uses among these kinds.</summary>
    public static int StepFor(GameContent content, string unit, GearKinds kinds = GearKinds.All) =>
        Kit.Kinds.Where(kind => kinds.Include(kind) && GameContent.Uses(content.Units[unit], kind))
            .Sum(kind => Math.Max(1, FixedMath.ApplyBasisPoints(content.Units[unit].Price, content.Rules.Equipment.Steps!.Of(kind)!.Price)));
}
