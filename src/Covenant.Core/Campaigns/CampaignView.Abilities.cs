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
}
