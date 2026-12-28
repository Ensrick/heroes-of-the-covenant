using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>
/// Everybody who casts comes from one town, once and for good, and learns what stands there, whenever it is built and wherever they are.
/// What they have learned stays theirs, also when the town falls or somebody damages it.
/// </content>
public sealed partial class Campaign
{
    /// <summary>A squad comes from a town of its side from now on, and learns what stands there. Nothing happens if it casts nothing, or has a town already.</summary>
    /// <param name="place">Where it joined, or where it stands. Only a town with guilds teaches anybody.</param>
    private void Adopt(Squad squad, int owner, Site place)
    {
        if (squad.HomeTown is null && Content.Units[squad.Unit].Mana > 0 && place.Owner == owner && owner != Player.Nobody && PlaceOf(place).HasGuilds)
        {
            squad.HomeTown = place.Id;
            Teach(owner, squad);
        }
    }

    /// <summary>Somebody learns what has been built in their town since they last did.</summary>
    private void Teach(int owner, Squad squad) => squad.Taught.AddRange(LessonsFor(owner, squad));

    /// <summary>
    /// At the end of a player's turn, whoever has joined on the road, was freed or came with a start takes the town in which they stand.
    /// </summary>
    private void AdoptStrangers(int player)
    {
        foreach (Site town in State.Sites.Where(site => site.Owner == player && PlaceOf(site).HasGuilds))
        {
            foreach (Squad squad in (ArmyAt(town.Position)?.Squads ?? []).Concat(town.Defenders()))
            {
                Adopt(squad, player, town);
            }
        }
    }

    /// <summary>When a player's turn begins, all who cast learn what is ready since then, before their mana comes back.</summary>
    private void TeachEveryone(int player)
    {
        foreach (Squad squad in State.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads).Concat(State.Sites.Where(site => site.Owner == player).SelectMany(site => site.Defenders())))
        {
            Teach(player, squad);
        }
    }

    /// <summary>
    /// Edition 4: until then every library and every tower was there for all who cast in a realm. They keep all of it, and come from the
    /// town in which their side began. If somebody else has it now, that is the first town that their side still holds.
    /// </summary>
    private void LetTownsTeach()
    {
        for (int player = 0; player < State.Players.Count; player++)
        {
            Site[] places = [.. State.Sites.Where(site => site.Owner == player)];
            string[] taught = [.. places.SelectMany(site => site.Buildings).Distinct().Where(id => Content.Buildings.TryGetValue(id, out BuildingDef? building) && Content.Teaches(building))];
            Site[] towns = [.. places.Where(site => Content.Places.TryGetValue(site.Place, out PlaceDef? place) && place.HasGuilds)];
            Site? home = Array.Find(towns, town => player < State.Starts.Count && town.Position == State.Starts[player]) ?? towns.FirstOrDefault();
            IEnumerable<Squad> everybody = State.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads)
                .Concat(places.SelectMany(site => site.Defenders())).Concat(State.Players[player].Fallen.Select(entry => entry.Hero));
            foreach (Squad squad in everybody.Where(squad => Content.Units.TryGetValue(squad.Unit, out UnitDef? unit) && unit.Mana > 0))
            {
                squad.HomeTown = home?.Id;
                squad.Taught.Clear();
                squad.Taught.AddRange(taught);
            }
        }
    }
}
