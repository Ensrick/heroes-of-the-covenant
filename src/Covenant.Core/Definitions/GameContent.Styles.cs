using Covenant.Core.Campaigns;

namespace Covenant.Core.Definitions;

/// <summary>What the people of a culture look like under one faith, and how they build.</summary>
/// <param name="Dress">Null for a culture that says nothing about it.</param>
/// <param name="Shield">Null for those that the units have.</param>
public readonly record struct CultureStyle(BuildStyle Building, DressDef? Dress = null, ShieldShape? Shield = null);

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
                    return new CultureStyle(new BuildStyle(side.Houses, side.Build), side.Dress, side.Shield);
                }
            }
        }

        return new CultureStyle(new BuildStyle(own.Houses, own.Build), own.Dress, own.Shield);
    }

    /// <summary>What the people of a faction look like, and how they build.</summary>
    public CultureStyle StyleOf(FactionDef faction) => StyleOf(faction.Culture, faction.Faith);

    /// <summary>What a place and its people look like: like those who have built it, whoever rules there now.</summary>
    public CultureStyle StyleOf(Site site) => site.BuiltBy is { } builders && Cultures.ContainsKey(builders.Culture) ? StyleOf(builders.Culture, builders.Faith) : new CultureStyle(site.Houses);
}
