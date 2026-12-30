using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>What somebody wants a faction to be like before a game begins. Whatever is null can be anything.</summary>
/// <param name="Element">One element of its faith.</param>
/// <param name="OtherElement">The other one. Their order does not matter.</param>
/// <param name="Races">All picks, the leading race first. Where another one has its place, that one is meant.</param>
/// <param name="Grip">How their infantry fights. It says nothing about who they are, so everybody can have either.</param>
public sealed record FactionWish(string? Element, string? OtherElement, string? Culture, IReadOnlyList<string?> Races, Grip? Grip = null)
{
    /// <summary>Stands in a line for whatever is open.</summary>
    private const string Nobody = "-";

    /// <summary>The place in the line of what comes after two elements, a culture and the races.</summary>
    private const int AfterRaces = 3 + FactionDef.RacePicks;

    /// <summary>Leaves everything open.</summary>
    public static FactionWish Any { get; } = new(null, null, null, new string?[FactionDef.RacePicks]);

    /// <summary>Exactly these people.</summary>
    public static FactionWish For(GameContent content, FactionDef faction)
    {
        IReadOnlyList<string> elements = content.Faiths[faction.Faith].Elements;
        return new FactionWish(elements[0], elements[1], faction.Culture, faction.Races, faction.Grip);
    }

    /// <summary>Reads what <see cref="ToString"/> wrote. Whatever is missing stays open.</summary>
    public static FactionWish Parse(string text)
    {
        string?[] parts = [.. text.Split(' ').Select(part => part is Nobody or "" ? null : part).Concat(new string?[AfterRaces + 1])];
        return new FactionWish(parts[0], parts[1], parts[2], parts[3..AfterRaces], Enum.TryParse(parts[AfterRaces], out Grip grip) && Enum.IsDefined(grip) ? grip : null);
    }

    /// <summary>
    /// Reads a line that may be from before anybody could choose between shields and both hands. Ready-made people fight as they
    /// always do then. For all others it stays open. It can also be from before a pack was there that has other races.
    /// </summary>
    public static FactionWish Recall(GameContent content, string text)
    {
        FactionWish wish = Parse(text).Fitted(content);
        return text.Split(' ').Length <= AfterRaces && wish.IsComplete && content.ReadyMadeFactions().FirstOrDefault(faction => wish.IsFulfilledBy(content, faction)) is { } known
            ? wish with { Grip = known.Grip } : wish;
    }

    /// <summary>The elements that are chosen so far: two, one or none.</summary>
    public IReadOnlyList<string> Elements => [.. ((string?[])[Element, OtherElement]).OfType<string>()];

    /// <summary>The same wish with those races that are there under the elements and in the culture chosen so far. A culture that is kept for later leaves that open.</summary>
    public FactionWish Fitted(GameContent content)
    {
        string? culture = Culture is { } id && content.Cultures.TryGetValue(id, out CultureDef? chosen) && chosen.Later ? null : Culture;
        return this with { Culture = culture, Races = [.. Races.Select(race => race is null ? null : content.RaceIn(Elements, culture, race))] };
    }

    /// <summary>Whether it is clear who they are.</summary>
    public bool IsComplete => Element is not null && OtherElement is not null && Culture is not null && Races.All(race => race is not null);

    /// <summary>Whether there are any people like that.</summary>
    public bool IsPossible(GameContent content) => content.Faiths.Values.Where(IsFaith).Any(faith => content.Cultures.Values.Where(IsCulture).Any(culture =>
    {
        IReadOnlyList<string> there = content.StartingRacesFor(faith, culture);
        return Races.All(race => race is null || there.Contains(content.RaceIn(faith, culture, race)));
    }));

    /// <summary>Whether these people are what was asked for.</summary>
    public bool IsFulfilledBy(GameContent content, FactionDef faction)
    {
        (FaithDef faith, CultureDef culture) = (content.Faiths[faction.Faith], content.Cultures[faction.Culture]);
        return IsCulture(culture) && IsFaith(faith) && Races.Zip(faction.Races).All(pick => pick.First is null || content.RaceIn(faith, culture, pick.First) == pick.Second);
    }

    /// <summary>All of it in one line.</summary>
    public override string ToString() => string.Join(' ', ((string?[])[Element, OtherElement, Culture, .. Races, Grip?.ToString()]).Select(part => part ?? Nobody));

    /// <summary>Nobody begins with a culture that is kept for later.</summary>
    private bool IsCulture(CultureDef culture) => !culture.Later && (Culture is null || Culture == culture.Id);

    private bool IsFaith(FaithDef faith)
    {
        return Joins(Element, OtherElement) || Joins(OtherElement, Element);

        bool Joins(string? first, string? second) => (first is null || first == faith.Elements[0]) && (second is null || second == faith.Elements[1]);
    }
}
