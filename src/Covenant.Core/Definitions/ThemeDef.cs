namespace Covenant.Core.Definitions;

/// <summary>When one meets the people of a theme. Each of these moments has lines of its own.</summary>
public enum Moment
{
    /// <summary>They live in a lair.</summary>
    Lair,

    /// <summary>They are gone from it.</summary>
    Empty,

    /// <summary>They are out in a band.</summary>
    Road,

    /// <summary>They hold a place that is no lair.</summary>
    Guards,
}

/// <summary>
/// Who those are who belong to nobody: what they are called together, and what one sees or hears where they are. No rule reads it
/// but one: a band is of the same theme as its lair. <see cref="Campaigns.Themes"/> chooses among them. The first squad of a group
/// says who all of them are.
/// </summary>
/// <param name="Name">Like "Wolf pack". It never stands inside a sentence, so nobody has to know whether it is one or many.</param>
/// <param name="Places">Ids of the <see cref="PlaceDef"/>s where it fits. Null for everywhere.</param>
/// <param name="Units">Ids of the units whom it is about, see <see cref="Campaigns.Themes.IsNamed"/>. Null for everybody.</param>
/// <param name="Home">The name of the only place where it fits. A random world gives that name to one lair. Null for every place.</param>
/// <param name="Lair">Lines for <see cref="Moment.Lair"/>. Chance picks one, and it is always the same one for a place or a band.</param>
/// <param name="Empty">Lines for <see cref="Moment.Empty"/>.</param>
/// <param name="Road">Lines for <see cref="Moment.Road"/>.</param>
/// <param name="Guards">Lines for <see cref="Moment.Guards"/>.</param>
public sealed record ThemeDef(
    string Id,
    string Name,
    IReadOnlyList<string>? Places = null,
    IReadOnlyList<string>? Units = null,
    string? Home = null,
    IReadOnlyList<string>? Lair = null,
    IReadOnlyList<string>? Empty = null,
    IReadOnlyList<string>? Road = null,
    IReadOnlyList<string>? Guards = null)
{
    /// <summary>More letters than this do not fit beside a number on a plate, and more than <see cref="LongestLine"/> not into the panel of a place.</summary>
    public const int LongestName = 24;
    public const int LongestLine = 170;

    /// <summary>Whether it fits everybody everywhere. Such a theme speaks where no other one has a word.</summary>
    public bool IsForAnybody => Places is null && Units is null && Home is null;

    public IReadOnlyList<string> LinesFor(Moment moment) => moment switch
    {
        Moment.Lair => Lair,
        Moment.Empty => Empty,
        Moment.Road => Road,
        _ => Guards,
    } ?? [];
}

/// <summary>
/// What one sees or hears of somebody who joins a player. Those lines speak of which the most, or the weightiest, conditions are
/// true, see <see cref="Campaigns.Themes.ForRecruit"/>.
/// </summary>
/// <param name="Lines">Chance picks one of them, and it is always the same one for a place.</param>
/// <param name="Units">Ids of the units whom it is about, see <see cref="Campaigns.Themes.IsNamed"/>. Every condition below needs this one.</param>
/// <param name="Roles">Everybody of these roles. It stands alone, for a plain line where there is no other.</param>
/// <param name="Races">Ids of the races of whoever joins. A hero is of the leading race of those who send them.</param>
/// <param name="Cultures">Ids of the cultures of those who send them. Nobody sends mercenaries and captives.</param>
/// <param name="Elements">Ids of elements that all have to be in their faith. One that is named twice has to be in it twice.</param>
/// <param name="Grip">How they will fight. Never true for those who have no choice.</param>
public sealed record RecruitWordsDef(
    string Id,
    IReadOnlyList<string> Lines,
    IReadOnlyList<string>? Units = null,
    IReadOnlyList<UnitRole>? Roles = null,
    IReadOnlyList<string>? Races = null,
    IReadOnlyList<string>? Cultures = null,
    IReadOnlyList<string>? Elements = null,
    Grip? Grip = null)
{
    /// <summary>Whether it has any of the conditions that need <see cref="Units"/>.</summary>
    public bool IsForSomePeople => Races is not null || Cultures is not null || Elements is not null || Grip is not null;
}
