using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// Finds mistakes in which pictures show a mount without its rider. One pack can name what another one brings, so this looks at all of
/// them together.
/// </summary>
internal static class MountChecks
{
    public static IEnumerable<string> Run(GameContent content)
    {
        HashSet<string> named = [.. content.Sprites.Values.Select(sprites => sprites.Riderless?.Mount).OfType<string>()];
        return content.Sprites.OrderBy(entry => SpriteFiles.NameOf(entry.Key), StringComparer.Ordinal).SelectMany(entry => (string[])
        [
            .. entry.Value.FigureOnly ? CheckFigure(entry.Key, named, content) : [],
            .. entry.Value.Riderless is { } riderless ? CheckRiderless(entry.Key, riderless, content) : [],
        ]);
    }

    private static IEnumerable<string> CheckFigure(SpriteKey key, HashSet<string> named, GameContent content)
    {
        string name = SpriteFiles.NameOf(key);
        return
        [
            .. content.Units.ContainsKey(key.Unit) ? (string[])[$"{name}: figureOnly is for somebody who is no unit, and '{key.Unit}' is one."] : [],
            .. !named.Contains(key.Unit) ? (string[])[$"{name}: figureOnly is for a mount, and nobody names this one in 'riderless'."] : [],
            .. key.Grip is not null || key.Weapon is not null || key.Armour is not null ? (string[])[$"{name}: a mount without a rider has no 'grip', no 'weapon' and no 'armour'."] : [],
        ];
    }

    private static IEnumerable<string> CheckRiderless(SpriteKey key, RiderlessDef riderless, GameContent content)
    {
        string name = SpriteFiles.NameOf(key);
        SpriteDef? mount = Find(riderless.Mount);
        SpriteDef? rider = Find(riderless.Rider);
        return
        [
            .. !content.Units.TryGetValue(key.Unit, out UnitDef? unit) || !LookOf(unit).LeavesMount
                ? (string[])[$"{name}: riderless is for riders whose mount can go on alone, and '{key.Unit}' has none."] : [],
            .. mount is null ? [Missing("mount", riderless.Mount)] : (string[])[],
            .. IsRider(riderless.Mount) ? (string[])[$"{name}: riderless.mount is '{riderless.Mount}', who has a rider too."] : [],
            .. rider is null ? [Missing("rider", riderless.Rider)] : (string[])[],
            .. rider is { FigureOnly: true } ? (string[])[$"{name}: riderless.rider is '{riderless.Rider}', a mount that only walks, so nothing shows how it falls."] : [],
            .. IsRider(riderless.Rider) ? (string[])[$"{name}: riderless.rider is '{riderless.Rider}', who falls with a mount too. It has to be somebody on foot."] : [],
        ];

        // Whoever leads somebody of another culture finds the same there, or there is no picture for them.
        SpriteDef? Find(string id) => content.Sprites.GetValueOrDefault(new SpriteKey(id, key.Culture)) ?? content.Sprites.GetValueOrDefault(new SpriteKey(id));

        bool IsRider(string id) => content.Units.TryGetValue(id, out UnitDef? found) && LookOf(found).Mount is not null;

        string Missing(string field, string id) =>
            $"{name}: riderless.{field} is '{id}', and there is no record for it without 'grip', 'weapon' and 'armour'{(key.Culture is { } culture ? $", neither for '{culture}' nor" : string.Empty)} for every culture.";
    }

    private static LookDef LookOf(UnitDef unit) => unit.Look ?? LookDef.Of(unit.Role);
}
