namespace Covenant.Core.Definitions;

/// <summary>
/// Makes a race stand in for another one under some faiths, or beside it. The other one is its family. Only
/// <see cref="GameContent.RacesFor(FaithDef, CultureDef)"/> and <see cref="GameContent.RaceIn(FaithDef, string)"/> read this, so that
/// everybody gets the same answer.
/// </summary>
/// <param name="Of">Id of its family. It is a race of its own, and no branch.</param>
/// <param name="Elements">Ids of <see cref="ElementDef"/>. Under every faith with one of them, the branch takes the place of its family.</param>
/// <param name="Beside">Elements that let both stand side by side, together with one of the others. Null if none does.</param>
public sealed record BranchDef(string Of, IReadOnlyList<string> Elements, IReadOnlyList<string>? Beside = null)
{
    /// <summary>Whether the branch is there at all. A faith that is still open can have one element or none.</summary>
    public bool IsCalledBy(IReadOnlyList<string> elements) => Elements.Any(elements.Contains);

    /// <summary>Whether its family is there as well.</summary>
    public bool IsBesideIn(IReadOnlyList<string> elements) => IsCalledBy(elements) && Beside?.Any(elements.Contains) == true;
}

/// <summary>
/// What a race has for one conventional type instead of its general <see cref="RaceTraits"/>. Figures are a number. Everything else
/// is in basis points of the type, not of the general traits, and whatever is null stays as those say.
/// </summary>
/// <param name="Type">Id of the conventional type.</param>
/// <param name="People">What those who fight like that are called. Null for the name of the race.</param>
public sealed record RaceTypeDef(
    string Type, string? People = null, string? Adjective = null, int? Figures = null, int? Health = null, int? Blow = null, int? Interval = null, int? Shot = null,
    int? Range = null, int? Accuracy = null, int? Mass = null, int? Speed = null, int? Radius = null, int? Reach = null, int? Size = null, int? Girth = null);

/// <summary>What people of a race are like who serve one faith. It changes what is told about them and their colours, and no rule.</summary>
/// <param name="Elements">The two of the faith, in any order. A pure one has the same twice.</param>
/// <param name="Word">Goes in front of the name of the people. Null for the plain name.</param>
/// <param name="Text">A sentence or two about them.</param>
/// <param name="Skin">As RRGGBB, for everybody without a colour of their own. Null for that of the race.</param>
/// <param name="Hair">In the same way.</param>
public sealed record KindDef(IReadOnlyList<string> Elements, string? Word = null, string Text = "", string? Skin = null, string? Hair = null);

/// <summary>What the people of a squad are called, and what there is to tell about them.</summary>
public readonly record struct PeopleWords(string Title, string Text);
