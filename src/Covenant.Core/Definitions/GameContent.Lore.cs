using System.Collections.Frozen;

namespace Covenant.Core.Definitions;

/// <content>What a squad is called, and what there is to tell of it.</content>
public sealed partial record GameContent
{
    /// <summary>
    /// What a record can say of the people of a squad beside its unit, the closest first: whatever says more, and of two that say as much,
    /// the faith comes before the culture, and the culture before the race.
    /// </summary>
    private static readonly (bool Faith, bool Culture, bool Race)[] Closest =
        [(true, true, true), (true, true, false), (true, false, true), (false, true, true), (true, false, false), (false, true, false), (false, false, true), (false, false, false)];

    /// <summary>Titles and texts of the packs. Without any, everybody has the name of their unit and no story.</summary>
    public FrozenDictionary<LoreKey, LoreDef> Lore { get; init; } = FrozenDictionary<LoreKey, LoreDef>.Empty;

    /// <summary>What a squad is called: the title of the closest record that has one, or else the name of the unit.</summary>
    /// <param name="owner">Whom it fights for, or null for nobody.</param>
    /// <param name="culture">That of the squad. Null if it is that of the owner.</param>
    /// <param name="faith">In the same way.</param>
    public string TitleOf(UnitDef unit, FactionDef? owner, string? culture = null, string? faith = null) =>
        LoreOf(unit.Type ?? unit.Id, RaceOf(unit, owner), culture ?? owner?.Culture, faith ?? owner?.Faith, record => record.Title) ?? unit.Name;

    /// <summary>What there is to tell of a squad: the text of the closest record about its unit. Empty if no pack tells anything.</summary>
    /// <param name="owner">Whom it fights for, or null for nobody.</param>
    /// <param name="culture">That of the squad. Null if it is that of the owner.</param>
    /// <param name="faith">In the same way.</param>
    public string StoryOf(UnitDef unit, FactionDef? owner, string? culture = null, string? faith = null) =>
        LoreOf(unit.Type ?? unit.Id, RaceOf(unit, owner), culture ?? owner?.Culture, faith ?? owner?.Faith, record => record.Text) ?? string.Empty;

    /// <summary>What there is to tell of those among whom a squad has grown up: the text of the closest record about their race alone. Empty like the other one.</summary>
    /// <param name="owner">Whom it fights for, or null for nobody.</param>
    /// <param name="culture">That of the squad. Null if it is that of the owner.</param>
    /// <param name="faith">In the same way.</param>
    public string StoryOfPeople(UnitDef unit, FactionDef? owner, string? culture = null, string? faith = null) =>
        (RaceOf(unit, owner) is { } race ? LoreOf(unit: null, race, culture ?? owner?.Culture, faith ?? owner?.Faith, record => record.Text) : null) ?? string.Empty;

    /// <summary>Champions are of the race that leads their faction, as in <see cref="LookOf"/>.</summary>
    private static string? RaceOf(UnitDef unit, FactionDef? owner) => unit.Race ?? (IsCaptainOf(owner, unit) ? owner!.LeadingRace : null);

    /// <param name="unit">Null for what is told of a race alone. Then only records count that name it.</param>
    private string? LoreOf(string? unit, string? race, string? culture, string? faith, Func<LoreDef, string?> part)
    {
        if (Lore.Count == 0)
        {
            return null;
        }

        foreach ((bool ofFaith, bool ofCulture, bool ofRace) in Closest)
        {
            if ((ofFaith && faith is null) || (ofCulture && culture is null) || (ofRace ? race is null : unit is null))
            {
                continue;
            }

            if (Lore.TryGetValue(new LoreKey(unit, ofRace ? race : null, ofCulture ? culture : null, ofFaith ? faith : null), out LoreDef? record) && part(record) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
