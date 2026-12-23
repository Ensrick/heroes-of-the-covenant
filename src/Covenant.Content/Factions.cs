using System.Globalization;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content;

/// <summary>Puts together factions that nobody has made beforehand, and all those who take part in a game.</summary>
public static class Factions
{
    /// <summary>The colour of whatever belongs to nobody. No faction should look like that.</summary>
    public const string ColorOfNobody = "696969";

    /// <summary>Two colours that differ by less than this, from 0 to 255 in each of their three parts, are hard to tell apart.</summary>
    private const int LeastDistance = 90;

    /// <summary>How often to try before the wishes for a game count as impossible.</summary>
    private const int MostAttempts = 20;

    /// <summary>For whoever has a colour that is too much like that of somebody else. They are enough for eight players.</summary>
    private static readonly string[] Banners =
    [
        "d42a2a", "2456d6", "18b8a6", "8230c4", "f2e23a", "f28a1c", "2fb52f", "e85ab4", "86c8f5",
        "0e5a3c", "5c3210", "f4f4ec", "7c0f3c", "14185c", "b8f04a", "141414", "c9a9f0", "b98a5a",
    ];

    /// <summary>A faction that is called after its faith and wears the colour of it.</summary>
    public static FactionDef Create(GameContent content, string id, FaithDef faith, CultureDef culture, IReadOnlyList<string> races) =>
        new(id, faith.Name, faith.Color ?? Mix(content.Elements[faith.Elements[0]].Color, content.Elements[faith.Elements[1]].Color), faith.Id, culture.Id, races);

    /// <summary>Everyone who takes part in a game for which nobody has chosen: the ready-made factions first, and then random ones.</summary>
    /// <param name="seed">The same seed always brings the same factions.</param>
    public static IReadOnlyList<FactionDef> ForGame(GameContent content, int count, ulong seed)
    {
        IReadOnlyList<FactionDef> readyMade = content.ReadyMadeFactions();
        IEnumerable<FactionWish> wishes = [.. readyMade.Take(count).Select(faction => FactionWish.For(content, faction)), .. Enumerable.Repeat(FactionWish.Any, Math.Max(0, count - readyMade.Count))];
        return ForGame(content, [.. wishes], readyMade, seed);
    }

    /// <summary>
    /// Everyone who takes part in a game, one faction for every wish and in the same order. Whatever a wish leaves open is random,
    /// but each has a faith that nobody else has, as long as there is one. Nobody meets their own people, and nobody's name or
    /// colour can be mistaken for anybody else's.
    /// </summary>
    /// <param name="known">Factions that keep their name and their colour, if somebody wishes for these people. What they carry can be another thing than usual.</param>
    /// <param name="seed">The same seed always brings the same factions.</param>
    public static IReadOnlyList<FactionDef> ForGame(GameContent content, IReadOnlyList<FactionWish> wishes, IReadOnlyList<FactionDef> known, ulong seed)
    {
        FactionDef[] peoples = [.. PeoplesOf(content)];
        Rng rng = Rng.ForPurpose(seed, "factions");

        // Whoever has the fewest choices goes first, above all of a faith. Even so, the luck of one can leave nobody for another.
        FactionDef[][] fitting = [.. wishes.Select(wish => Array.FindAll(peoples, people => wish.IsFulfilledBy(content, people)))];
        int[] order = [.. Enumerable.Range(0, wishes.Count).OrderBy(number => fitting[number].DistinctBy(people => people.Faith).Count()).ThenBy(number => fitting[number].Length)];
        for (int attempt = 0; attempt < MostAttempts; attempt++)
        {
            if (Choose(content, wishes, order, peoples, rng) is { } chosen)
            {
                return [.. NameAll(content, chosen, known).Select((faction, number) => faction with { Grip = wishes[number].Grip ?? GripByLuck(seed, number) })];
            }
        }

        throw new ContentException([$"There are not {wishes.Count} different peoples who fit these choices. Nobody can meet their own people."]);
    }

    /// <summary>It has dice of its own, so that the same seed still brings the same peoples as before there was a choice.</summary>
    private static Grip GripByLuck(ulong seed, int number)
    {
        Grip[] grips = Enum.GetValues<Grip>();
        return grips[Rng.ForPurpose(seed, "grips", number).Next(grips.Length)];
    }

