using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Game;

/// <summary>Says in words what sets the troops of a race apart that one does not see by comparing them with others. In the open set no race has any of it.</summary>
internal static class RaceText
{
    /// <summary>For troops who have no name that tells them apart from others of their race.</summary>
    private const string Some = "some ";

    /// <summary>Like "17 armour, 12 of it by nature".</summary>
    public static string ArmourOf(UnitDef unit) => unit.NaturalArmour == 0 ? $"{unit.Armour} armour"
        : unit.NaturalArmour == unit.Armour ? $"{unit.Armour} armour by nature"
        : $"{unit.Armour} armour, {unit.NaturalArmour} of it by nature";

    /// <summary>What somebody resists whatever their faith is, like "spells of Water and Earth hurt them 15% less, those of Fire 10% less". Empty for nothing.</summary>
    public static string ResistanceOf(GameContent content, IReadOnlyDictionary<string, int>? resistance)
    {
        string[] parts =
        [
            .. (resistance ?? new Dictionary<string, int>()).Where(entry => entry.Value > 0).GroupBy(entry => entry.Value, entry => content.Elements[entry.Key].Name)
                .OrderByDescending(same => same.Key).Select((same, number) =>
                    $"{(number == 0 ? "spells" : "those")}{(same.Count() == content.Elements.Count ? string.Empty : $" of {EffectText.Listed([.. same])}")}{(number == 0 ? " hurt them" : string.Empty)} {Percent(same.Key)} less"),
        ];
        return string.Join(", ", parts);
    }

    /// <summary>The same as a sentence about the troops of a race that a faction has, or several if they differ. Empty for nothing.</summary>
    public static string Resists(GameContent content, RaceDef race, FactionDef faction) =>
        SentencesAbout(content, race, faction, unit => ResistanceOf(content, unit.Resistance), (who, less) => $"{who} troops resist by nature: {less}.");

    /// <summary>What the weapons of somebody do because their people carry their faith in them, like "+4% damage of Air, +4% of Earth". Empty for nothing.</summary>
    /// <param name="owner">Whom they fight for. Nobody else has a faith.</param>
    public static string GiftOf(GameContent content, FactionDef? owner, UnitDef unit) =>
        string.Join(", ", Gift(content, owner, unit.Gift).Select((of, number) => $"+{of.Share} {(number == 0 ? "damage " : string.Empty)}of {of.Element}"));

    /// <summary>The same as a sentence about the troops of a race that a faction has, or several if they differ. Empty for nothing.</summary>
    public static string Strikes(GameContent content, RaceDef race, FactionDef faction) =>
        SentencesAbout(
            content, race, faction,
            unit => string.Join(" and ", Gift(content, faction, unit.Gift).Select((of, number) => $"{of.Share} {(number == 0 ? "more damage " : string.Empty)}of {of.Element}")),
            (who, more) => $"{who} troops do {more} by nature.");

    /// <summary>A sentence for all troops of whom the same words are true, and none where there are no words.</summary>
    private static string SentencesAbout(GameContent content, RaceDef race, FactionDef faction, Func<UnitDef, string> wordsFor, Func<string, string, string> sentence)
    {
        IGrouping<string, UnitDef>[] groups = [.. TroopsOf(content, race, faction).Select(troop => troop.Unit).GroupBy(wordsFor)];
        return string.Join(' ', groups.Where(same => same.Key.Length > 0).Select(same => sentence(Beginning(EffectText.Listed(NamesOf(content, same, groups.Where(other => other != same).SelectMany(other => other)))), same.Key)));

        static string Beginning(string who) => who.StartsWith(Some, StringComparison.Ordinal) ? $"{char.ToUpperInvariant(who[0])}{who[1..]}" : who;
    }

    /// <summary>
    /// What to call some troops of whom something is true that is not true of others. As long as all of a race are among them, that is the
    /// name that the race has. Otherwise it is the one that their forms have, if that tells them apart from the others.
    /// </summary>
    internal static string[] NamesOf(GameContent content, IEnumerable<UnitDef> troops, IEnumerable<UnitDef> others)
    {
        ILookup<string, string> different = others.Where(unit => unit.Race is not null).ToLookup(unit => unit.Race!, AdjectiveOf);
        return
        [
            .. troops.GroupBy(unit => unit.Race!, AdjectiveOf).SelectMany(own =>
                !different.Contains(own.Key) ? [content.Races[own.Key].Adjective]
                    : own.Intersect(different[own.Key]).Any() ? [$"{Some}{content.Races[own.Key].Adjective}"]
                    : own.Distinct()).Distinct(),
        ];

        string AdjectiveOf(UnitDef unit) => TraitsOf(content.Races[unit.Race!], unit, content.Units[unit.Type!])?.Adjective ?? content.Races[unit.Race!].Adjective;
    }

