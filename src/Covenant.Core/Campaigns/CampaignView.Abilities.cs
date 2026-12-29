using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>What champions can do because of what they are.</content>
public partial class CampaignView
{
    /// <summary>What is left of the worth of an ability for a fight hand to hand in the hands of a mage, in basis points, measured by the report on paths.</summary>
    private const int HandToHandOfCasters = 2000;

    /// <summary>
    /// What a squad can do, because of what it is and of its path. Everybody asks this and nobody asks the unit: battles and forecasts, the
    /// strength of an army, deeds, cards, buttons and the computer.
    /// </summary>
    public IReadOnlyList<AbilityDef> AbilitiesOf(Squad squad) =>
        squad.Path is { } path ? Content.AbilitiesOf(Content.Units[squad.Unit], path, squad.PathStep) : Content.AbilitiesOf(Content.Units[squad.Unit]);

    /// <summary>
    /// Who leads these squads so quietly that others only see them from close by, and from how much of the usual distance, in basis
    /// points. Several do not add up: the best one counts, and the first of those. Null for nobody.
    /// </summary>
    public (Squad Squad, int Quiet)? QuietestOf(IEnumerable<Squad> squads)
    {
        (Squad Squad, int Quiet)? best = null;
        foreach (Squad squad in squads)
        {
            foreach (AbilityDef ability in AbilitiesOf(squad))
            {
                if (ability.Quiet > 0 && (best is null || ability.Quiet < best.Value.Quiet))
                {
                    best = (squad, ability.Quiet);
                }
            }
        }

        return best;
    }

    /// <summary>How much health a champion gives back to the army when its next turn begins, if no more mana is spent until then.</summary>
    public int TendingOf(Squad squad)
    {
        int perMana = 0;
        foreach (AbilityDef ability in AbilitiesOf(squad))
        {
            perMana += ability.Tends;
        }

        return perMana == 0 ? 0 : Combat.AtLevel(Content.Rules, Content.Units[squad.Unit], squad.Mana * perMana, squad.Level);
    }

    /// <summary>Whether anybody in the armies of a player casts spells.</summary>
    public bool HasCaster(int player) => State.Armies.Exists(army => army.Owner == player && army.Squads.Exists(squad => Content.Units[squad.Unit].Mana > 0));

    /// <summary>
    /// What the abilities of a champion add to the strength of an army. Like mana they count in full, however hurt the champion is. What only
    /// helps in a fight hand to hand is worth little to a mage who has learned it, because a mage stands behind the others and casts.
    /// </summary>
    private int StrengthOfAbilities(Squad squad, UnitDef unit)
    {
        int worth = 0;
        foreach (AbilityDef ability in AbilitiesOf(squad))
        {
            worth += unit.Mana > 0 && ability.IsHandToHand ? FixedMath.ApplyBasisPoints(ability.Worth, HandToHandOfCasters) : ability.Worth;
        }

        return worth == 0 ? 0 : Combat.AbilitiesOf(Content.Rules, unit, squad.Level, worth);
    }
}
