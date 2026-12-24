using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>What can be built in a town, and why something cannot. Gold has no say in it, because it can be there in the next turn.</summary>
public partial class CampaignView
{
    /// <summary>
    /// Everything that can stand in a town or a village one day, district by district, with the main building of each first. What it
    /// has no room for is left out, and so is what nobody would have any use for: a pack can have faiths without spells, and
    /// peoples without creatures.
    /// </summary>
    public IReadOnlyList<BuildingDef> BuildingsFor(Site town) => BuildingsFor(town, UsefulIn(town));

    /// <summary>Those among them that can begin now. Whoever has the gold can order any of them.</summary>
    public IReadOnlyList<BuildingDef> OffersAt(Site town)
    {
        HashSet<string> useful = UsefulIn(town);
        return [.. BuildingsFor(town, useful).Where(building => WhyNot(town, building, useful).Count == 0)];
    }

    /// <summary>
    /// Everything that keeps a building from beginning in a town now. If it stands or is under way, that is all there is to say.
    /// Otherwise what can never change comes first, and then what else has to be built.
    /// </summary>
    /// <returns>Nothing if it can begin. Then it is among <see cref="OffersAt"/>.</returns>
    public IReadOnlyList<Lack> WhyNot(Site town, BuildingDef building) => WhyNot(town, building, UsefulIn(town));

    private List<Lack> WhyNot(Site town, BuildingDef building, HashSet<string> useful)
    {
        if (town.Buildings.Contains(building.Id))
        {
            return [new Lack(LackKind.Stands, [])];
        }

        if (town.UnderWay.Exists(work => work.Building == building.Id))
        {
            return [new Lack(LackKind.UnderWay, [])];
        }

        List<Lack> lacks = [];
        if (!PlaceOf(town).HasRoomFor(building))
        {
            lacks.Add(new Lack(LackKind.NoRoom, []));
        }

        if (!useful.Contains(building.Id))
        {
            lacks.Add(new Lack(LackKind.NoUse, []));
        }

        lacks.AddRange(Content.LacksOf(building, town.Buildings).Select(options => new Lack(LackKind.Building, options)));
        return lacks;
    }

    private IReadOnlyList<BuildingDef> BuildingsFor(Site town, HashSet<string> useful) =>
    [
        .. Content.Buildings.Values.Where(building => PlaceOf(town).HasRoomFor(building) && useful.Contains(building.Id))
            .OrderBy(building => building.District, StringComparer.Ordinal).ThenBy(building => Content.IsMain(building) ? 0 : 1)
            .ThenBy(building => building.Tier).ThenBy(building => building.Id, StringComparer.Ordinal),
    ];

    /// <summary>Ids of all buildings that do something for a town or its owner, and of those that have to stand before any of them, in this town or in a larger one.</summary>
    private HashSet<string> UsefulIn(Site town)
    {
        IReadOnlyList<SpellDef> spells = Content.SpellsOf(State.Players[town.Owner].Faction.Faith);
        IReadOnlyList<UnitDef> troops = TroopsOf(town);
        Queue<BuildingDef> found = new(Content.Buildings.Values.Where(DoesSomething));
        HashSet<string> useful = [];
        while (found.TryDequeue(out BuildingDef? building))
        {
            if (useful.Add(building.Id))
            {
                foreach (BuildingDef needed in Content.LacksOf(building, []).SelectMany(options => options))
                {
                    found.Enqueue(needed);
                }
            }
        }

        return useful;

        bool DoesSomething(BuildingDef building) => building.Pays || building.Room > 0 || (building.Mana > 0 && spells.Count > 0)
            || spells.Any(spell => spell.Building == building.Id)
            || troops.Any(unit => unit.Building == building.Id || (building.Training > 0 && unit.Building is { } own && Content.Buildings[own].District == building.District));
    }
}

/// <summary>What can keep a building from beginning.</summary>
public enum LackKind
{
    /// <summary>It stands already, and nothing can stand twice in a town.</summary>
    Stands,
    UnderWay,

    /// <summary>The town is too small for it, or it belongs into a town and not into a village.</summary>
    NoRoom,

    /// <summary>It would do nothing for anybody there.</summary>
    NoUse,

    /// <summary>Another building has to stand first.</summary>
    Building,
}

/// <summary>One thing that keeps a building from beginning.</summary>
/// <param name="AnyOf">For <see cref="LackKind.Building"/>, those of which one has to stand. Nothing for all other kinds.</param>
public sealed record Lack(LackKind Kind, IReadOnlyList<BuildingDef> AnyOf);