    /// <summary>
    /// How much of their experience the ordinary squads of a faction keep, for the middle of a sentence: "who keep 80% of their
    /// experience, but Stilter troops only 64%". Races that learn more slowly than the best of them are named, and so are forms.
    /// </summary>
    public static string LearningOf(GameContent content, FactionDef faction)
    {
        IGrouping<int, UnitDef>[] shares =
        [
            .. faction.Races.Distinct().SelectMany(race => TroopsOf(content, content.Races[race], faction)).Select(troop => troop.Unit)
                .GroupBy(unit => FixedMath.ApplyBasisPoints(content.Rules.ExperienceByRaces[faction.RaceCount - 1], unit.Learning)).OrderByDescending(same => same.Key),
        ];
        string[] slower =
        [
            .. shares.Skip(1).Select(same => $"{EffectText.Listed(NamesOf(content, same, shares.Where(other => other != same).SelectMany(other => other)))} troops only {Percent(same.Key)}"),
        ];
        return $"who keep {Percent(shares[0].Key)} of their experience{(slower.Length == 0 ? string.Empty : $", but {EffectText.Listed(slower)}")}";
    }

    /// <summary>
    /// The same for the end of the line with the level of a squad, like ", learns 20% less than others". Empty for everybody who learns
    /// like others, and so for lords, champions and creatures.
    /// </summary>
    public static string LearningOf(GameContent content, UnitDef unit) =>
        unit.Learning is < FixedMath.Whole and var share ? $", learns {Percent(FixedMath.Whole - share)} less than others" : string.Empty;

    /// <summary>
    /// Which forms of a race a faction has, like "Stilter troops here include Low Stilter and Tall Stilter (2 in a squad)." The first
    /// of them are those of the cheapest type. Empty for everybody who only has the usual versions, or forms that are called like them.
    /// </summary>
    public static string Forms(GameContent content, RaceDef race, FactionDef faction)
    {
        (UnitDef Unit, UnitDef Type)[] troops = [.. TroopsOf(content, race, faction)];
        IGrouping<string, (UnitDef Unit, UnitDef Type)>[] forms =
        [
            .. troops.Where(troop => troop.Unit.Name != content.Units[race.VersionOf(troop.Type.Id)].Name)
                .GroupBy(troop => TraitsOf(race, troop.Unit, troop.Type)!.Adjective).Where(form => form.Key != race.Adjective),
        ];
        return forms.Length == 0 ? string.Empty
            : $"{race.Adjective} troops here {(forms.Sum(form => form.Count()) == troops.Length ? "are" : "include")} {EffectText.Listed([.. forms.Select(form => $"{form.Key}{Size([.. form])}")])}.";

        // Only where it is another one than usual, or the line would say what everybody knows.
        static string Size((UnitDef Unit, UnitDef Type)[] form)
        {
            (int least, int most) = (form.Min(troop => troop.Unit.Figures), form.Max(troop => troop.Unit.Figures));
            return form.All(troop => troop.Unit.Figures == troop.Type.Figures) ? string.Empty : $" ({(least == most ? $"{least}" : $"{least} to {most}")} in a squad)";
        }
    }

    /// <summary>A sentence for everything else that somebody who leads them should know. None for a race that has nothing of the kind.</summary>
    public static IEnumerable<string> Describe(GameContent content, RaceDef race, FactionDef faction)
    {
        RaceTraits[] traits = [.. TroopsOf(content, race, faction).Select(troop => TraitsOf(race, troop.Unit, troop.Type)).OfType<RaceTraits>()];
        if (traits.Length == 0)
        {
            yield break;
        }

        // Its types can differ, and then the best of them say how much it can be.
        (int least, int most) = (traits.Min(own => own.March) - FixedMath.Whole, traits.Max(own => own.March) - FixedMath.Whole);
        string upTo = least == most ? string.Empty : "up to ";
        string[] marches = [.. most > 0 ? (string[])[$"{upTo}{Percent(most)} farther"] : [], .. least < 0 ? (string[])[$"{upTo}{Percent(least)} less far"] : []];
        if (marches.Length > 0)
        {
            yield return $"{race.Adjective} troops march {string.Join(" or ", marches)} on the map. An army goes only as far as its slowest squad.";
        }

        int armour = traits.Max(own => own.NaturalArmour);
        if (armour > 0)
        {
            yield return $"{race.Adjective} troops have {(traits.All(own => own.NaturalArmour == armour) ? string.Empty : "up to ")}{armour} armour by nature, on top of what they wear.";
        }
    }

    private static IEnumerable<(string Share, string Element)> Gift(GameContent content, FactionDef? owner, GiftDef? gift) => owner is null || gift is not { Attack: > 0 } ? []
        : content.Faiths[owner.Faith].Elements.GroupBy(element => element).Select(element => (Percent(element.Count() * gift.Attack), content.Elements[element.Key].Name));

    /// <summary>Whom a faction has of a race, and the types that they come from. The cheapest come first.</summary>
    private static IEnumerable<(UnitDef Unit, UnitDef Type)> TroopsOf(GameContent content, RaceDef race, FactionDef faction) =>
        content.Units.Values.Where(unit => unit.Conventional && (unit.Race is null || content.Races[unit.Race].Traits is null))
            .OrderBy(type => type.Price).ThenBy(type => type.Id, StringComparer.Ordinal).Select(type => (content.VersionOf(race.Id, type.Id, faction), type));

    private static RaceTraits? TraitsOf(RaceDef race, UnitDef unit, UnitDef type) => race.TraitsFor(type, race.FormsOf(type.Id).FirstOrDefault(form => form.Form == unit.Form));

    private static string Percent(int share) => $"{EffectText.Number(Math.Abs(share) / 100f)}%";
}
