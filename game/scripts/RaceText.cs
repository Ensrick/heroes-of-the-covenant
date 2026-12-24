using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Game;

/// <summary>Says in words what sets the troops of a race apart that one does not see by comparing them with others. In the open set no race has any of it.</summary>
internal static class RaceText
{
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

    /// <summary>The same as a sentence about the troops of a race. Empty for nothing.</summary>
    public static string Resists(GameContent content, RaceDef race) =>
        ResistanceOf(content, race.Resistance) is { Length: > 0 } less ? $"{race.Adjective} troops resist by nature: {less}." : string.Empty;

    /// <summary>A sentence for everything else that somebody who leads them should know. None for a race that has nothing of the kind.</summary>
    public static IEnumerable<string> Describe(GameContent content, RaceDef race)
    {
        RaceTraits[] traits =
        [
            .. content.Units.Values.Where(unit => unit.Conventional && (unit.Race is null || content.Races[unit.Race].Traits is null)).Select(race.TraitsFor).OfType<RaceTraits>(),
        ];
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

    private static string Percent(int share) => $"{EffectText.Number(Math.Abs(share) / 100f)}%";
}
