using System.Collections.Frozen;

namespace Covenant.Core.Definitions;

/// <content>
/// Races that a pack once had and that have joined others, see <see cref="RaceDef.Joined"/>. What was made while they were still there, like
/// a saved game, a map or a remembered choice, goes on with the race that they belong to now. Nobody else ever sees them.
/// </content>
public sealed partial record GameContent
{
    /// <summary>
    /// Every race that has joined another one, by its id. None of them is in <see cref="Races"/>, so whoever counts, lists or draws races
    /// need not know that they exist.
    /// </summary>
    public FrozenDictionary<string, RaceDef> JoinedRaces { get; init; } = FrozenDictionary<string, RaceDef>.Empty;

    /// <summary>The race that somebody of this one belongs to now. Everybody who has joined nobody stays who they are, also an unknown one.</summary>
    public string RaceNow(string race) => JoinedRaces.TryGetValue(race, out RaceDef? old) ? old.Joined! : race;

    /// <summary>
    /// The same faction with the races of today. Every pick stays in its place, so whoever led still leads. Two races that have joined
    /// the same one count as the same pick from then on.
    /// </summary>
    /// <returns>The very same faction if nobody of it has joined anybody.</returns>
    public FactionDef PeopleNow(FactionDef faction) =>
        faction.Races.Any(JoinedRaces.ContainsKey) ? faction with { Races = [.. faction.Races.Select(RaceNow)] } : faction;

    /// <summary>
    /// The same for a choice with which no game has begun yet, like that of a map or a ready-made faction. A game that runs has the new race
    /// everywhere, but nobody begins one with a race that is not there under their faith and in their culture. So whoever has its place comes
    /// instead, see <see cref="RaceIn(FaithDef, CultureDef, string)"/>, just as for what a player has chosen before.
    /// </summary>
    /// <returns>The very same faction if nobody of it has joined anybody.</returns>
    public FactionDef ChoiceNow(FactionDef faction)
    {
        if (!Faiths.TryGetValue(faction.Faith, out FaithDef? faith) || !Cultures.TryGetValue(faction.Culture, out CultureDef? culture) || !faction.Races.Any(JoinedRaces.ContainsKey))
        {
            return PeopleNow(faction);
        }

        return faction with { Races = [.. faction.Races.Select(race => JoinedRaces.ContainsKey(race) ? RaceIn(faith, culture, race) : race)] };
    }

    /// <summary>
    /// The unit that somebody is now whose race has joined another one: the version that the new race has of the same type, in the form for
    /// their people. What the old form was called does not matter. Everybody else stays who they are, and so does whoever cannot be read
    /// like that, for the checks to find.
    /// </summary>
    /// <param name="people">
    /// The factions, in this order, that can decide about the form. The first one with the old race does, so they still have to name it.
    /// Without any it is the usual version, as for everybody who serves nobody.
    /// </param>
    public string UnitNow(string unit, IEnumerable<FactionDef> people)
    {
        if (JoinedRaces.Count == 0 || Units.ContainsKey(unit))
        {
            return unit;
        }

        // The record of the old race has no traits any more, so it cannot say what its versions were called.
        (string race, string type, string id) = JoinedRaces.Keys
            .SelectMany(_ => Units.Values.Where(type => type.Conventional && type.Id == type.Type), (race, type) => (race, type.Id, Id: $"{race}-{type.Id[(type.Id.IndexOf(':') + 1)..]}"))
            .Where(old => unit == old.Id || unit.StartsWith($"{old.Id}-", StringComparison.Ordinal)).OrderByDescending(old => old.Id.Length).FirstOrDefault();
        return id is null ? unit : VersionOf(RaceNow(race), type, people.FirstOrDefault(faction => faction.Races.Contains(race))).Id;
    }

    /// <summary>The same for the squads that an event brings. Those of a player are led on like their troops, and creatures serve nobody.</summary>
    /// <param name="people">Those of all players, in their order.</param>
    /// <returns>The very same event if nothing changes.</returns>
    public MapEvent EventNow(MapEvent planned, IReadOnlyList<FactionDef> people)
    {
        IEnumerable<FactionDef> first = planned.When.Player is { } player && player >= 0 && player < people.Count ? [people[player]] : [];
        EventEffect then = planned.Then with
        {
            Troops = SquadsNow(planned.Then.Troops, [.. first, .. people]),
            Creatures = SquadsNow(planned.Then.Creatures, []),
        };
        return then == planned.Then ? planned : planned with { Then = then };
    }

    /// <returns>The very same list if nothing changes.</returns>
    public IReadOnlyList<SquadSpec>? SquadsNow(IReadOnlyList<SquadSpec>? squads, IReadOnlyList<FactionDef> people)
    {
        SquadSpec[] now = [.. (squads ?? []).Select(squad => squad with { Unit = UnitNow(squad.Unit, people) })];
        return squads is null || now.SequenceEqual(squads) ? squads : now;
    }
}
