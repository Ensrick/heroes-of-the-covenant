using Covenant.Core.Balance;
using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>What champions can do because of what they are.</content>
public partial class CampaignView
{
    /// <summary>
    /// What a squad can do. Everybody asks this and nobody asks the unit, so whatever a champion can learn one day is known everywhere
    /// as soon as it is known here.
    /// </summary>
    public IReadOnlyList<AbilityDef> AbilitiesOf(Squad squad) => Content.AbilitiesOf(Content.Units[squad.Unit]);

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

    /// <summary>Whether anybody in the armies of a player casts spells. Buildings lend their mana to nobody else.</summary>
    public bool HasCaster(int player) => State.Armies.Exists(army => army.Owner == player && army.Squads.Exists(squad => Content.Units[squad.Unit].Mana > 0));

    /// <summary>Whether buildings of a player give mana to those who cast.</summary>
    internal bool LendsMana(int player) => BuildingsOf(player).Any(building => Content.Buildings[building].Mana > 0);

    /// <summary>What the abilities of a champion add to the strength of an army. Like mana they count in full, however hurt the champion is.</summary>
    private int StrengthOfAbilities(Squad squad, UnitDef unit)
    {
        int worth = 0;
        foreach (AbilityDef ability in AbilitiesOf(squad))
        {
            worth += ability.Worth;
        }

        return worth == 0 ? 0 : Combat.AbilitiesOf(Content.Rules, unit, squad.Level, worth);
    }
}
