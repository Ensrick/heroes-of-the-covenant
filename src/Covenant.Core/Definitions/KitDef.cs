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
    /// <summary>What somebody of this race takes who finds this weapon: the same if they can use it, and otherwise what their people have instead.</summary>
    /// <param name="arms">What their type can do with weapons.</param>
    public WeaponShape Nearest(WeaponShape weapon, ArmsDef arms) =>
        Blows.SelectMany(family => family).Where(own => arms.Never?.Contains(own) != true).OrderBy(own => own != weapon).FirstOrDefault(weapon);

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

/// <summary>
/// Weapons and armour for a whole squad that are better made than usual, as somebody finds them or as a squad carries them. A
/// squad without a kit of its own has plain things, those that its race, its faction and its culture give to everybody.
/// </summary>
/// <param name="Craft">
/// How well the weapons for fighting hand to hand are made: the number of steps above plain things. The same goes for every other
/// kind of which nothing else is said, so most kits need only this number. <see cref="StepsOf"/> says it for all of them.
/// </param>
/// <param name="Weapon">What they fight with hand to hand. Null if that is what they always have.</param>
/// <param name="Grip">Whether there are shields. Null for those who have no choice.</param>
/// <param name="Blessing">How often they are consecrated, whoever has made them. The elements are those of the faith of whoever carries them.</param>
/// <param name="Armour">How well the armour is made, if that is not as well as the weapons.</param>
/// <param name="Bow">The same for what they shoot or throw with.</param>
/// <param name="Arrows">The same for what they shoot or throw.</param>
public sealed record Kit(
    int Craft, WeaponShape? Weapon = null, Grip? Grip = null, int Blessing = 0, int? Armour = null, int? Bow = null, int? Arrows = null)
{
    /// <summary>All kinds of things, always in the same order.</summary>
    public static IReadOnlyList<GearKind> Kinds { get; } = Enum.GetValues<GearKind>();

    /// <summary>How well things of one kind are made: the number of steps above plain ones.</summary>
    public int StepsOf(GearKind kind) => kind switch
    {
        GearKind.Weapon => Craft,
        GearKind.Armour => Armour ?? Craft,
        GearKind.Bow => Bow ?? Craft,
        _ => Arrows ?? Craft,
    };

    /// <summary>
    /// The same kit with things of one kind that are made as well as this. Nobody else may change <see cref="Craft"/>, because every
    /// kind of which nothing is said would change with it.
    /// </summary>
    public Kit With(GearKind kind, int steps)
    {
        return this with { Craft = After(GearKind.Weapon), Armour = Own(GearKind.Armour), Bow = Own(GearKind.Bow), Arrows = Own(GearKind.Arrows) };

        int After(GearKind other) => other == kind ? steps : StepsOf(other);

        // A number that says nothing new is left out, so that kits that are the same look the same.
        int? Own(GearKind other) => After(other) == After(GearKind.Weapon) ? null : After(other);
    }

    /// <summary>The same kit with the better things of both, kind by kind. What the weapons are does not change.</summary>
    public Kit AtLeast(Kit other) => Kinds.Aggregate(this, (kit, kind) => kit.With(kind, Math.Max(kit.StepsOf(kind), other.StepsOf(kind))));
}

/// <summary>What the things that squads carry change in battle.</summary>
/// <param name="Shield">What a shield changes about those who could fight with both hands instead. Null if it changes nothing.</param>
/// <param name="Steps">What every step of better made things changes, kind by kind. Null if there are none.</param>
/// <param name="Best">The most steps that there are, of craft and of consecration.</param>
/// <param name="Sets">What the creatures of lairs guard, for every tier of danger where they guard any. Null for nowhere.</param>
/// <param name="StepPrice">What smiths ask for one step, as a share of the price of the squad at its level, in basis points.</param>
/// <param name="Blessing">What a temple does for weapons and armour. Null if nothing can be consecrated.</param>
public sealed record EquipmentRules(
    SquadChange? Shield = null, GearSteps? Steps = null, int Best = 0, IReadOnlyList<SetDef>? Sets = null, int StepPrice = 1000, BlessingDef? Blessing = null)
{
    /// <summary>
    /// What one step of all kinds changes together, or null if there are none. Its name is not a word that the rules knew before
    /// there were kinds. Otherwise a pack that still uses that word would be read without an error, and lose its better things.
    /// </summary>
    public SquadChange? EveryStep => Steps is null ? null : SquadChange.Sum(Kit.Kinds.Select(kind => Steps.Of(kind)?.Change).OfType<SquadChange>());
}

/// <summary>What every step of consecration changes about the weapons and the armour of a squad, and what it costs.</summary>
/// <param name="Attack">
/// Damage of each of the two elements of a faith that blows, shots and throws do on top of their own, as a share of it in basis
/// points. An element that the faith has twice counts twice. Armour helps against it, and so does resistance.
/// </param>
/// <param name="Resistance">Of what is harmful about any spell the armour spares its squad so much more, in basis points.</param>
/// <param name="Worth">What it adds to the strength of a squad, as a share of its worth in basis points. The balance report measures it.</param>
/// <param name="Price">What a temple asks, as a share of the price of the squad at its level, in basis points.</param>
/// <param name="Odds">Chance that a set out of a lair or of a merchant is consecrated, as many steps as it is well made, in basis points.</param>
public sealed record BlessingDef(int Attack, int Resistance, int Worth, int Price, int Odds = 0);

/// <summary>Whether the lairs of one tier of danger hold weapons and armour for a whole squad, and how good they are.</summary>
/// <param name="Tier">See <see cref="PlaceDef.Tier"/>.</param>
/// <param name="Odds">Chance that there is a set, in basis points. There is none where an artifact lies or where somebody is held captive.</param>
/// <param name="Least">The fewest steps that it is better than plain things.</param>
/// <param name="Most">The most.</param>
public sealed record SetDef(int Tier, int Odds, int Least, int Most);
