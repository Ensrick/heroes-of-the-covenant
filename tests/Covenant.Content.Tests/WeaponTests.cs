using System.Collections.Frozen;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Which weapons one sees in whose hands. The rules are in docs/design/equipment.md. None of it ever decides a battle.</summary>
public sealed class WeaponTests : IDisposable
{
    private const string Light = "base:light-infantry";
    private const string Skirmisher = "base:skirmisher";
    private const string Heavy = "base:heavy-infantry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("base:human", Light, WeaponShape.Spear, WeaponShape.None)]
    [InlineData("base:human", Skirmisher, WeaponShape.Sword, WeaponShape.Javelin)]
    [InlineData("base:human", Heavy, WeaponShape.Sword, WeaponShape.None)]
    [InlineData("base:elf", Light, WeaponShape.Spear, WeaponShape.None)]
    [InlineData("base:elf", Skirmisher, WeaponShape.Sword, WeaponShape.Javelin)]
    [InlineData("base:elf", Heavy, WeaponShape.Sword, WeaponShape.None)]
    [InlineData("base:dwarf", Light, WeaponShape.Axe, WeaponShape.None)]
    [InlineData("base:dwarf", Skirmisher, WeaponShape.Axe, WeaponShape.ThrowingAxe)]
    [InlineData("base:dwarf", Heavy, WeaponShape.Axe, WeaponShape.None)]
    [InlineData("base:dwarf", "base:archer", WeaponShape.Dagger, WeaponShape.Crossbow)]
    [InlineData("base:dwarf", "base:heavy-cavalry", WeaponShape.Lance, WeaponShape.None)]
    public void Everybody_starts_with_the_weapon_of_their_type_if_their_race_can_use_it(string race, string type, WeaponShape weapon, WeaponShape shot)
    {
        LookDef look = Content.Units[Content.Races[race].VersionOf(type)].Look!;
        Assert.Equal((weapon, shot), (look.Weapon, look.Shot));
    }

    /// <summary>It belongs to the type to stop a charge, whatever it carries.</summary>
    [Fact]
    public void Only_light_infantry_has_spears_and_all_of_it_stops_riders()
    {
        foreach (RaceDef race in Content.Races.Values)
        {
            Assert.True(Content.Units[race.VersionOf(Light)].Braces);
            Assert.All((string[])[Skirmisher, Heavy], type => Assert.NotEqual(WeaponShape.Spear, Content.Units[race.VersionOf(type)].Look!.Weapon));
        }
    }

    [Fact]
    public void Shields_have_the_shape_of_a_culture_and_great_weapons_leave_no_hand_for_one()
    {
        Assert.Equal(Content.Cultures.Count, Content.Cultures.Values.Select(culture => culture.Shield).OfType<ShieldShape>().Distinct().Count());
        foreach (CultureDef culture in Content.Cultures.Values)
        {
            foreach (UnitDef unit in Content.Units.Values.Where(unit => unit.Conventional))
            {
                LookDef behind = Content.LookOf(unit, Of("base:human", culture.Id, Grip.Shield));
                LookDef free = Content.LookOf(unit, Of("base:human", culture.Id, Grip.BothHands));
                bool hasChoice = unit.Arms is { Hands: true };
                Assert.Equal(hasChoice || unit.Look!.Shield != ShieldShape.None ? culture.Shield : ShieldShape.None, behind.Shield);
                Assert.Equal(hasChoice ? (ShieldShape.None, true) : (behind.Shield, unit.Look!.Great), (free.Shield, free.Great));
                Assert.Equal((behind.Weapon, behind.Shot), (free.Weapon, free.Shot));
            }
        }
    }

    [Fact]
    public void Those_who_serve_nobody_look_as_their_unit_says() =>
        Assert.All(Content.Units.Values, unit => Assert.Equal(unit.Look, Content.LookOf(unit, owner: null)));

