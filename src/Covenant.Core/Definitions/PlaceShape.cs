namespace Covenant.Core.Definitions;

/// <summary>What a place looks like when the game draws it. No rule reads this.</summary>
public enum PlaceShape
{
    Cave,
    Camp,
    Mound,
    Fort,
    Village,
    Temple,
    Town,

    /// <summary>A larger town with a keep.</summary>
    Castle,
}

/// <summary>How a people builds when the game draws its villages and towns. No rule reads this.</summary>
public enum HouseShape
{
    /// <summary>Walls of plaster and stone, and steep roofs.</summary>
    Gabled,

    /// <summary>Long and low, of wood and turf, behind stakes.</summary>
    Longhouse,

    /// <summary>Round and thatched, behind a round wall.</summary>
    Roundhouse,
}
