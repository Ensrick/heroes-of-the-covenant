using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>What happens in a running game when a race of its content has joined another one, see <see cref="RaceDef.Joined"/>.</content>
public sealed partial class Campaign
{
    /// <summary>Those who are somebody else than in the file. <see cref="FitSquads"/> gives them the figures that they have now.</summary>
    private readonly HashSet<Squad> _joined = [];

    /// <summary>
    /// For games that were just read from a file: whoever is of a race that has joined another one belongs to that one from now on, with the
    /// faction, every squad and whatever players remember of them. It must not trust anything in the file, because nobody has checked it
    /// yet. A pack can join races at any time, so this happens whenever a game is opened, and the second time there is nothing left to do.
    /// </summary>
    /// <remarks>
    /// Nobody can tell from which town the squads of an army came if its people have the faith of their ruler and another culture, because a
    /// squad only remembers another faith. They get the form of their ruler, if the ruler has the old race too. Guards get that of the town.
    /// </remarks>
    public void JoinRaces()
    {
        if (Content.JoinedRaces.Count == 0)
        {
            return;
        }

        // Who somebody is now follows from the races that everybody had until now, so all of that comes first.
        FactionDef[] players = [.. State.Players.Select(player => player.Faction)];
        FactionDef[] everybody = [.. State.Sites.Select(site => site.People).OfType<FactionDef>(), .. players];
        (Squad Squad, string Unit)[] squads = [.. AllSquads().Select(all => (all.Squad, Content.UnitNow(all.Squad.Unit, PeopleBehind(all.Squad, all.Owner, all.Site)))).Where(all => all.Item2 != all.Squad.Unit)];
        (Journey Journey, string Guard)[] guards = [.. State.Journeys.Where(journey => journey.Guard is not null).Select(journey => (journey, Content.UnitNow(journey.Guard!, PeopleOnTheWay(journey))))];
        MapEvent[] events = [.. State.Events.Select(planned => Content.EventNow(planned, players))];

        foreach ((Squad squad, string unit) in squads)
        {
            squad.Unit = unit;
            _joined.Add(squad);
        }

        foreach ((Journey journey, string guard) in guards)
        {
            journey.Guard = guard;
        }

        State.Events.Clear();
        State.Events.AddRange(events);
        foreach (Player player in State.Players)
        {
            player.Faction = Content.PeopleNow(player.Faction);
        }

        foreach (Site site in State.Sites.Concat(Remembered()))
        {
            site.People = site.People is { } people ? Content.PeopleNow(people) : null;
        }

        // A story stays in the words in which it was told. But it also has the ids of captives, and no id in a game may be an old one.
        foreach (List<ChronicleEntry> entries in State.Players.Select(player => player.Chronicle.Entries))
        {
            for (int number = 0; number < entries.Count; number++)
            {
                if (entries[number].Ids is { } ids && !ids.All(Content.Units.ContainsKey))
                {
                    entries[number] = entries[number] with { Ids = [.. ids.Select(id => Content.UnitNow(id, []))] };
                }
            }
        }

        // A guard is one of the people of its place, before anybody else. Whoever has the faith of the squad comes before all others.
        IEnumerable<FactionDef> PeopleBehind(Squad squad, int owner, Site? site)
        {
            FactionDef? ruler = RulerOf(owner);
            string? faith = squad.Faith ?? ruler?.Faith;
            return Known([site?.People, ruler, .. ruler is null ? [] : everybody]).OrderBy(faction => faction.Faith == faith ? 0 : 1);
        }

        // Followers only become guards when they arrive. The place there trains them, or else the one that they come from.
        IEnumerable<FactionDef> PeopleOnTheWay(Journey journey) =>
            Known([State.Sites.Find(site => site.Id == journey.To)?.People, State.Sites.Find(site => site.Id == journey.From)?.People, RulerOf(journey.Owner), .. everybody]);

        FactionDef? RulerOf(int owner) => owner >= 0 && owner < players.Length ? players[owner] : null;

        static IEnumerable<FactionDef> Known(IEnumerable<FactionDef?> people) => people.OfType<FactionDef>();
    }

    /// <summary>The places of others as the players remember them.</summary>
    private IEnumerable<Site> Remembered() => State.Players.SelectMany(player => player.Knowledge.Sites).Select(seen => seen.Site);

    /// <summary>
    /// Every squad that lives, every champion who has fallen, and every squad that a player remembers, with its side and for a guard its
    /// place. Whoever adds something where squads can be adds it here, so that they are not forgotten when a saved game is opened with
    /// other content.
    /// </summary>
    private IEnumerable<(Squad Squad, int Owner, Site? Site)> AllSquads()
    {
        IEnumerable<Army> armies = State.Armies.Concat(State.Players.SelectMany(player => player.Knowledge.Armies));
        IEnumerable<Site> sites = State.Sites.Concat(Remembered());
        return
        [
            .. armies.SelectMany(army => army.Squads, (army, squad) => (squad, army.Owner, (Site?)null)),
            .. sites.SelectMany(site => site.Defenders(), (site, squad) => (squad, site.Owner, site)),
            .. State.Players.Index().SelectMany(player => player.Item.Fallen, (player, fallen) => (fallen.Hero, player.Index, (Site?)null)),
            .. State.Travellers.SelectMany(traveller => traveller.Squads, (_, squad) => (squad, Player.Nobody, (Site?)null)),
        ];
    }
}
