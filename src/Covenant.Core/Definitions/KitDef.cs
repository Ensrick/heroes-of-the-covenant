namespace Covenant.Core.Definitions;

/// <summary>How the infantry of a faction fights. Whoever puts a faction together chooses it, and it never changes during a campaign.</summary>
public enum Grip
{
    /// <summary>A weapon in one hand and a shield in the other.</summary>
    Shield,

    /// <summary>A great weapon in both hands. The numbers in the unit files are those of such a squad.</summary>
    BothHands,
}

/// <summary>What a type of troops can do with weapons.</summary>
/// <param name="Hands">Whether the faction decides between a shield and both hands for it. Everybody else keeps what they have.</param>
/// <param name="Never">Weapons that this type never fights with, whatever its race can use. Null if there are none.</param>
public sealed record ArmsDef(bool Hands = false, IReadOnlyList<WeaponShape>? Never = null);

/// <summary>
/// Which weapons the people of a race can use. That is only seen and said: no rule ever asks for it, so a squad with axes is
/// exactly as strong as one with swords.
/// </summary>
/// <param name="Blows">The families for fighting hand to hand, and the weapons of each. Whoever cannot have the weapon of their type takes the first of these.</param>
/// <param name="Shot">What stands in for a bow.</param>
/// <param name="Throw">What stands in for a javelin.</param>
public sealed record RaceWeapons(IReadOnlyList<IReadOnlyList<WeaponShape>> Blows, WeaponShape Shot = WeaponShape.Bow, WeaponShape Throw = WeaponShape.Javelin)
{
    /// <summary>The same troops with the weapons of this race.</summary>
    /// <param name="arms">What their type can do with weapons, or null if it says nothing about it.</param>
    public LookDef Arm(LookDef look, ArmsDef? arms) => look with
    {
        Weapon = !look.Weapon.HasFamily() || Blows.Any(family => family.Contains(look.Weapon)) ? look.Weapon
            : Blows.SelectMany(family => family).Where(weapon => arms?.Never?.Contains(weapon) != true).DefaultIfEmpty(look.Weapon).First(),
        Shot = look.Shot switch
        {
            WeaponShape.Bow => Shot,
            WeaponShape.Javelin => Throw,
            _ => look.Shot,
        },
    };
}

public static class WeaponShapes
{
    /// <summary>Whether races differ in who fights with it. Anybody can have a dagger, a club or a staff, and any rider a lance.</summary>
    public static bool HasFamily(this WeaponShape weapon) =>
        weapon is WeaponShape.Sword or WeaponShape.Spear or WeaponShape.Axe or WeaponShape.Mace or WeaponShape.Hammer;

    public static bool IsShot(this WeaponShape weapon) => weapon is WeaponShape.Bow or WeaponShape.Crossbow;

    public static bool IsThrown(this WeaponShape weapon) => weapon is WeaponShape.Javelin or WeaponShape.ThrowingAxe;
}

/// <summary>What the things that squads carry change in battle.</summary>
/// <param name="Shield">What a shield changes about those who could fight with both hands instead. Null if it changes nothing.</param>
public sealed record EquipmentRules(SquadChange? Shield = null);
