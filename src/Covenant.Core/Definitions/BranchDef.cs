namespace Covenant.Core.Definitions;

/// <summary>
/// Makes a race stand in for another one under some faiths, in some cultures or both, or beside it. The other one is its family. Only
/// <see cref="GameContent.RacesFor(FaithDef, CultureDef)"/> and <see cref="GameContent.RaceIn(FaithDef, CultureDef, string)"/> read
/// this, so that everybody gets the same answer.
/// </summary>
/// <param name="Of">Id of its family. It is a race of its own, and no branch.</param>
/// <param name="Elements">Ids of <see cref="ElementDef"/>. The branch is only called under faiths with one of them. Null for every faith.</param>
/// <param name="Beside">Elements that let both stand side by side wherever the branch is called. Null if none does.</param>
/// <param name="Cultures">Ids of <see cref="CultureDef"/>. The branch is only called in these. Null for all of them.</param>
/// <param name="Except">Where it does not take the place of its family, although it is called. Null for nowhere.</param>
public sealed record BranchDef(
    string Of, IReadOnlyList<string>? Elements = null, IReadOnlyList<string>? Beside = null, IReadOnlyList<string>? Cultures = null, BranchExceptionDef? Except = null)
{
    /// <summary>Whether it matters for this branch which culture somebody has.</summary>
    public bool DependsOnCulture => Cultures is { Count: > 0 } || Except?.Cultures is { Count: > 0 };

    /// <summary>Whether its family is there as well. That is asked first, so no exception ever changes it.</summary>
    /// <param name="elements">Those of a faith. One that is still open can have a single one or none.</param>
    /// <param name="culture">Null while it is open.</param>
    public bool IsBesideIn(IReadOnlyList<string> elements, string? culture) => IsCalledBy(elements, culture) && Beside?.Any(elements.Contains) == true;

    /// <summary>Whether it stands there instead of its family.</summary>
    public bool TakesPlaceIn(IReadOnlyList<string> elements, string? culture) =>
        IsCalledBy(elements, culture) && !IsBesideIn(elements, culture) && Except?.Concerns(elements, culture) != true;

    private bool IsCalledBy(IReadOnlyList<string> elements, string? culture) =>
        (Elements is not { Count: > 0 } || Elements.Any(elements.Contains)) && (Cultures is not { Count: > 0 } || (culture is not null && Cultures.Contains(culture)));
}

/// <summary>Where a branch does not take the place of its family. One of all that is named here is enough.</summary>
/// <param name="Elements">Ids of <see cref="ElementDef"/>, or null.</param>
/// <param name="Cultures">Ids of <see cref="CultureDef"/>, or null.</param>
public sealed record BranchExceptionDef(IReadOnlyList<string>? Elements = null, IReadOnlyList<string>? Cultures = null)
{
    public bool Concerns(IReadOnlyList<string> elements, string? culture) =>
        Elements?.Any(elements.Contains) == true || (culture is not null && Cultures?.Contains(culture) == true);
}

/// <summary>
/// What a race has for one conventional type instead of its general <see cref="RaceTraits"/>. Figures are a number, and natural
/// armour is in points. Everything else is in basis points of the type, not of the general traits, and whatever is null stays as
/// those say.
/// </summary>
/// <param name="Type">Id of the conventional type.</param>
/// <param name="People">What those who fight like that are called. Null for the name of the race.</param>
public sealed record RaceTypeDef(
    string Type, string? People = null, string? Adjective = null, int? Figures = null, int? Health = null, int? Blow = null, int? Interval = null, int? Shot = null,
    int? Range = null, int? Accuracy = null, int? Mass = null, int? Speed = null, int? Radius = null, int? Reach = null, int? Size = null, int? Girth = null,
    int? March = null, int? Armour = null, int? Impact = null, int? NaturalArmour = null);

/// <summary>What people of a race are like who serve one faith. It changes what is told about them and their colours, and no rule.</summary>
/// <param name="Elements">The two of the faith, in any order. A pure one has the same twice.</param>
/// <param name="Word">Goes in front of the name of the people. Null for the plain name.</param>
/// <param name="Text">A sentence or two about them.</param>
/// <param name="Skin">As RRGGBB, for everybody without a colour of their own. Null for that of the race.</param>
/// <param name="Hair">In the same way.</param>
public sealed record KindDef(IReadOnlyList<string> Elements, string? Word = null, string Text = "", string? Skin = null, string? Hair = null);

/// <summary>What the people of a squad are called, and what there is to tell about them.</summary>
public readonly record struct PeopleWords(string Title, string Text);
