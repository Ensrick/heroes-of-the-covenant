using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says in words where somebody who casts has their spells from, and what would teach them more.</summary>
internal static class CasterText
{
    private const string Homeless = "The first town of yours where they end a turn teaches them more, and only that one";
    private const string HomelessInShort = "Needs a town to learn";

    /// <summary>A line for the explanation of a squad of the player. Empty for everybody who casts nothing.</summary>
    /// <param name="isShort">With the largest text there is room for a single line.</param>
    public static string Learned(PlayerView campaign, Squad squad, bool isShort)
    {
        if (campaign.Content.Units[squad.Unit].Mana == 0)
        {
            return string.Empty;
        }

        string known = Known(campaign, campaign.SpellsOf(campaign.Viewer, squad));
        Site? home = campaign.HomeOf(squad);
        return home is null ? OfHomeless(known, isShort)
            : home.Owner == campaign.Viewer ? isShort ? $"\n{known}. Learns in {home.Name}" : $"\n{known}, from {home.Name}, and learns what you build there"
            : isShort ? $"\n{known}. {home.Name} is lost" : $"\n{known} and forgets none, but learns no more, because {home.Name} is not yours now";
    }

    /// <summary>The same for somebody whom the player can recruit at a place: what they would know there, and with how much mana.</summary>
    public static string OfRecruit(PlayerView campaign, Site place, UnitDef unit, int level, bool isShort)
    {
        if (unit.Mana == 0)
        {
            return string.Empty;
        }

        string known = Known(campaign, campaign.SpellsForNewcomersAt(place));
        return campaign.PlaceOf(place).HasGuilds
            ? $"\n{known} here with {campaign.ManaForNewcomersAt(place, unit, level)} mana" + (isShort ? string.Empty : $", and learns what you build in {place.Name}")
            : OfHomeless(known, isShort);
    }

    private static string OfHomeless(string known, bool isShort) => $"\n{known}. {(isShort ? HomelessInShort : Homeless)}";

    /// <summary>Like "Knows 3 of 6 spells". A faith of a pack can have none at all.</summary>
    private static string Known(PlayerView campaign, IReadOnlyList<SpellDef> spells) =>
        $"Knows {spells.Count} of {campaign.Content.SpellsOf(campaign.State.Players[campaign.Viewer].Faction.Faith).Count} spells";
}
