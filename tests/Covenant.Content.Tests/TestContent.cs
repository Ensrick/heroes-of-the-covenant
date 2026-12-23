using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>The open set, as other rules are tested with it.</summary>
internal static class TestContent
{
    /// <summary>
    /// Without skills. What a champion is best at depends on the seed, and it changes how far their army marches and sees, how it
    /// heals and how it fights. <see cref="SkillTests"/> look into that, and all others can count on their numbers.
    /// </summary>
    public static GameContent WithoutSkills { get; } = ContentLoader.Load(Folders.BaseContent) with { Skills = FrozenDictionary<string, SkillDef>.Empty };
}
