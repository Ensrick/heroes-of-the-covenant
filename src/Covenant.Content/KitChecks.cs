using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content;

/// <summary>Finds mistakes in what a pack says about weapons, so that nobody ever stands there without one.</summary>
internal static class KitChecks
{
    /// <summary>Far more than anybody could tell apart.</summary>
    public const int MostSteps = 10;

    /// <summary>The most sets that one merchant can have to sell. More would not fit into a window.</summary>
    public const int MostWares = 10;

    public static IEnumerable<string> Run(GameContent content) =>
    [
        .. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal).SelectMany(race => race.Weapons is { } weapons ? CheckRace(race.Id, weapons, content) : []),
        .. content.Units.Values.Where(unit => unit.Arms?.Never is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal)
            .SelectMany(unit => CheckFamilies(unit.Id, "arms.never", unit.Arms!.Never!)),
        .. content.Sprites.Keys.Where(key => key.Grip is not null && content.ShownAs(key.Unit) is { } unit && !GameContent.HasChoice(unit)).Select(SpriteFiles.NameOf)
            .Order(StringComparer.Ordinal).Select(name => $"{name}: nobody chooses between a shield and both hands for them, so there cannot be a 'grip'."),
        .. content.Sprites.Keys.Where(key => key.Weapon is { } weapon && (weapon.IsShot() || weapon.IsThrown()) && content.ShownAs(key.Unit) is { Ranged: null })
            .Select(SpriteFiles.NameOf).Order(StringComparer.Ordinal).Select(name => $"{name}: they neither shoot nor throw anything."),
        .. content.Sprites.Where(pair => pair.Value.Motions.Any(motion => motion.Action == SpriteAction.Shot) && content.ShownAs(pair.Key.Unit) is { Ranged: null })
            .Select(pair => SpriteFiles.NameOf(pair.Key)).Order(StringComparer.Ordinal).Select(name => $"{name}: they neither shoot nor throw anything, so there cannot be a 'shot'."),
        .. content.Sprites.Keys.Where(key => key.Armour is not null).SelectMany(key => CheckArmour(key, content)).Order(StringComparer.Ordinal),
    ];

    /// <summary>Pictures for better armour that nobody could ever wear.</summary>
    private static IEnumerable<string> CheckArmour(SpriteKey key, GameContent content)
    {
        (string name, int best) = (SpriteFiles.NameOf(key), content.Rules.Equipment.Best);
        return
        [
            .. content.ShownAs(key.Unit) is { } unit && !GameContent.Uses(unit, GearKind.Armour)
                ? (string[])[$"{name}: they never take better armour, because their unit has no 'arms', so there cannot be an 'armour'."] : [],
            .. key.Armour < 1 ? (string[])[$"{name}: 'armour' begins at 1. Leave it out for those with plain armour."] : [],
            .. key.Armour > Math.Max(0, best) ? (string[])[$"{name}: nobody ever has armour as good as that, because equipment.best in rules.json is {best}."] : [],
        ];
    }

    /// <summary>Better weapons and armour, and where they lie.</summary>
    public static IEnumerable<string> CheckCraft(EquipmentRules rules)
    {
        IReadOnlyList<SetDef> all = rules.Sets ?? [];
        return
        [
            .. ContentChecks.InRange("rules", "equipment.best", rules.Best, 0, MostSteps),
            .. rules.Blessing is { } blessing ? CheckBlessing(blessing) : [],
            .. rules.Best > 0 && (rules.Steps is null || rules.Steps == new GearSteps()) ? (string[])["rules: equipment.best needs 'steps' that say what is better."] : [],
            .. all.SelectMany(sets => ContentChecks.InRange("rules", "equipment.sets.tier", sets.Tier, 1, PlaceDef.HighestTier)),
            .. all.SelectMany(sets => ContentChecks.InRange("rules", "equipment.sets.odds", sets.Odds, 0, FixedMath.Whole)),
            .. all.SelectMany(sets => ContentChecks.InRange("rules", "equipment.sets.least", sets.Least, 1, sets.Most)),
            .. all.SelectMany(sets => ContentChecks.InRange("rules", "equipment.sets.most", sets.Most, sets.Least, rules.Best)),
            .. all.GroupBy(sets => sets.Tier).Where(same => same.Count() > 1).Select(same => $"rules: the sets of tier {same.Key} are listed twice."),
        ];
    }

    private static IEnumerable<string> CheckBlessing(BlessingDef blessing) =>
    [
        .. Kit.Kinds.SelectMany(kind => blessing.Of(kind) is { } enchanted ? CheckEnchanted($"equipment.blessing.{NameOf(kind)}", enchanted) : []),
        .. Kit.Kinds.All(kind => blessing.Of(kind) is null) ? (string[])["rules: equipment.blessing says what enchanted things change, and it is empty."] : [],
        .. ContentChecks.InRange("rules", "equipment.blessing.odds", blessing.Odds, 0, FixedMath.Whole),
    ];

    private static IEnumerable<string> CheckEnchanted(string name, EnchantDef enchanted) =>
    [
        .. ContentChecks.InRange("rules", $"{name}.change.blows", enchanted.Change.Blows, 0, FixedMath.Whole),
        .. ContentChecks.InRange("rules", $"{name}.change.shots", enchanted.Change.Shots, 0, FixedMath.Whole),
        .. ContentChecks.InRange("rules", $"{name}.change.resistance", enchanted.Change.Resistance, 0, FixedMath.Whole),
        .. enchanted.Change == new MagicChange() ? (string[])[$"rules: {name}.change says what changes, and it is empty."] : [],
        .. ContentChecks.InRange("rules", $"{name}.price", enchanted.Price, 1, FixedMath.Whole),
    ];

    private static IEnumerable<string> CheckRace(string race, RaceWeapons weapons, GameContent content)
    {
        WeaponShape[] all = [.. weapons.Blows.SelectMany(family => family)];
        return
        [
            .. weapons.Blows.Count == 0 || weapons.Blows.Any(family => family.Count == 0) ? (string[])[$"{race}: weapons.blows needs a family, and every family a weapon."] : [],
            .. CheckFamilies(race, "weapons.blows", all),
            .. all.GroupBy(weapon => weapon).Where(same => same.Count() > 1).Select(same => $"{race}: weapons.blows names '{NameOf(same.Key)}' twice."),
            .. weapons.Shot.IsShot() ? (string[])[] : [$"{race}: weapons.shot must be a bow or a crossbow."],
            .. weapons.Throw.IsThrown() ? (string[])[] : [$"{race}: weapons.throw must be a javelin or a throwing axe."],
            .. content.Units.Values.Where(unit => unit is { Conventional: true, Arms.Hands: true } && unit.Race == race && all.Length > 0 && all.All(weapon => unit.Arms!.Never?.Contains(weapon) == true))
                .OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(unit => $"{race}: weapons.blows has nothing that {unit.Id} may use."),
        ];
    }

    private static IEnumerable<string> CheckFamilies(string id, string part, IEnumerable<WeaponShape> weapons) =>
        weapons.Where(weapon => !weapon.HasFamily()).Distinct().Select(weapon => $"{id}: {part} can only name swords, spears, axes, maces and hammers, not '{NameOf(weapon)}'.");

    /// <summary>What a file calls a kind of things.</summary>
    public static string NameOf(GearKind kind) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(kind.ToString());

    private static string NameOf(WeaponShape weapon) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(weapon.ToString());
}
