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
