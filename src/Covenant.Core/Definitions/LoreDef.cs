namespace Covenant.Core.Definitions;

/// <summary>
/// What a squad is called by the people that it comes from, and what there is to tell of it. A field that is left out fits everybody.
/// No rule asks for any of it. <see cref="GameContent.TitleOf"/> and <see cref="GameContent.StoryOf"/> find the closest record.
/// </summary>
/// <param name="Culture">Id of the <see cref="CultureDef"/> of its people.</param>
/// <param name="Faith">Id of the <see cref="FaithDef"/> of its people.</param>
/// <param name="Unit">Id of a <see cref="UnitDef"/>. A type of troops means the versions of all races, in every form.</param>
/// <param name="Race">Id of the <see cref="RaceDef"/> to which the squad belongs. A champion is of the race that leads the faction.</param>
/// <param name="Title">What a squad is called instead of the name of the unit. Only for a record with a unit.</param>
/// <param name="Text">One or more paragraphs, with an empty line between two of them.</param>
public sealed record LoreDef(string? Culture = null, string? Faith = null, string? Unit = null, string? Race = null, string? Title = null, string? Text = null);

/// <summary>Whom a <see cref="LoreDef"/> is about. A later pack replaces the record with the same one.</summary>
public readonly record struct LoreKey(string? Unit, string? Race, string? Culture, string? Faith)
{
    public static LoreKey Of(LoreDef lore) => new(lore.Unit, lore.Race, lore.Culture, lore.Faith);
}
