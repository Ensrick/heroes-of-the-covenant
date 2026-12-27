using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says in words what it means that weapons, armour, bows and arrows are enchanted. The same word stands everywhere, so that one learns it once.</summary>
internal static class EnchantText
{
    /// <summary>Like "enchanted +2".</summary>
    public static string NameOf(int steps) => $"enchanted +{steps}";

    /// <summary>
    /// How often the things of a squad are enchanted, like "enchanted +2", or "enchanted weapons +2 and armour +1" if some of them are so more
    /// often than others. Empty if nothing is.
    /// </summary>
    public static string Of(UnitDef unit, Kit? kit)
    {
        (GearKind Kind, int Steps)[] enchanted = [.. GameContent.EnchantmentsOf(unit, kit).Where(number => number.Steps > 0)];
        return enchanted.Length == 0 ? string.Empty
            : enchanted.Length == GameContent.EnchantmentsOf(unit, kit).Count && enchanted.Select(number => number.Steps).Distinct().Count() == 1 ? NameOf(enchanted[0].Steps)
            : $"enchanted {EffectText.Listed([.. enchanted.Select(number => $"{KitText.NameOf(number.Kind)} +{number.Steps}")])}";
    }

    /// <summary>
    /// What it gives to a squad, like "+12% damage of Order, +12% of Life, -30% harm from spells". Whoever shoots can have more in one of the
    /// two than in the other, and then it says which. Empty for nothing.
    /// </summary>
    /// <param name="owner">Whom the squad fights for. Nobody else has a faith.</param>
    /// <param name="before">What it had until then, for whoever only wants to know what is new.</param>
    public static string Describe(GameContent content, FactionDef? owner, UnitDef unit, Kit? kit, Kit? before = null) =>
        Describe(content, owner, GameContent.Uses(unit, GearKind.Bow), content.EnchantmentOf(unit, kit), content.EnchantmentOf(unit, before));

    /// <summary>The same for one step in a sentence, like "do 6% more damage of Order and 6% of Life and suffer 15% less harm from spells".</summary>
    /// <param name="kinds">The things that somebody enchants.</param>
    public static string Does(GameContent content, FactionDef owner, GearKinds kinds)
    {
        MagicChange every = EveryStep(content, kinds);
        string[] damage = every.Blows == every.Shots ? [More(every.Blows, string.Empty)] : [More(every.Blows, " with blows"), More(every.Shots, " with shots")];
        return EffectText.Listed(
        [
            .. damage.Where(part => part.Length > 0).Select((part, number) => number == 0 ? $"do {part}" : part),
            .. every.Resistance > 0 ? [$"suffer {every.Resistance / 100}% less harm from spells"] : Array.Empty<string>(),
        ]);

        string More(int share, string with) => string.Join(" and ", Damage(content, owner, share).Select((of, number) => $"{of.Percent}% {(number == 0 ? "more damage " : string.Empty)}of {of.Element}")) is { Length: > 0 } more
            ? more + with : string.Empty;
    }

    /// <summary>How many steps the Enchanter has with a building, together with everything that has to stand before it.</summary>
    public static int StepsWith(PlayerView campaign, BuildingDef building) =>
        Math.Min(campaign.Content.Rules.Equipment.Best, campaign.Content.NeededFor(building, []).Sum(part => part.Enchants));

    /// <summary>For the explanation of a building of the Enchanter: what it is good for, and what the workshops of the town still keep it from.</summary>
    public static string About(PlayerView campaign, Site town, BuildingDef building)
    {
        int steps = StepsWith(campaign, building);
        string every = Describe(campaign.Content, campaign.State.Players[town.Owner].Faction, isTold: true, EveryStep(campaign.Content, GearKinds.All), new MagicChange());
        return string.Join('\n', [
            $"Enchants what squads here carry, up to +{steps}, each kind as often as its workshop here has steps. Every + is {every}",
            .. LimitsAt(campaign, town, steps, GearKinds.All)]);
    }