    /// <summary>A pack can say of a unit that it has the choice, and nothing about a shield, or that it is no ordinary soldier.</summary>
    [Theory]
    [InlineData("""{ "weapon": "axe" }""", ShieldShape.Round)]
    [InlineData("""{ "weapon": "axe", "great": true }""", ShieldShape.Round)]
    [InlineData("""{ "weapon": "axe", "shield": "oval" }""", ShieldShape.Oval)]
    public void Whoever_fights_behind_a_shield_has_one_to_see_and_nobody_has_it_with_a_great_weapon(string look, ShieldShape usual)
    {
        Write("units/guards.json", $$"""
            [{ "id": "mod:guard", "name": "Guard", "role": "infantry", "price": 100, "figures": 4, "health": 800, "armour": 0,
               "melee": { "attack": 100, "intervalMs": 1000, "reach": 450, "accuracy": 9000 }, "ranged": null, "speed": 2000, "radius": 350, "mass": 80, "march": 600,
               "strongAgainst": [], "look": {{look}}, "arms": { "hands": true }, "glyph": "Gu" }]
            """);
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        UnitDef guard = content.Units["mod:guard"];
        Assert.Equal((usual, false, 1), Seen(null));
        Assert.Equal((content.Cultures["base:medieval-european"].Shield, false, 1), Seen(Of("base:human", "base:medieval-european", Grip.Shield)));
        Assert.Equal((ShieldShape.None, true, 0), Seen(Of("base:human", "base:medieval-european", Grip.BothHands)));

        (ShieldShape?, bool, int) Seen(FactionDef? owner) => (content.LookOf(guard, owner).Shield, content.LookOf(guard, owner).Great, content.KitChangesOf(guard, owner).Count);
    }

    /// <summary>One sees who leads whom. Whoever fights with a staff or a dagger keeps that.</summary>
    [Fact]
    public void Captains_carry_what_their_infantry_carries()
    {
        UnitDef captain = Content.Units["base:captain"];
        Assert.Equal((WeaponShape.Axe, ShieldShape.Round, false), Carried(captain, Of("base:dwarf", "base:norse", Grip.Shield)));
        Assert.Equal((WeaponShape.Axe, ShieldShape.None, true), Carried(captain, Of("base:dwarf", "base:norse", Grip.BothHands)));
        Assert.Equal((WeaponShape.Sword, ShieldShape.Oval, false), Carried(Content.Units["base:warlord"], Of("base:elf", "base:celtic", Grip.Shield)));
        foreach (UnitDef other in Content.Units.Values.Where(unit => unit.Role == UnitRole.Champion && !unit.Look!.Weapon.HasFamily()))
        {
            Assert.Equal((other.Look!.Weapon, other.Look.Shield, false), Carried(other, Of("base:dwarf", "base:norse", Grip.BothHands)));
        }

        static (WeaponShape, ShieldShape, bool) Carried(UnitDef unit, FactionDef faction) => Content.LookOf(unit, faction) is var look ? (look.Weapon, look.Shield, look.Great) : default;
    }

