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
/// <param name="Blessing">
/// How often the weapons are enchanted, whoever has made them. Like <paramref name="Craft"/> it goes for every kind of which nothing else
/// is said, see <see cref="EnchantmentOf"/>. The elements are those of the faith of whoever carries them.
/// </param>
/// <param name="Armour">How well the armour is made, if that is not as well as the weapons.</param>
/// <param name="Bow">The same for what they shoot or throw with.</param>
/// <param name="Arrows">The same for what they shoot or throw.</param>
/// <param name="EnchantedArmour">How often the armour is enchanted, if that is not as often as the weapons.</param>
/// <param name="EnchantedBow">The same for what they shoot or throw with.</param>
/// <param name="EnchantedArrows">The same for what they shoot or throw.</param>
public sealed record Kit(
    int Craft, WeaponShape? Weapon = null, Grip? Grip = null, int Blessing = 0, int? Armour = null, int? Bow = null, int? Arrows = null,
    int? EnchantedArmour = null, int? EnchantedBow = null, int? EnchantedArrows = null)
{
    /// <summary>All kinds of things, always in the same order.</summary>
    public static IReadOnlyList<GearKind> Kinds { get; } = Enum.GetValues<GearKind>();

    /// <summary>How well everything is made.</summary>
    public GearLevels Workmanship => new(Craft, Armour, Bow, Arrows);

    /// <summary>How often everything is enchanted. It has nothing to do with how well it is made.</summary>
    public GearLevels Enchantment => new(Blessing, EnchantedArmour, EnchantedBow, EnchantedArrows);

    /// <summary>How well things of one kind are made: the number of steps above plain ones.</summary>
    public int StepsOf(GearKind kind) => Workmanship.Of(kind);

    /// <summary>How often things of one kind are enchanted.</summary>
    public int EnchantmentOf(GearKind kind) => Enchantment.Of(kind);

    /// <summary>The same things, made as well as this.</summary>
    public Kit Made(GearLevels levels) => this with { Craft = levels.Weapon, Armour = levels.Armour, Bow = levels.Bow, Arrows = levels.Arrows };

    /// <summary>The same things, enchanted as often as this.</summary>
    public Kit Enchanted(GearLevels levels) =>
        this with { Blessing = levels.Weapon, EnchantedArmour = levels.Armour, EnchantedBow = levels.Bow, EnchantedArrows = levels.Arrows };

    /// <summary>The same kit with things of one kind that are made as well as this.</summary>
    public Kit With(GearKind kind, int steps) => Made(Workmanship.With(kind, steps));

    /// <summary>The same kit with things of one kind that are enchanted as often as this.</summary>
    public Kit WithEnchanted(GearKind kind, int steps) => Enchanted(Enchantment.With(kind, steps));

    /// <summary>The same kit with the better things of both, kind by kind, for workmanship and for enchantment. What the weapons are does not change.</summary>
    public Kit AtLeast(Kit other) => Made(Workmanship.AtLeast(other.Workmanship)).Enchanted(Enchantment.AtLeast(other.Enchantment));
}

/// <summary>What the things that squads carry change in battle.</summary>
/// <param name="Shield">What a shield changes about those who could fight with both hands instead. Null if it changes nothing.</param>
/// <param name="Steps">What every step of better made things changes, kind by kind. Null if there are none.</param>
/// <param name="Best">The most steps that there are, of workmanship and of enchantment.</param>
/// <param name="Sets">What the creatures of lairs guard, for every tier of danger where they guard any. Null for nowhere.</param>
/// <param name="Blessing">What enchanted things change. Null if nothing can be enchanted.</param>
public sealed record EquipmentRules(
    SquadChange? Shield = null, GearSteps? Steps = null, int Best = 0, IReadOnlyList<SetDef>? Sets = null, BlessingDef? Blessing = null)
{
    /// <summary>
    /// What one step of all kinds changes together, or null if there are none. Its name is not a word that the rules knew before
    /// there were kinds. Otherwise a pack that still uses that word would be read without an error, and lose its better things.
    /// </summary>
    public SquadChange? EveryStep => Steps is null ? null : SquadChange.Sum(Kit.Kinds.Select(kind => Steps.Of(kind)?.Change).OfType<SquadChange>());
}

/// <summary>What every step of enchantment changes, for each kind of things.</summary>
/// <param name="Weapon">Null if enchanted ones change nothing, and then nobody enchants them. The same goes for all others.</param>
/// <param name="Odds">Chance that a set out of a lair or of a merchant is enchanted, as many steps as it is well made, in basis points.</param>
public sealed record BlessingDef(EnchantDef? Weapon = null, EnchantDef? Armour = null, EnchantDef? Bow = null, EnchantDef? Arrows = null, int Odds = 0)
{
    public EnchantDef? Of(GearKind kind) => kind switch
    {
        GearKind.Weapon => Weapon,
        GearKind.Armour => Armour,
        GearKind.Bow => Bow,
        _ => Arrows,
    };
}

/// <summary>What one step of enchantment changes about one kind of things, and what it costs.</summary>
/// <param name="Price">What a squad pays for it, as a share of its worth in basis points, as for better made things.</param>
public sealed record EnchantDef(MagicChange Change, int Price);

/// <summary>What enchanted things change in battle. The elements are the two of a faith, and one that it has twice counts twice.</summary>
/// <param name="Blows">
/// Damage of each of the two elements that blows do on top of their own, as a share of it in basis points. Armour helps against it, and so
/// does resistance.
/// </param>
/// <param name="Shots">The same for shots and throws.</param>
/// <param name="Resistance">Of what is harmful about any spell the squad is spared so much more, in basis points.</param>
public sealed record MagicChange(int Blows = 0, int Shots = 0, int Resistance = 0)
{
    /// <summary>What several steps of several things change together.</summary>
    public static MagicChange Sum(IEnumerable<(MagicChange Change, int Steps)> parts) => parts.Aggregate(new MagicChange(), (sum, part) => new MagicChange(
        sum.Blows + (part.Steps * part.Change.Blows), sum.Shots + (part.Steps * part.Change.Shots), sum.Resistance + (part.Steps * part.Change.Resistance)));
}

/// <summary>What a squad does of each element on top of its own damage, as a share of it in basis points, element by element.</summary>
/// <param name="Blows">With its blows, and with spears against a charge.</param>
/// <param name="Shots">With what it shoots or throws.</param>
public sealed record StrikingMagic(IReadOnlyDictionary<string, int> Blows, IReadOnlyDictionary<string, int> Shots);

/// <summary>Whether the lairs of one tier of danger hold weapons and armour for a whole squad, and how good they are.</summary>
/// <param name="Tier">See <see cref="PlaceDef.Tier"/>.</param>
/// <param name="Odds">Chance that there is a set, in basis points. There is none where an artifact lies or where somebody is held captive.</param>
/// <param name="Least">The fewest steps that it is better than plain things.</param>
/// <param name="Most">The most.</param>
public sealed record SetDef(int Tier, int Odds, int Least, int Most);
