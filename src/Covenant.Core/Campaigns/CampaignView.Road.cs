using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>Mercenaries and merchants on the road: which army can deal with them there. And how long they stay at a place.</content>
public partial class CampaignView
{
    /// <summary>
    /// How many turns mercenaries and merchants stay at a place, by how many people live there when they come. It grows quickly at
    /// first and then more and more slowly: by as many turns as the cube root of the followers.
    /// </summary>
    public int StayAt(Site site) => Math.Min(Content.Rules.Travellers.StayMost, Content.Rules.Travellers.Stay + FixedMath.CubeRoot(site.Followers));

    /// <summary>
    /// Mercenaries and merchants on the road with whom an army stands, on their tile or right beside it. It can deal with all of
    /// them. Whoever has settled down at a place is not among them, because only its owner deals with them there.
    /// </summary>
    public IReadOnlyList<Traveller> TravellersWith(Army army) => [.. State.Travellers.Where(traveller => IsWith(army, traveller))];

    /// <summary>Whether an army stands with somebody on the road, see <see cref="TravellersWith"/>.</summary>
    public bool IsWith(Army army, Traveller traveller) => traveller.Site is null && Map.Grid.StepsBetween(army.Position, traveller.Position) <= 1;

    /// <summary>The squads of mercenaries whom an army can hire on the road.</summary>
    public IReadOnlyList<Squad> MercenariesWith(Army army) =>
        [.. TravellersWith(army).Where(traveller => traveller.Kind == TravellerKind.Mercenaries).SelectMany(traveller => traveller.Squads)];

    /// <summary>The merchants from whom an army can buy on the road.</summary>
    public IReadOnlyList<Traveller> MerchantsWith(Army army) => [.. TravellersWith(army).Where(traveller => traveller.Kind == TravellerKind.Merchant)];

    /// <summary>What <see cref="NetIncomeOf(int)"/> of a player would be if one more squad had joined an army on the road.</summary>
    public int NetIncomeWith(int player, Squad joining) => RealmOf(player, TradeRulesOf(player), NeedsOf(player) + NeedsOf(player, joining)).Net;

    /// <summary>Whether another squad fits into an army.</summary>
    public bool HasRoom(Army army) => army.Squads.Count < Content.Rules.ArmyMaximumSquads;

    /// <summary>Whether somebody in an army can carry an artifact.</summary>
    public bool HasChampion(Army army) => army.Squads.Exists(squad => Content.Units[squad.Unit].Role == UnitRole.Champion);
}
