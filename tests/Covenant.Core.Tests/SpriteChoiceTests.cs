using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Core.Tests;

/// <summary>
/// Which of several pictures shows a squad, without any content: only the unit, what the squad carries and the list count.
/// The whole order with cultures, weapons and races is tested with the open set.
/// </summary>
public sealed class SpriteChoiceTests
{
    private const string Unit = "test:footmen";
    private static readonly UnitDef Footmen = BattleTests.Unit(Unit, 6, 1000, 0, 50, 1000) with { Id = Unit, Arms = new ArmsDef(Hands: true) };

    /// <summary>Only the step of the armour counts, and not how good the weapons are.</summary>
    [Theory]
    [InlineData(0, null, null)]
    [InlineData(1, null, 1)]
    [InlineData(2, null, 1)]
    [InlineData(3, null, 3)]
    [InlineData(3, 0, null)]
    [InlineData(0, 2, 1)]
    public void The_highest_step_that_a_squad_reaches_shows(int craft, int? armour, int? shown)
    {
        GameContent content = With(new(Unit), new(Unit, Armour: 1), new(Unit, Armour: 3));
        Assert.Equal(new SpriteKey(Unit, Armour: shown), Shown(content, Footmen, new Kit(craft, Armour: armour)));
        Assert.Equal(new SpriteKey(Unit), Shown(content, Footmen, null));
        Assert.Equal(new SpriteKey(Unit), Shown(content, Footmen with { Arms = null }, new Kit(craft, Armour: armour)));
    }

    /// <summary>Better armour comes before the way to fight, but not for whoever has no shield while there is a record that has none either.</summary>
    [Fact]
    public void Whoever_has_no_shield_shows_none()
    {
        (SpriteKey free, SpriteKey shield, SpriteKey armour) = (new(Unit, Grip: Grip.BothHands), new(Unit, Grip: Grip.Shield), new(Unit, Armour: 2));
        GameContent content = With(free, shield, armour);
        Assert.Equal((free, armour), (Shown(content, Footmen, new Kit(2, Grip: Grip.BothHands)), Shown(content, Footmen, new Kit(2, Grip: Grip.Shield))));
        Assert.Equal((free, shield), (Shown(content, Footmen, new Kit(1, Grip: Grip.BothHands)), Shown(content, Footmen, new Kit(1, Grip: Grip.Shield))));
        Assert.Equal(armour, Shown(With(shield, armour), Footmen, new Kit(2, Grip: Grip.BothHands)));
        Assert.Null(Shown(With(shield), Footmen, new Kit(2, Grip: Grip.BothHands)));
    }

    private static SpriteKey? Shown(GameContent content, UnitDef unit, Kit? kit) => content.PicturesOf(unit, owner: null, kit) is { } shown ? SpriteKey.Of(shown.Sprites) : null;

    private static GameContent With(params SpriteKey[] keys) => new()
    {
        Rules = BattleTests.Rules,
        Elements = FrozenDictionary<string, ElementDef>.Empty,
        Faiths = FrozenDictionary<string, FaithDef>.Empty,
        Cultures = FrozenDictionary<string, CultureDef>.Empty,
        Races = FrozenDictionary<string, RaceDef>.Empty,
        Factions = FrozenDictionary<string, FactionDef>.Empty,
        Terrains = FrozenDictionary<string, TerrainDef>.Empty,
        Units = FrozenDictionary<string, UnitDef>.Empty,
        Places = FrozenDictionary<string, PlaceDef>.Empty,
        Landscapes = FrozenDictionary<string, LandscapeDef>.Empty,
        Districts = FrozenDictionary<string, DistrictDef>.Empty,
        Buildings = FrozenDictionary<string, BuildingDef>.Empty,
        Spells = FrozenDictionary<string, SpellDef>.Empty,
        Artifacts = FrozenDictionary<string, ArtifactDef>.Empty,
        Sounds = FrozenDictionary<SoundCue, SoundDef>.Empty,
        Sprites = keys.ToFrozenDictionary(key => key, key => new SpriteDef(key.Unit, FramesPerSecond: 10, Scale: 1, [], Grip: key.Grip, Armour: key.Armour)),
    };
}
