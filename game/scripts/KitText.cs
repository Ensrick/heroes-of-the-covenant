using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says in words what squads carry, and what that means for them.</summary>
internal static class KitText
{
    /// <summary>For whoever chooses between the two ways to fight.</summary>
    public const string AboutGrips = "How your infantry fights.\nShields: it holds longer, also under arrows.\nBoth hands: it hits harder, but falls sooner.";

    public static string NameOf(Grip grip) => grip switch
    {
        Grip.Shield => "Shields",
        _ => "Both hands",
    };

    /// <summary>One line about a squad that has a choice, like "Carries: spears and shields (+20 armour, -15% damage of blows)".</summary>
    /// <param name="owner">Whom it fights for, or null for nobody.</param>
    public static string Describe(GameContent content, UnitDef unit, FactionDef? owner)
    {
        LookDef look = content.LookOf(unit, owner);
        string[] thrown = look.Shot == WeaponShape.None ? [] : [Several(look.Shot)];
        string change = EffectText.Describe(SquadChange.Sum(content.KitChangesOf(unit, owner)));
        return unit.GripFor(owner) == Grip.BothHands
            ? $"Carries: {EffectText.Listed([.. thrown, $"{SeveralGreat(look.Weapon)} for both hands"])}"
            : $"Carries: {EffectText.Listed([Several(look.Weapon), "shields", .. thrown])}{(change.Length > 0 ? $" ({change})" : string.Empty)}";
    }

    /// <summary>What the choice of a faction means for its infantry. Empty if a shield changes nothing.</summary>
    /// <param name="isYours">Whether the reader leads it, or somebody else.</param>
    public static string Describe(GameContent content, FactionDef faction, bool isYours)
    {
        string whose = isYours ? "Your" : "Their";
        return content.Rules.Equipment.Shield is not { } shield ? string.Empty
            : faction.Grip == Grip.Shield ? $"{whose} infantry carries shields: they {EffectText.Does(shield)}."
            : $"{whose} infantry fights with both hands. Behind shields they would {EffectText.Does(shield)}.";
    }

    private static string Several(WeaponShape weapon) => weapon switch
    {
        WeaponShape.None => "weapons",
        WeaponShape.Staff => "staves",
        _ => $"{weapon.ToString().ToLowerInvariant()}s",
    };

    private static string SeveralGreat(WeaponShape weapon) => $"{(weapon == WeaponShape.Spear ? "long" : "great")} {Several(weapon)}";
}
