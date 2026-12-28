using System.Collections.Frozen;

namespace Covenant.Core.Definitions;

/// <content>What champions can do because of what they are.</content>
public sealed partial record GameContent
{
    private readonly FrozenDictionary<string, AbilityDef> _abilities = FrozenDictionary<string, AbilityDef>.Empty;

    /// <summary>For every unit that has any. The strength of every army asks for them all the time, so they are only sorted once.</summary>
    private readonly FrozenDictionary<string, IReadOnlyList<AbilityDef>> _abilitiesOfUnits = FrozenDictionary<string, IReadOnlyList<AbilityDef>>.Empty;

    /// <summary>Without any there are no abilities, and nothing in the game speaks of them.</summary>
    public FrozenDictionary<string, AbilityDef> Abilities
    {
        get => _abilities;
        init
        {
            _abilities = value;
            _abilitiesOfUnits = value.Values.SelectMany(ability => ability.Units.Distinct().Select(unit => (Unit: unit, Ability: ability))).GroupBy(pair => pair.Unit, pair => pair.Ability)
                .ToFrozenDictionary(unit => unit.Key, Sorted);
        }
    }

    /// <summary>What a unit can do: first what it is told to do, then what works by itself, and of each the most precious first.</summary>
    public IReadOnlyList<AbilityDef> AbilitiesOf(UnitDef unit) => _abilitiesOfUnits.GetValueOrDefault(unit.Id) ?? [];

    private static IReadOnlyList<AbilityDef> Sorted(IEnumerable<AbilityDef> abilities) =>
        [.. abilities.OrderBy(ability => ability.Kind).ThenByDescending(ability => ability.Worth).ThenBy(ability => ability.Id, StringComparer.Ordinal)];
}