    /// <summary>
    /// Why the Enchanter of a place cannot do for every kind what it does for others, like "Armour only up to +1: the Armourer has one step".
    /// One line for all kinds that go equally far. Nothing if every workshop there is as good as the Enchanter, or if there is none yet:
    /// then the way to the Enchanter names the one that comes first.
    /// </summary>
    /// <param name="steps">How many steps the Enchanter has, or would have.</param>
    /// <param name="kinds">Those that somebody asks about.</param>
    public static IEnumerable<string> LimitsAt(PlayerView campaign, Site place, int steps, GearKinds kinds)
    {
        GameContent content = campaign.Content;
        GearKind[] asked = campaign.MadeAt(place) == GearKinds.None ? [] : [.. Kit.Kinds.Where(kind => kinds.Include(kind) && content.Rules.Equipment.Blessing?.Of(kind) is not null)];
        return asked.GroupBy(kind => campaign.CraftAt(place, kind)).Where(same => same.Key < steps).OrderBy(same => same.Key).Select(same =>
        {
            string what = EffectText.Listed([.. same.Select(KitText.NameOf)]);
            string[] makers = [.. same.Select(MakerOf).OfType<string>().Distinct()];
            return same.Key == 0 ? $"Nothing for {what}: there is {(makers.Length == 0 ? "nobody here who makes any" : $"{EffectText.Listed([.. makers.Select(maker => $"no {maker}")])} here")}"
                : $"{char.ToUpperInvariant(what[0])}{what[1..]} only up to +{same.Key}: {EffectText.Listed([.. makers.Select(maker => $"the {maker}")])} {(makers.Length == 1 ? "has" : "have")} "
                    + (same.Key == 1 ? "one step" : $"{same.Key} steps") + (makers.Length == 1 ? string.Empty : " each");
        });

        // Whoever works there already, or else the first building that could.
        string? MakerOf(GearKind kind) => content.Buildings.Values.Where(building => building.Crafts?.Of(kind) > 0).OrderByDescending(building => place.Buildings.Contains(building.Id))
            .ThenBy(building => building.Tier).ThenBy(building => building.Id, StringComparer.Ordinal).Select(building => content.WayTo(building).First(step => step.Crafts?.Of(kind) > 0).Name).FirstOrDefault();
    }

    private static MagicChange EveryStep(GameContent content, GearKinds kinds) => content.Rules.Equipment.Blessing is not { } blessing ? new MagicChange()
        : MagicChange.Sum(Kit.Kinds.Where(kind => kinds.Include(kind)).Select(blessing.Of).OfType<EnchantDef>().Select(enchanted => (enchanted.Change, 1)));

    /// <param name="isTold">Whether shots are of any use to the squad.</param>
    private static string Describe(GameContent content, FactionDef? owner, bool isTold, MagicChange now, MagicChange before)
    {
        (int blows, int shots, int resistance) = (now.Blows - before.Blows, now.Shots - before.Shots, now.Resistance - before.Resistance);
        IEnumerable<string> damage = !isTold || blows == shots ? OfElements(blows, string.Empty) : [.. OfElements(blows, " with blows"), .. OfElements(shots, " with shots")];
        return owner is null ? string.Empty : string.Join(", ", [.. damage, .. resistance > 0 ? [$"-{resistance / 100}% harm from spells"] : Array.Empty<string>()]);

        IEnumerable<string> OfElements(int share, string with)
        {
            (int Percent, string Element)[] each = [.. Damage(content, owner, share)];
            return each.Select((of, number) => $"+{of.Percent}% {(number == 0 ? "damage " : string.Empty)}of {of.Element}{(number == each.Length - 1 ? with : string.Empty)}");
        }
    }

    /// <summary>What a share of the damage is in each element of a faith. One that it has twice counts twice.</summary>
    private static IEnumerable<(int Percent, string Element)> Damage(GameContent content, FactionDef? owner, int share) => owner is null || share <= 0 ? []
        : content.Faiths[owner.Faith].Elements.GroupBy(element => element).Select(element => (element.Count() * share / 100, content.Elements[element.Key].Name));
}
