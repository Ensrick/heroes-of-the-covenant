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

    /// <summary>The same as a sentence about the troops of a race that a faction has, or several if they differ. Empty for nothing.</summary>
    public static string Resists(GameContent content, RaceDef race, FactionDef faction) =>
        SentencesAbout(content, race, faction, unit => ResistanceOf(content, unit.Resistance), (who, less) => $"{who} resist by nature: {less}.");

    /// <summary>What the weapons of somebody do because their people carry their faith in them, like "+4% damage of Air, +4% of Earth". Empty for nothing.</summary>
    /// <param name="owner">Whom they fight for. Nobody else has a faith.</param>
    public static string GiftOf(GameContent content, FactionDef? owner, UnitDef unit) =>
        string.Join(", ", Gift(content, owner, unit.Gift).Select((of, number) => $"+{of.Share} {(number == 0 ? "damage " : string.Empty)}of {of.Element}"));

    /// <summary>The same as a sentence about the troops of a race that a faction has, or several if they differ. Empty for nothing.</summary>
    public static string Strikes(GameContent content, RaceDef race, FactionDef faction) =>
        SentencesAbout(
            content, race, faction,
            unit => string.Join(" and ", Gift(content, faction, unit.Gift).Select((of, number) => $"{of.Share} {(number == 0 ? "more damage " : string.Empty)}of {of.Element}")),
            (who, more) => $"{who} do {more} by nature.");

    /// <summary>
    /// How much of their experience the ordinary squads of a faction keep, for the middle of a sentence: "who keep 80% of their
    /// experience, but Stilter troops only 64%". Whoever learns more slowly than the best of them is named.
    /// </summary>
    public static string LearningOf(GameContent content, FactionDef faction)
    {
        Troop[] all = TroopsOf(content, faction);
        IGrouping<int, Troop>[] shares =
        [
            .. all.GroupBy(troop => FixedMath.ApplyBasisPoints(content.Rules.ExperienceByRaces[faction.RaceCount - 1], troop.Unit.Learning)).OrderByDescending(same => same.Key),
        ];
        string[] slower = [.. shares.Skip(1).Select(same => $"{NameOf([.. same], all)} only {Percent(same.Key)}")];
        return $"who keep {Percent(shares[0].Key)} of their experience{(slower.Length == 0 ? string.Empty : $", but {EffectText.Listed(slower)}")}";
    }

    /// <summary>
    /// The same for the end of the line with the level of a squad, like ", learns 20% less than others". Empty for everybody who learns
    /// like others, and so for lords, champions and creatures.
    /// </summary>
    public static string LearningOf(GameContent content, UnitDef unit) =>
        unit.Learning is < FixedMath.Whole and var share ? $", learns {Percent(FixedMath.Whole - share)} less than others" : string.Empty;

    /// <summary>
    /// Which troops of a race come in which form to a faction, like "Low Stilter: light infantry and archers. Tall Stilter (2 in a squad):
    /// heavy infantry. All others are plain Stilter troops." Whoever has the most of the nine types stands last, and nobody has to read
    /// theirs. Empty for everybody who only has the usual versions, or forms that are called like them.
    /// </summary>
    public static string Forms(GameContent content, RaceDef race, FactionDef faction)
    {
        Troop[] troops = TroopsOf(content, race, faction);
        if (!Array.Exists(troops, troop => troop.Name != race.Adjective && troop.Unit.Name != content.Units[race.VersionOf(troop.Type.Id)].Name))
        {
            return string.Empty;
        }

        // Those of the cheapest type come first. A pack gives an adjective for them and no word for many of them, so no sentence needs one.
        IGrouping<string, Troop>[] forms = [.. troops.GroupBy(troop => troop.Name)];
        IGrouping<string, Troop> most = forms.Reverse().MaxBy(form => (form.Count(), form.Key == race.Adjective))!;
        IGrouping<string, Troop>[] others = [.. forms.Where(form => form != most)];
        bool areMostUsual = most.Key == race.Adjective;
        return others.Length == 0 ? $"All {race.Adjective} troops here are {most.Key} troops{Size(most)}."
            : others is [{ } single] && single.Key == race.Adjective ? $"{most.Key}{Size(most)}: all {race.Adjective} troops except {TypesOf(single, troops)}."
            : string.Join(' ',
            [
                .. others.Select(form => form.Key == race.Adjective ? $"Plain {form.Key}: {TypesOf(form, troops)}." : $"{form.Key}{Size(form)}: {TypesOf(form, troops)}."),
                areMostUsual ? $"All others are plain {race.Adjective} troops." : $"{most.Key}{Size(most)}: all other {race.Adjective} troops.",
            ]);

        // Only where it is another one than usual, or the line would say what everybody knows.
        static string Size(IEnumerable<Troop> form)
        {
            (int least, int most) = (form.Min(troop => troop.Unit.Figures), form.Max(troop => troop.Unit.Figures));
            return form.All(troop => troop.Unit.Figures == troop.Type.Figures) ? string.Empty : $" ({(least == most ? $"{least}" : $"{least} to {most}")} in a squad)";
        }
    }

    /// <summary>A sentence for everything else that somebody who leads a faction should know about its troops. None if there is nothing of the kind.</summary>
    public static IEnumerable<string> Describe(GameContent content, FactionDef faction)
    {
        Troop[] all = TroopsOf(content, faction);
        (string Who, string HowMuch)[] marches =
        [
            .. Amounts(troop => MarchOf(troop) - FixedMath.Whole, Percent).Select(some => (some.Who, $"{some.HowMuch} farther")),
            .. Amounts(troop => FixedMath.Whole - MarchOf(troop), Percent).Select(some => (some.Who, $"{some.HowMuch} less far")),
        ];
        if (marches.Length > 0)
        {
            yield return $"{Told(marches, "march", " on the map")}. An army goes only as far as its slowest squad.";
        }

        (string Who, string HowMuch)[] speeds =
        [
            .. Amounts(troop => SpeedOf(troop) - FixedMath.Whole, Percent).Select(some => (some.Who, $"{some.HowMuch} faster")),
            .. Amounts(troop => FixedMath.Whole - SpeedOf(troop), Percent).Select(some => (some.Who, $"{some.HowMuch} more slowly")),
        ];
        if (speeds.Length > 0)
        {
            yield return $"{Told(speeds, "move", " in battle")}.";
        }

        (string Who, string HowMuch)[] armours = [.. Amounts(troop => troop.Unit.NaturalArmour, points => $"{points}")];
        if (armours.Length > 0)
        {
            yield return $"{Told(armours, "have", " armour by nature")}, on top of what they wear.";
        }

        // Everybody who has more than nothing of it. If those with one name have different amounts, these are the least and the most.
        IEnumerable<(string Who, string HowMuch)> Amounts(Func<Troop, int> amountOf, Func<int, string> inWords) =>
            all.Where(troop => amountOf(troop) > 0).GroupBy(troop => (troop.Race.Id, troop.Name))
                .GroupBy(own => string.Join(" to ", ((int[])[own.Min(amountOf), own.Max(amountOf)]).Distinct().Select(inWords)))
                .Select(same => (NameOf([.. same.SelectMany(own => own)], all), same.Key));

        // Like "Low Stilter troops march 20% farther on the map and Reed troops 10% less far".
        static string Told((string Who, string HowMuch)[] some, string verb, string what) =>
            Beginning(EffectText.Listed([.. some.Select((one, number) => number == 0 ? $"{one.Who} {verb} {one.HowMuch}{what}" : $"{one.Who} {one.HowMuch}")]));

        static int MarchOf(Troop troop) => TraitsOf(troop.Race, troop.Unit, troop.Type)?.March ?? FixedMath.Whole;

        static int SpeedOf(Troop troop) => TraitsOf(troop.Race, troop.Unit, troop.Type)?.Speed ?? FixedMath.Whole;
    }

    /// <summary>
    /// What to call some squads of whom something is true that is not true of others, if nobody knows more about their races than these
    /// squads. As long as all of a race are among them, that is the name that the race has. Otherwise it is the one that their forms have,
    /// if that tells them apart from the others.
    /// </summary>
    internal static string[] NamesOf(GameContent content, IEnumerable<UnitDef> troops, IEnumerable<UnitDef> others)
    {
        ILookup<string, string> different = others.Where(unit => unit.Race is not null).ToLookup(unit => unit.Race!, AdjectiveOf);
        return
        [
            .. troops.GroupBy(unit => unit.Race!, AdjectiveOf).SelectMany(own =>
                !different.Contains(own.Key) ? [content.Races[own.Key].Adjective]
                    : own.Intersect(different[own.Key]).Any() ? [$"some {content.Races[own.Key].Adjective}"]
                    : own.Distinct().Select(name => PlainIfUsual(name, content.Races[own.Key]))).Distinct(),
        ];

        string AdjectiveOf(UnitDef unit) => RaceText.AdjectiveOf(content.Races[unit.Race!], unit, content.Units[unit.Type!]);
    }

    /// <summary>A sentence for all troops of whom the same words are true, and none where there are no words.</summary>
    private static string SentencesAbout(GameContent content, RaceDef race, FactionDef faction, Func<UnitDef, string> wordsFor, Func<string, string, string> sentence)
    {
        Troop[] all = TroopsOf(content, race, faction);
        return string.Join(' ', all.GroupBy(troop => wordsFor(troop.Unit)).Where(same => same.Key.Length > 0).Select(same => sentence(Beginning(NameOf([.. same], all)), same.Key)));
    }

    /// <summary>
    /// What to call some troops in a sentence. A race has its own name as long as all of it are among them, like "Stilter troops". Otherwise
    /// its forms are named, "Low Stilter troops", and whoever has none are its plain troops. If those are few, or if it is not true of all
    /// who are called like that, one reads of which types it is: "Stilter riders".
    /// </summary>
    /// <param name="some">Nobody twice.</param>
    /// <param name="all">Every version of all nine types of these races.</param>
    private static string NameOf(Troop[] some, Troop[] all)
    {
        List<string> whole = [];
        List<string> parts = [];
        List<string> most = [];
        foreach (IGrouping<RaceDef, Troop> own in some.GroupBy(troop => troop.Race))
        {
            Troop[] people = [.. all.Where(troop => troop.Race == own.Key)];
            if (own.Count() == people.Length)
            {
                whole.Add(own.Key.Adjective);
                continue;
            }

            foreach (IGrouping<string, Troop> form in own.GroupBy(troop => troop.Name))
            {
                Troop[] called = [.. people.Where(troop => troop.Name == form.Key)];
                string name = called.Length == people.Length ? form.Key : PlainIfUsual(form.Key, own.Key);
                Troop[] others = [.. called.Except(form)];
                if (others.Length >= form.Count() || (name != form.Key && 2 * called.Length < people.Length))
                {
                    parts.Add($"{form.Key} {TypesOf(form, people)}");
                }
                else if (others.Length > 0)
                {
                    most.Add($"all {name} troops except {TypesOf(others, people)}");
                }
                else
                {
                    whole.Add(name);
                }
            }
        }

        // Whoever stands behind the word "except" would seem to belong to those who are left out, so these come last.
        return EffectText.Listed([.. whole.Count > 0 ? [$"{EffectText.Listed([.. whole])} troops"] : Array.Empty<string>(), .. parts, .. most]);
    }

    /// <summary>Some of the nine types in few words, like "light infantry and archers", or "riders" if it is all of them who ride.</summary>
    /// <param name="people">All troops of the race.</param>
    private static string TypesOf(IEnumerable<Troop> some, IReadOnlyCollection<Troop> people) => EffectText.Listed(
    [
        .. some.GroupBy(troop => troop.Type.Role).OrderBy(same => same.Key).SelectMany(same =>
            same.Count() > 1 && same.Count() == people.Count(troop => troop.Type.Role == same.Key) ? [RoleOf(same.Key)] : same.Select(troop => ManyOf(troop.Type.Name))),
    ]);

    /// <summary>There are mounted archers, too, and the type that is only called archers.</summary>
    private static string RoleOf(UnitRole role) => role == UnitRole.Missile ? $"{EffectText.Name(role)} on foot" : EffectText.Name(role);

    /// <summary>The name of a type for all of its squads. Infantry and cavalry are many already.</summary>
    private static string ManyOf(string type) => $"{type.ToLowerInvariant()}{(type.EndsWith("ry", StringComparison.Ordinal) ? string.Empty : "s")}";

    private static string PlainIfUsual(string name, RaceDef race) => name == race.Adjective ? $"plain {name}" : name;

    private static string Beginning(string sentence) => $"{char.ToUpperInvariant(sentence[0])}{sentence[1..]}";

    private static IEnumerable<(string Share, string Element)> Gift(GameContent content, FactionDef? owner, GiftDef? gift) => owner is null || gift is not { Attack: > 0 } ? []
        : content.Faiths[owner.Faith].Elements.GroupBy(element => element).Select(element => (Percent(element.Count() * gift.Attack), content.Elements[element.Key].Name));

    /// <summary>
    /// Whom a faction has of a race. The cheapest come first. Elite squads come on top of these nine, and everybody reads about them on their
    /// own cards: a sentence about all infantry means whoever fills an army.
    /// </summary>
    private static Troop[] TroopsOf(GameContent content, RaceDef race, FactionDef faction) =>
    [
        .. content.Units.Values.Where(unit => unit is { Conventional: true, Elite: false } && (unit.Race is null || content.Races[unit.Race].Traits is null))
            .OrderBy(type => type.Price).ThenBy(type => type.Id, StringComparer.Ordinal).Select(type => new Troop(race, content.VersionOf(race.Id, type.Id, faction), type)),
    ];

    /// <summary>The same for all of its races.</summary>
    private static Troop[] TroopsOf(GameContent content, FactionDef faction) => [.. faction.Races.Distinct().SelectMany(race => TroopsOf(content, content.Races[race], faction))];

    private static RaceTraits? TraitsOf(RaceDef race, UnitDef unit, UnitDef type) => race.TraitsFor(type, race.FormsOf(type.Id).FirstOrDefault(form => form.Form == unit.Form));

    private static string AdjectiveOf(RaceDef race, UnitDef unit, UnitDef type) => TraitsOf(race, unit, type)?.Adjective ?? race.Adjective;

    private static string Percent(int share) => $"{EffectText.Number(Math.Abs(share) / 100f)}%";

    /// <summary>One of the nine types of a race as a faction has it.</summary>
    private sealed class Troop(RaceDef race, UnitDef unit, UnitDef type)
    {
        public RaceDef Race { get; } = race;

        public UnitDef Unit { get; } = unit;

        /// <summary>What it is a version of.</summary>
        public UnitDef Type { get; } = type;

        /// <summary>The adjective that begins the name of the unit: that of its form, or that of the race.</summary>
        public string Name { get; } = AdjectiveOf(race, unit, type);
    }
}
