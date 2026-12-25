using Covenant.Core.Campaigns;
using Covenant.Core.World;

namespace Covenant.Core.Definitions;

/// <summary>What the people of a culture look like under one faith, how they build, and what the land around their homes is like.</summary>
/// <param name="Dress">Null for a culture that says nothing about it.</param>
/// <param name="Shield">Null for those that the units have.</param>
/// <param name="Land">Colours by the ids of terrains. Null for land that looks as usual.</param>
public readonly record struct CultureStyle(BuildStyle Building, DressDef? Dress = null, ShieldShape? Shield = null, IReadOnlyDictionary<string, string>? Land = null);

/// <content>What cultures look like.</content>
public sealed partial record GameContent
{
    /// <summary>
    /// The first side of a culture that fits a faith, or the culture as it stands. A culture has few sides, and the loader has put them
    /// together already, so there is nothing here that would be worth remembering.
    /// </summary>
    /// <param name="culture">One that no pack provides builds and dresses like everybody.</param>
    /// <param name="faith">Null while it is open, and for somebody who has none.</param>
    public CultureStyle StyleOf(string culture, string? faith)
    {
        if (!Cultures.TryGetValue(culture, out CultureDef? own))
        {
            return default;
        }

        if (own.Sides is { } sides && faith is not null && Faiths.TryGetValue(faith, out FaithDef? known))
        {
            foreach (SideDef side in sides)
            {
                if (side.Fits(known))
                {
                    return new CultureStyle(new BuildStyle(side.Houses, side.Build), side.Dress, side.Shield, side.Land);
                }
            }
        }

        return new CultureStyle(new BuildStyle(own.Houses, own.Build), own.Dress, own.Shield, own.Land);
    }

    /// <summary>What the people of a faction look like, and how they build.</summary>
    public CultureStyle StyleOf(FactionDef faction) => StyleOf(faction.Culture, faction.Faith);

    /// <summary>How the land around the home of a faction differs from the usual one. Null if it does not.</summary>
    public LandTint? LandAround(FactionDef faction) => LandTint.Of(Terrains.Values, StyleOf(faction).Land);

    /// <summary>What a place and its people look like: like those who have built it, whoever rules there now.</summary>
    public CultureStyle StyleOf(Site site) => site.BuiltBy is { } builders && Cultures.ContainsKey(builders.Culture) ? StyleOf(builders.Culture, builders.Faith) : new CultureStyle(site.Houses);
}
