using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>A building that a running game has got because it does now what an older one did before, see <see cref="BuildingDef.Becomes"/>.</summary>
/// <param name="Owner">Number of the player to whom the place belongs, or <see cref="Player.Nobody"/>.</param>
/// <param name="Site">Id of the place.</param>
/// <param name="Building">Id of the new building.</param>
/// <param name="IsUnderWay">Whether it is only being built, like the older one.</param>
public sealed record Moved(int Owner, string Site, string Building, bool IsUnderWay);

public sealed partial class Campaign
{
    private readonly List<Moved> _caughtUp = [];

    /// <summary>What <see cref="CatchUp"/> has added to this game, so that somebody can tell its owner. Empty for all other games. No file keeps it.</summary>
    public IReadOnlyList<Moved> CaughtUp => _caughtUp;

    /// <summary>
    /// Edition 2: smiths work for the guilds and no longer in the industry that makes their goods. See <see cref="LetHeirsCome"/> for who gets what.
    /// </summary>
    private void LetSmithsMove() => LetHeirsCome(building => building.Crafts is not null);

    /// <summary>
    /// Edition 3: temples consecrate no weapons any more, and the guild of the mages has an Enchanter instead. Whoever could consecrate gets
    /// the Enchanter with as many steps. What squads carry already stays as it is.
    /// </summary>
    private void LetEnchantersCome()
    {
        LetHeirsCome(building => building.Enchants > 0);

        // Any workshop is enough for an Enchanter, but only weapons are for everybody. So whoever has none gets that one, and not the cheapest.
        BuildingDef? weaponsmith = Content.Buildings.Values.Where(building => building is { Crafts.Weapon: > 0, After: null }).OrderBy(building => building.Id, StringComparer.Ordinal).FirstOrDefault();
        foreach (Site site in State.Sites.Concat(State.Players.SelectMany(player => player.Knowledge.Sites).Select(seen => seen.Site)))
        {
            BuildingDef[] all = [.. site.Buildings.Concat(OrderedAt(site)).Where(Content.Buildings.ContainsKey).Select(id => Content.Buildings[id])];
            if (weaponsmith is not null && Array.Exists(all, building => building.Enchants > 0) && !Array.Exists(all, building => building.Crafts is not null))
            {
                int place = site.Buildings.FindIndex(id => Content.Buildings.TryGetValue(id, out BuildingDef? building) && building.Enchants > 0);
                site.Buildings.Insert(place < 0 ? site.Buildings.Count : place, weaponsmith.Id);
                Tell(site, [weaponsmith.Id]);
            }
        }
    }

    /// <summary>
    /// Whoever has the older buildings gets the new ones that they stand for, and keeps the old ones for what followers make there. Nobody
    /// pays for it, and whatever was under way still is. A village has no guilds, so what it could do goes to the largest town
    /// of the same owner, if that could do nothing of the kind itself.
    /// </summary>
    /// <param name="isMeant">Which of the new ones. The others belong to another edition, and a game that knows it already has them.</param>
    private void LetHeirsCome(Predicate<BuildingDef> isMeant)
    {
        // No player knows what is under way elsewhere, but they remember what stands there.
        foreach (Site seen in State.Players.SelectMany(player => player.Knowledge.Sites).Select(seen => seen.Site).Where(HasGuilds))
        {
            Take(seen, seen, isMeant);
        }

        foreach (Site town in State.Sites.Where(HasGuilds))
        {
            TellAll(town, Take(town, town, isMeant));
        }

        foreach (IGrouping<int, Site> villages in State.Sites.Where(site => site.Owner != Player.Nobody && !HasGuilds(site)).GroupBy(site => site.Owner))
        {
            Site? largest = State.Sites.Where(site => site.Owner == villages.Key && HasGuilds(site))
                .OrderByDescending(site => PlaceOf(site).Ceiling).ThenByDescending(site => site.Buildings.Count).ThenBy(site => site.Id, StringComparer.Ordinal).FirstOrDefault();
            Site? best = villages.Where(village => HeirsOf(village.Buildings, isMeant).Concat(HeirsOf(OrderedAt(village), isMeant)).Any())
                .OrderByDescending(village => HeirsOf(village.Buildings, isMeant).Count()).ThenByDescending(village => HeirsOf(OrderedAt(village), isMeant).Count())
                .ThenBy(village => village.Id, StringComparer.Ordinal).FirstOrDefault();
            if (largest is not null && best is not null && !HeirsOf(largest.Buildings, isMeant).Concat(HeirsOf(OrderedAt(largest), isMeant)).Any())
            {
                TellAll(largest, Take(largest, best, isMeant));
            }
        }

        bool HasGuilds(Site site) => Content.Places.TryGetValue(site.Place, out PlaceDef? place) && place.HasGuilds;

        void TellAll(Site town, IEnumerable<(string Building, bool IsUnderWay)> gains) =>
            _caughtUp.AddRange(gains.Select(gain => new Moved(town.Owner, town.Id, gain.Building, gain.IsUnderWay)));
    }

    /// <summary>Whoever opens the game hears of these buildings. What players only remember of other places is no news.</summary>
    private void Tell(Site site, IEnumerable<string> buildings)
    {
        if (State.Sites.Contains(site))
        {
            _caughtUp.AddRange(buildings.Select(building => new Moved(site.Owner, site.Id, building, IsUnderWay: false)));
        }
    }

    /// <summary>What these buildings stand for as well. Nobody has checked them yet, so some of them may not exist.</summary>
    /// <param name="isMeant">See <see cref="LetHeirsCome"/>.</param>
    private IEnumerable<string> HeirsOf(IEnumerable<string> buildings, Predicate<BuildingDef> isMeant) =>
        buildings.SelectMany(id => Content.Buildings.TryGetValue(id, out BuildingDef? building) ? building.Becomes ?? [] : [])
            .Where(id => Content.Buildings.TryGetValue(id, out BuildingDef? heir) && isMeant(heir));

    private static IEnumerable<string> OrderedAt(Site site) => site.UnderWay.Select(work => work.Building).OfType<string>();

    /// <summary>Gives a town everything that the buildings of a place stand for as well, as far as it has none of it yet and has room for it.</summary>
    /// <param name="isMeant">See <see cref="LetHeirsCome"/>.</param>
    /// <returns>What it has got.</returns>
    private List<(string Building, bool IsUnderWay)> Take(Site town, Site place, Predicate<BuildingDef> isMeant)
    {
        List<(string Building, bool IsUnderWay)> gains = [];
        foreach (string old in place.Buildings.ToArray())
        {
            // The list begins with the oldest, and these are as old as what they come from.
            int next = town.Buildings.IndexOf(old) is >= 0 and int there ? there + 1 : town.Buildings.Count;
            foreach (string id in HeirsOf([old], isMeant).Where(IsNew).ToArray())
            {
                town.Buildings.Insert(next++, id);
                gains.Add((id, IsUnderWay: false));
            }
        }

        foreach (Construction work in place.UnderWay.Where(work => work.Building is not null).ToArray())
        {
            foreach (string id in HeirsOf([work.Building!], isMeant).Where(IsNew).ToArray())
            {
                town.UnderWay.Add(work with { Building = id, Paid = 0 });
                gains.Add((id, IsUnderWay: true));
            }
        }

        return gains;

        bool IsNew(string id) => !town.Buildings.Contains(id) && !OrderedAt(town).Contains(id)
            && Content.Buildings.TryGetValue(id, out BuildingDef? building) && Content.Places.TryGetValue(town.Place, out PlaceDef? where) && where.HasRoomFor(building);
    }
}
