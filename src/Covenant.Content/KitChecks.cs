using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Finds mistakes in what a pack says about weapons, so that nobody ever stands there without one.</summary>
internal static class KitChecks
{
    public static IEnumerable<string> Run(GameContent content) =>
    [
        .. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal).SelectMany(race => race.Weapons is { } weapons ? CheckRace(race.Id, weapons, content) : []),
        .. content.Units.Values.Where(unit => unit.Arms?.Never is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal)
            .SelectMany(unit => CheckFamilies(unit.Id, "arms.never", unit.Arms!.Never!)),
        .. content.Sprites.Keys.Where(key => key.Grip is not null && content.Units.TryGetValue(key.Unit, out UnitDef? unit) && !GameContent.HasChoice(unit)).Select(SpriteFiles.NameOf)
            .Order(StringComparer.Ordinal).Select(name => $"{name}: nobody chooses between a shield and both hands for them, so there cannot be a 'grip'."),
        .. content.Sprites.Keys.Where(key => key.Weapon is { } weapon && (weapon.IsShot() || weapon.IsThrown()) && content.Units.TryGetValue(key.Unit, out UnitDef? unit) && unit.Ranged is null)
            .Select(SpriteFiles.NameOf).Order(StringComparer.Ordinal).Select(name => $"{name}: they neither shoot nor throw anything."),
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

    private static string NameOf(WeaponShape weapon) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(weapon.ToString());
}
