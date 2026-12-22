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

    /// <summary>Fields around a windmill.</summary>
    Fields,

    /// <summary>Beasts behind a fence.</summary>
    Pasture,

    /// <summary>Huts and boats.</summary>
    Fishery,

    /// <summary>Rows of vines.</summary>
    Vineyard,

    /// <summary>A hole in the rock, with a cart in front of it.</summary>
    Mine,

    /// <summary>Broken walls and half a tower.</summary>
    Ruins,

    /// <summary>Dense wood with a dark hollow.</summary>
    Thicket,

    /// <summary>A ring of huge stones.</summary>
    Stones,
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
