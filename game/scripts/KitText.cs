using Covenant.Core.Definitions;
using Godot;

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

    /// <summary>
    /// One line about a squad that has a choice, or whose weapons and armour are better than usual, like
    /// "Carries: axes and shields, finely made +2 (+15% damage of blows, +40 armour)".
    /// </summary>
    /// <param name="owner">Whom it fights for, or null for nobody.</param>
    /// <param name="kit">What it carries instead of the usual things, or null.</param>
    public static string Describe(GameContent content, UnitDef unit, FactionDef? owner, Kit? kit = null) => $"Carries: {ThingsOf(content, unit, owner, kit)}";

    /// <summary>The same without the first word, for whoever has said already that this is what they carry. It is never empty.</summary>
    public static string ThingsOf(GameContent content, UnitDef unit, FactionDef? owner, Kit? kit)
    {
        string change = Joined(EffectText.Describe(SquadChange.Sum(content.KitChangesOf(unit, owner, kit))), BlessingText.Describe(content, owner, kit?.Blessing ?? 0));
        string made = kit is null && NameOf(content, unit, owner).Length == 0 ? "plain weapons and armour" : ThingsOf(NameOf(content, unit, owner, kit), unit, kit);
        return $"{made}{(change.Length > 0 ? $" ({change})" : string.Empty)}";
    }

    /// <summary>What somebody carries and how it is made, like "axes and shields, well made +1", without what it changes.</summary>
    /// <param name="names">See <see cref="NameOf(GameContent, UnitDef, FactionDef?, Kit?)"/>. Empty for whoever has no choice.</param>
    public static string ThingsOf(string names, UnitDef unit, Kit? kit)
    {
        // Where the steps differ, each kind is named with its own already.
        string made = HowMade(unit, kit);
        return names.Length > 0 ? names + made : IsEven(unit, kit) ? $"weapons and armour{made}" : made[2..];
    }

    /// <summary>
    /// What is better than usual about somebody's things, for after their name, like ", well made +1, consecrated +2". If some of it is
    /// better made than the rest, it says so of each kind, like ", weapons +2, armour +1". Empty if nothing is.
    /// </summary>
    public static string HowMade(UnitDef unit, Kit? kit)
    {
        int all = kit is not null && GameContent.Uses(unit, GearKind.Weapon) ? kit.StepsOf(GearKind.Weapon) : 0;
        string made = !IsEven(unit, kit) ? StepsOf(unit, kit, GearKinds.All) : all > 0 ? $"{Made(all)} +{all}" : string.Empty;
        return (made.Length > 0 ? $", {made}" : string.Empty) + (kit is { Blessing: > 0 } ? $", {BlessingText.NameOf(kit.Blessing)}" : string.Empty);
    }

    /// <summary>Whether everything that somebody uses is as good as the rest of it.</summary>
    private static bool IsEven(UnitDef unit, Kit? kit) => kit is null || Kit.Kinds.Where(kind => GameContent.Uses(unit, kind)).Select(kit.StepsOf).Distinct().Count() <= 1;

    /// <summary>How much better things of some kinds are than usual, like "weapons +2, armour +1". Without a word about plain ones and about what nobody uses there.</summary>
    public static string StepsOf(UnitDef unit, Kit? kit, GearKinds kinds) =>
        kit is null ? string.Empty
            : Joined([.. Kit.Kinds.Where(kind => kinds.Include(kind) && GameContent.Uses(unit, kind) && kit.StepsOf(kind) > 0).Select(kind => $"{NameOf(kind)} +{kit.StepsOf(kind)}")]);

    /// <summary>What a workshop makes better, in a word that fits bows, crossbows and javelins alike.</summary>
    public static string NameOf(GearKind kind) => kind switch
    {
        GearKind.Weapon => "weapons",
        GearKind.Armour => "armour",
        GearKind.Bow => "aim",
        _ => "shots",
    };

    /// <summary>What a squad with a choice carries, like "spears and shields". Empty for others: one sees what they have, and it never changes.</summary>
    public static string NameOf(GameContent content, UnitDef unit, FactionDef? owner, Kit? kit = null)
    {
        LookDef look = content.LookOf(unit, owner, kit);
        string[] thrown = look.Shot == WeaponShape.None ? [] : [Several(look.Shot)];
        return unit.GripFor(owner, kit) switch
        {
            null => string.Empty,
            Grip.BothHands => EffectText.Listed([.. thrown, $"{SeveralGreat(look.Weapon)} for both hands"]),
            _ => EffectText.Listed([Several(look.Weapon), "shields", .. thrown]),
        };
    }

    /// <summary>What a set holds for whoever has a choice, like "swords and shields" or "great axes".</summary>
    public static string NameOf(Kit set) => (set.Weapon, set.Grip) switch
    {
        (null, _) => "weapons and armour",
        ({ } weapon, Grip.BothHands) => SeveralGreat(weapon),
        ({ } weapon, _) => $"{Several(weapon)} and shields",
    };

    /// <summary>
    /// What it changes for a squad to put on other things than it has, like "axes and shields, +5% damage, +5 armour". It only
    /// names the things if they are others than before.
    /// </summary>
    public static string Compare(GameContent content, UnitDef unit, FactionDef? owner, Kit? before, Kit? after)
    {
        string things = NameOf(content, unit, owner, after);
        return Joined(things == NameOf(content, unit, owner, before) ? string.Empty : things, Changes(content, unit, owner, before, after));
    }

    /// <summary>Only what is better and worse, like "+5% damage, +5 armour". Empty if it changes nothing.</summary>
    public static string Changes(GameContent content, UnitDef unit, FactionDef? owner, Kit? before, Kit? after)
    {
        (SquadChange was, SquadChange then) = (SquadChange.Sum(content.KitChangesOf(unit, owner, before)), SquadChange.Sum(content.KitChangesOf(unit, owner, after)));
        return Joined(
            EffectText.Describe(new SquadChange(
                then.Speed - was.Speed, then.Attack - was.Attack, then.Armour - was.Armour, then.Interval - was.Interval, then.Range - was.Range, then.Blows - was.Blows,
                Shots: then.Shots - was.Shots, Aim: then.Aim - was.Aim, Supply: then.Supply - was.Supply)),
            BlessingText.Describe(content, owner, (after?.Blessing ?? 0) - (before?.Blessing ?? 0)));
    }

    private static string Joined(params string[] parts) => string.Join(", ", parts.Where(part => part.Length > 0));

    /// <summary>How well something is made that is better than usual.</summary>
    public static string Made(int craft) => craft switch
    {
        1 => "well made",
        2 => "finely made",
        _ => "masterly made",
    };

    /// <summary>What the choice of a faction means for its infantry. Empty if a shield changes nothing.</summary>
    /// <param name="isYours">Whether the reader leads it, or somebody else.</param>
    public static string Describe(GameContent content, FactionDef faction, bool isYours)
    {
        string whose = isYours ? "your" : "their";
        return content.Rules.Equipment.Shield is not { } shield ? string.Empty
            : faction.Grip == Grip.Shield ? $"Shields: {whose} infantry {EffectText.Does(shield)}."
            : $"Both hands: without shields {whose} infantry {EffectText.Does(Without(shield))}.";
    }

    /// <summary>
    /// What it means not to have something, for whoever compares: 15% less damage with it is 18% more without it. In whole percent,
    /// because the exact numbers also depend on what else changes a squad.
    /// </summary>
    private static SquadChange Without(SquadChange change)
    {
        int attack = Back(change.Attack);
        return new SquadChange(
            Back(change.Speed), attack, -change.Armour, Back(change.Interval), Back(change.Range), Back(change.Attack + change.Blows) - attack,
            Shots: Back(change.Attack + change.Shots) - attack, Aim: -change.Aim, Supply: Back(change.Supply));

        static int Back(int share) => 100 * Mathf.RoundToInt((1_000_000f / Math.Max(1, 10_000 + share)) - 100);
    }

    public static string Several(WeaponShape weapon) => weapon switch
    {
        WeaponShape.None => "weapons",
        WeaponShape.Staff => "staves",
        WeaponShape.ThrowingAxe => "throwing axes",
        _ => $"{weapon.ToString().ToLowerInvariant()}s",
    };

    private static string SeveralGreat(WeaponShape weapon) => $"{(weapon == WeaponShape.Spear ? "long" : "great")} {Several(weapon)}";
}
