using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>What a building would bring if it stood in a town now, so that a player can tell what is worth its price.</summary>
public partial class CampaignView
{
    /// <summary>What the owner of a town would have more or less every turn if one more building stood there now, and everything that is under way.</summary>
    public BuildingGain GainOf(Site town, BuildingDef building)
    {
        (Realm now, Realm then) = (RealmOnceBuilt(town.Owner), RealmWith(town, building));
        Industry? industry = then.Industries.FirstOrDefault(industry => industry.Site == town && industry.District == building.District);

        // Whoever would still have nothing to do then does not go there, because it is not worth it. Only the player could send them.
        bool isWanted = State.Players[town.Owner].DirectsFollowers || town.Followers <= then.Industries.Where(industry => industry.Site == town).Sum(industry => industry.Workers);
        return new BuildingGain(then.Net - now.Net, then.Yields - now.Yields, building.Pays && isWanted && industry is not null ? industry.Places - industry.Workers : 0);
    }

    /// <summary>
    /// The district of a town whose next building would bring its owner the most, on top of what is under way. When several bring
    /// the same, the one that would bring more with one more follower comes first, and then the cheaper one. Null when nothing can
    /// be built there.
    /// </summary>
    public string? BestDistrictAt(Site town) =>
        OffersAt(town).OrderByDescending(building => RealmWith(town, building).Net).ThenByDescending(building => RealmWith(town, building, coming: 1).Net)
            .ThenBy(building => building.Price).ThenBy(building => building.Id, StringComparer.Ordinal).FirstOrDefault()?.District;

    /// <summary>
    /// Whom a building lets join, in the version of the leading race. The first one of a guild also brings its hero, who comes
    /// last, and a main building that stands goes on to say so. See <see cref="IsForVillages"/> for where they join.
    /// </summary>
    public IReadOnlyList<UnitDef> UnlockedBy(Site town, BuildingDef building)
    {
        bool isForVillages = IsForVillages(town);
        string race = (isForVillages ? State.Players[town.Owner].Faction : PeopleOf(town)).LeadingRace;
        IReadOnlyCollection<string> standing = isForVillages ? BuildingsOf(town.Owner) : town.Buildings;
        bool isFirst = Content.BeginsDistrict(building, standing) || (Content.IsMain(building) && town.Buildings.Contains(building.Id));
        return [.. TroopsOf(town).Where(unit => (unit.Building == building.Id || (isFirst && unit.District == building.District)) && (unit.Race is null || unit.Race == race))
            .OrderBy(unit => unit.District is not null)];
    }

    /// <summary>
    /// Whether nobody joins in a town itself. What its guilds unlock and train is still there for the villages of its owner, whose
    /// recruits are the people of the owner.
    /// </summary>
    public bool IsForVillages(Site town) => RecruitsAt(town).Count == 0;

    /// <summary>Whether another town of the same owner has a building. Then whatever it does for the whole realm is there already, and does not count twice.</summary>
    public bool StandsElsewhere(Site town, BuildingDef building) =>
        State.Sites.Exists(site => site != town && site.Owner == town.Owner && site.Buildings.Contains(building.Id));

    /// <summary>Whether another town of the same owner is building it. Then it is not worth paying twice for what the whole realm gets.</summary>
    public bool IsUnderWayElsewhere(Site town, BuildingDef building) =>
        State.Sites.Exists(site => site != town && site.Owner == town.Owner && site.UnderWay.Exists(work => work.Building == building.Id));
}

/// <summary>What one more building would change for the owner of its town.</summary>
/// <param name="Net">Gold that they would have more or less every turn, when everything left over or missing has been traded.</param>
/// <param name="Yields">Goods that their places would make more or less every turn.</param>
/// <param name="FreePlaces">How many more followers would still find work in its district. Nobody does where what they make is worth nothing.</param>
public readonly record struct BuildingGain(int Net, Goods Yields, int FreePlaces);