    /// <summary>It has been decided that races make troops better, and weapons alone do not.</summary>
    [Fact]
    public void The_same_battle_goes_the_same_way_with_swords_axes_maces_and_hammers()
    {
        (ulong Hash, BattleEvent[] Events) swords = Fight(WeaponShape.Sword);
        Assert.True(swords.Events.Length > 100, "they have fought");
        foreach (WeaponShape weapon in (WeaponShape[])[WeaponShape.Spear, WeaponShape.Axe, WeaponShape.Mace, WeaponShape.Hammer])
        {
            (ulong hash, BattleEvent[] events) = Fight(weapon);
            Assert.Equal(swords.Hash, hash);
            Assert.Equal(swords.Events, events);
        }

        static (ulong, BattleEvent[]) Fight(WeaponShape weapon)
        {
            GameContent armed = Content with
            {
                Units = Content.Units.ToFrozenDictionary(unit => unit.Key, unit => unit.Value.Arms is null ? unit.Value : unit.Value with { Look = unit.Value.Look! with { Weapon = weapon } }),
            };
            MapFile map = CampaignTests.Map(new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, 0, [new SquadSpec(Light), new SquadSpec(Skirmisher)]));
            Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [new SquadSpec(Heavy), new SquadSpec(Light), new SquadSpec(Skirmisher)] }, map.Starts[1]] })
                .StartCampaign(armed, seed: 1, humanStart: null);
            Encounter encounter = campaign.EncounterAt(new GridPoint(8, 4), campaign.State.Armies[0].Squads, attacker: 0);
            Battle battle = encounter.Begin(seed: 3, number: 0);
            List<BattleEvent> events = [];
            BattleAi.PlayOut(battle, events.Add);
            return (encounter.Hash(), [.. events]);
        }
    }

    [Fact]
    public void A_race_of_a_pack_uses_its_own_weapons()
    {
        Write("races.json", """
            [{ "id": "mod:giant", "name": "Giant", "weapons": { "blows": [["spear"], ["hammer", "mace"]], "throw": "throwingAxe" },
               "traits": { "adjective": "Giant", "health": 12000, "blow": 12000, "interval": 14000, "shot": 10000, "range": 10000, "accuracy": 8000, "hair": "112233", "ears": true } }]
            """);
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal((WeaponShape.Spear, "112233", true), LookOf("mod:giant-light-infantry") is var light ? (light.Weapon, light.Hair, light.Ears) : default);
        Assert.Equal((WeaponShape.Hammer, WeaponShape.ThrowingAxe), LookOf("mod:giant-skirmisher") is var thrower ? (thrower.Weapon, thrower.Shot) : default);
        Assert.Equal((WeaponShape.Hammer, WeaponShape.None), LookOf("mod:giant-heavy-infantry") is var heavy ? (heavy.Weapon, heavy.Shot) : default);
        Assert.Equal((WeaponShape.Dagger, WeaponShape.Bow), LookOf("mod:giant-archer") is var archer ? (archer.Weapon, archer.Shot) : default);

        LookDef LookOf(string unit) => content.Units[unit].Look!;
    }

    [Theory]
    [InlineData("""{ "blows": [] }""", "mod:giant: weapons.blows needs a family, and every family a weapon.")]
    [InlineData("""{ "blows": [["sword"], []] }""", "mod:giant: weapons.blows needs a family, and every family a weapon.")]
    [InlineData("""{ "blows": [["sword"], ["axe", "sword"]] }""", "mod:giant: weapons.blows names 'sword' twice.")]
    [InlineData("""{ "blows": [["sword", "throwingAxe"]] }""", "mod:giant: weapons.blows can only name swords, spears, axes, maces and hammers, not 'throwingAxe'.")]
    [InlineData("""{ "blows": [["sword"]], "shot": "javelin" }""", "mod:giant: weapons.shot must be a bow or a crossbow.")]
    [InlineData("""{ "blows": [["sword"]], "throw": "bow" }""", "mod:giant: weapons.throw must be a javelin or a throwing axe.")]
    [InlineData("""{ "blows": [["spear"]] }""", "mod:giant: weapons.blows has nothing that mod:giant-heavy-infantry may use.")]
    public void Weapons_that_make_no_sense_say_what_is_wrong(string weapons, string expected)
    {
        Write("races.json", $$"""
            [{ "id": "mod:giant", "name": "Giant", "weapons": {{weapons}},
               "traits": { "adjective": "Giant", "health": 12000, "blow": 12000, "interval": 14000, "shot": 10000, "range": 10000, "accuracy": 8000 } }]
            """);
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "weapon": "sword", "shield": "round", "great": true }""", "null", "mod:guard: look.great needs both hands, so there is none left for a look.shield.")]
    [InlineData("""{ "weapon": "sword" }""", """{ "never": ["sword"] }""", "mod:guard: look.weapon is one that arms.never forbids.")]
    [InlineData("""{ "weapon": "sword" }""", """{ "never": ["bow"] }""", "mod:guard: arms.never can only name swords, spears, axes, maces and hammers, not 'bow'.")]
    [InlineData("""{ "weapon": "crossbow" }""", "null", "mod:guard: look.weapon is for hand to hand.")]
    public void A_unit_that_cannot_hold_what_it_has_says_what_is_wrong(string look, string arms, string expected)
    {
        Write("units/guards.json", $$"""
            [{ "id": "mod:guard", "name": "Guard", "role": "infantry", "price": 100, "figures": 4, "health": 800, "armour": 0,
               "melee": { "attack": 100, "intervalMs": 1000, "reach": 450, "accuracy": 9000 }, "ranged": null, "speed": 2000, "radius": 350, "mass": 80, "march": 600,
               "strongAgainst": [], "look": {{look}}, "arms": {{arms}}, "glyph": "Gu" }]
            """);
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private static FactionDef Of(string race, string culture, Grip grip) => Content.Factions["base:order"] with { Culture = culture, Races = [race, race, race], Grip = grip };

    private void Write(string file, string text)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_folder, file))!);
        File.WriteAllText(Path.Combine(_folder, file), text);
    }
}