    /// <returns>Null if nobody was left for one of the wishes.</returns>
    private static FactionDef[]? Choose(GameContent content, IReadOnlyList<FactionWish> wishes, IReadOnlyList<int> order, IEnumerable<FactionDef> peoples, Rng rng)
    {
        List<FactionDef> free = [.. peoples];
        FactionDef[] chosen = new FactionDef[wishes.Count];
        List<FactionDef> taken = [];
        foreach (int number in order)
        {
            List<FactionDef> choices = free.FindAll(people => wishes[number].IsFulfilledBy(content, people));
            if (choices.Count == 0)
            {
                return null;
            }

            string faith = LeastUsed(choices.Select(people => people.Faith), taken.Select(other => other.Faith));
            choices.RemoveAll(people => people.Faith != faith);
            string culture = LeastUsed(choices.Select(people => people.Culture), taken.Where(other => other.Faith == faith).Select(other => other.Culture));
            choices.RemoveAll(people => people.Culture != culture);
            FactionDef choice = choices[rng.Next(choices.Count)];
            chosen[number] = Create(content, $"game:{number}", content.Faiths[choice.Faith], content.Cultures[choice.Culture], choice.Races);
            taken.Add(choice);
            free.RemoveAll(choice.IsSamePeopleAs);
        }

        return chosen;

        string LeastUsed(IEnumerable<string> ids, IEnumerable<string> used)
        {
            ILookup<string, string> uses = used.ToLookup(id => id);
            string[] rarest = [.. ids.Distinct().GroupBy(id => uses[id].Count()).MinBy(group => group.Key)!];
            return rarest[rng.Next(rarest.Length)];
        }
    }

    private static FactionDef[] NameAll(GameContent content, FactionDef[] factions, IReadOnlyList<FactionDef> known)
    {
        FactionDef?[] familiar = [.. factions.Select(faction => known.FirstOrDefault(faction.IsSamePeopleAs))];
        List<FactionDef> named = [.. familiar.OfType<FactionDef>()];
        for (int number = 0; number < factions.Length; number++)
        {
            if (familiar[number] is { } same)
            {
                factions[number] = same;
                continue;
            }

            factions[number] = Distinguish(content, factions[number], named);
            named.Add(factions[number]);
        }

        return factions;
    }

    /// <summary>
    /// All peoples that there can be, always in the same order. They have no name and no colour yet. A race that takes the place of
    /// another has its place here, too. So the same dice bring the same peoples, but for that race.
    /// </summary>
    private static IEnumerable<FactionDef> PeoplesOf(GameContent content) =>
        from faith in content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal)
        from culture in content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal)
        let races = content.RacesFor(faith, culture)
        from first in races
        from second in races
        from third in races
        select new FactionDef(string.Empty, string.Empty, string.Empty, faith.Id, culture.Id, [first, second, third]);

    /// <summary>The same people with a name and a colour that cannot be mistaken for those of the others.</summary>
    public static FactionDef Distinguish(GameContent content, FactionDef faction, IEnumerable<FactionDef> others)
    {
        FactionDef[] strangers = [.. others.Where(other => !other.IsSamePeopleAs(faction))];
        string culture = content.Cultures[faction.Culture].Name;
        string race = content.Races[faction.LeadingRace].Adjective;
        string[] names =
        [
            faction.Name, $"{culture} {faction.Name}", $"{race} {faction.Name}", $"{culture} {race} {faction.Name}",
            .. Enumerable.Range(2, strangers.Length + 1).Select(number => $"{faction.Name} {number}"),
        ];
        string[] colors = [ColorOfNobody, .. strangers.Select(other => other.Color)];
        return faction with
        {
            Name = names.First(name => !Array.Exists(strangers, other => other.Name == name)),

            // The one most like their own that nobody could mistake for another, or else the one that differs most.
            Color = Banners.Prepend(faction.Color).OrderBy(color => DistanceOf(color, faction.Color)).FirstOrDefault(color => Distinctness(color) >= LeastDistance)
                ?? Banners.MaxBy(Distinctness)!,
        };

        double Distinctness(string color) => colors.Min(other => DistanceOf(color, other));
    }

    private static double DistanceOf(string color, string other) => Math.Sqrt(Parse(color).Zip(Parse(other), (one, two) => (one - two) * (one - two)).Sum());

    private static string Mix(string color, string other) =>
        string.Concat(Parse(color).Zip(Parse(other), (one, two) => ((one + two) / 2).ToString("x2", CultureInfo.InvariantCulture)));

    /// <summary>Red, green and blue.</summary>
    private static int[] Parse(string color) =>
        [.. Enumerable.Range(0, 3).Select(part => int.Parse(color.AsSpan(2 * part, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))];
}
