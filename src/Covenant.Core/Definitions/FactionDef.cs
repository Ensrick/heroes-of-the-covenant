namespace Covenant.Core.Definitions;

/// <summary>
/// A force behind the faiths. Elements come in opposed pairs. Like everything that makes up a faction they
/// are data: no code may list them or assume how many there are.
/// </summary>
public sealed record ElementDef(string Id, string Name, string Opposes, string Color);

/// <summary>What two elements mean together, in either order. The same element twice is a pure faith.</summary>
/// <param name="StartingArmy">Empty for a faith that cannot be played yet.</param>
public sealed record FaithDef(string Id, string Name, IReadOnlyList<string> Elements, IReadOnlyList<SquadSpec> StartingArmy)
{
    public bool Joins(string one, string other) =>
        (Elements[0] == one && Elements[1] == other) || (Elements[0] == other && Elements[1] == one);
}

/// <param name="Races">Races that fit this culture.</param>
public sealed record CultureDef(string Id, string Name, IReadOnlyList<string> Races);

public sealed record RaceDef(string Id, string Name);

/// <summary>Who a player is: a faith, a culture and three picks of a race. It never changes during a campaign.</summary>
/// <param name="Color">Colour on the map and in battles as RRGGBB.</param>
/// <param name="Races">
/// The picks in the order they were made, repeats included. Never sort them: the first one leads. It sets
/// the theme of the faction, even when the other two outnumber it.
/// </param>
public sealed record FactionDef(string Id, string Name, string Color, string Faith, string Culture, IReadOnlyList<string> Races)
{
    public const int RacePicks = 3;

    public string LeadingRace => Races[0];

    /// <summary>How many different races there are among the picks.</summary>
    public int RaceCount => Races.Distinct(StringComparer.Ordinal).Count();

    public int PicksOf(string race) => Races.Count(pick => pick == race);

    /// <summary>Compares what was chosen. Name and colour do not count, and neither does the order of the second and third race.</summary>
    public bool IsSamePeopleAs(FactionDef other) =>
        Faith == other.Faith && Culture == other.Culture && LeadingRace == other.LeadingRace
            && Races.All(race => PicksOf(race) == other.PicksOf(race));
}
