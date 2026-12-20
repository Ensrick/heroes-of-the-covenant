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

    /// <summary>For whoever has a colour that is too much like that of somebody else. They are enough for eight players.</summary>
    private static readonly string[] Banners =
    [
        "d42a2a", "2456d6", "18b8a6", "8230c4", "f2e23a", "f28a1c", "2fb52f", "e85ab4", "86c8f5",
        "0e5a3c", "5c3210", "f4f4ec", "7c0f3c", "14185c", "b8f04a", "141414", "c9a9f0", "b98a5a",
    ];

    /// <summary>A faction that is called after its faith. The two elements decide about its colour.</summary>
    public static FactionDef Create(GameContent content, string id, FaithDef faith, CultureDef culture, IReadOnlyList<string> races) =>
        new(id, faith.Name, Mix(content.Elements[faith.Elements[0]].Color, content.Elements[faith.Elements[1]].Color), faith.Id, culture.Id, races);

    /// <summary>
    /// Everyone who takes part in a game. If the chosen factions are too few, the ready-made ones join them, and then random
    /// ones, each of another faith as long as there is one. Nobody's name or colour can be mistaken for anybody else's.
    /// </summary>
    /// <param name="chosen">They come first, in the same order.</param>
    /// <param name="seed">The same seed always brings the same factions.</param>
    public static IReadOnlyList<FactionDef> ForGame(GameContent content, IReadOnlyList<FactionDef> chosen, int count, ulong seed)
    {
        IReadOnlyList<FactionDef> readyMade = content.ReadyMadeFactions();
        List<FactionDef> factions = [.. chosen, .. readyMade.Where(faction => !chosen.Any(faction.IsSamePeopleAs)).Take(count - chosen.Count)];
        Rng rng = Rng.ForPurpose(seed, "factions");
        for (int attempt = 0; factions.Count < count; attempt++)
        {
            if (attempt == 100 * count)
            {
                throw new ContentException([$"There are not enough faiths, cultures and races for {count} different factions."]);
            }

            FactionDef stranger = CreateRandom(content, factions, rng);
            if (!factions.Exists(stranger.IsSamePeopleAs))
            {
                factions.Add(stranger);
            }
        }

        // The ready-made ones keep the name and the colour that everybody knows.
        List<FactionDef> known = factions.FindAll(readyMade.Contains);
        foreach (int number in Enumerable.Range(0, factions.Count).Where(number => !known.Contains(factions[number])))
        {
            factions[number] = Distinguish(content, factions[number], known);
            known.Add(factions[number]);
        }

        return factions;
    }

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

    private static FactionDef CreateRandom(GameContent content, List<FactionDef> others, Rng rng)
    {
        FaithDef faith = LeastUsed(content.Faiths.Values, faith => faith.Id, others.Select(other => other.Faith));
        CultureDef culture = LeastUsed(content.Cultures.Values, culture => culture.Id, others.Where(other => other.Faith == faith.Id).Select(other => other.Culture));
        return Create(content, $"random:{others.Count}", faith, culture, [.. Enumerable.Range(0, FactionDef.RacePicks).Select(_ => culture.Races[rng.Next(culture.Races.Count)])]);

        T LeastUsed<T>(IEnumerable<T> choices, Func<T, string> idOf, IEnumerable<string> used)
        {
            ILookup<string, string> uses = used.ToLookup(id => id);
            T[] rarest = [.. choices.GroupBy(choice => uses[idOf(choice)].Count()).MinBy(group => group.Key)!.OrderBy(idOf, StringComparer.Ordinal)];
            return rarest[rng.Next(rarest.Length)];
        }
    }

    private static double DistanceOf(string color, string other) => Math.Sqrt(Parse(color).Zip(Parse(other), (one, two) => (one - two) * (one - two)).Sum());

    private static string Mix(string color, string other) =>
        string.Concat(Parse(color).Zip(Parse(other), (one, two) => ((one + two) / 2).ToString("x2", CultureInfo.InvariantCulture)));

    /// <summary>Red, green and blue.</summary>
    private static int[] Parse(string color) =>
        [.. Enumerable.Range(0, 3).Select(part => int.Parse(color.AsSpan(2 * part, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))];
}
