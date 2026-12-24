using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>The open set, as other rules are tested with it.</summary>
internal static class TestContent
{
    private static readonly GameContent Open = ContentLoader.Load(Folders.BaseContent);

    /// <summary>
    /// Without skills. What a champion is best at depends on the seed, and it changes how far their army marches and sees, how it
    /// heals and how it fights. <see cref="SkillTests"/> look into that, and all others can count on their numbers.
    /// </summary>
    public static GameContent WithoutSkills { get; } = Open with { Skills = FrozenDictionary<string, SkillDef>.Empty };

    /// <summary>
    /// Without people who defend their homes, so that nobody has to beat them who only wants a village or a town.
    /// <see cref="HomeDefenceTests"/> look into those.
    /// </summary>
    public static GameContent WithoutHomes { get; } = Open with { Places = Open.Places.Values.Select(place => place with { Home = null }).ToFrozenDictionary(place => place.Id) };
}
