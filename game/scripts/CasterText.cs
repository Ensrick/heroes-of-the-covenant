using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says in words where somebody who casts has their spells from, and what would teach them more.</summary>
internal static class CasterText
{
    private const string Homeless = "The first town of yours where they end a turn teaches them more, and only that one";

    /// <summary>A line for the explanation of a squad of the player. Empty for everybody who casts nothing.</summary>
    public static string Learned(PlayerView campaign, Squad squad)
    {
        if (campaign.Content.Units[squad.Unit].Mana == 0)
        {
            return string.Empty;
        }

        string known = Known(campaign, campaign.SpellsOf(campaign.Viewer, squad));
        return squad.HomeTown is null ? $"\n{known}. {Homeless}"
            : campaign.HomeOf(squad) is { } home && home.Owner == campaign.Viewer ? $"\n{known}, from {home.Name}, and learns what you build there"
            : $"\n{known}, and forgets none, but {campaign.HomeOf(squad)?.Name ?? "the town that taught them"} is not yours any more";
    }

    /// <summary>The same for somebody whom the player can recruit at a place: what they would know there, and with how much mana.</summary>
    public static string OfRecruit(PlayerView campaign, Site place, UnitDef unit, int level)
    {
        if (unit.Mana == 0)
        {
            return string.Empty;
        }

        string known = Known(campaign, campaign.SpellsForNewcomersAt(place));
        return campaign.PlaceOf(place).HasGuilds ? $"\n{known} here with {campaign.ManaForNewcomersAt(place, unit, level)} mana, and learns what you build in {place.Name}" : $"\n{known}. {Homeless}";
    }

    /// <summary>Like "Knows 3 of 6 spells". A faith of a pack can have none at all.</summary>
    private static string Known(PlayerView campaign, IReadOnlyList<SpellDef> spells) =>
        $"Knows {spells.Count} of {campaign.Content.SpellsOf(campaign.State.Players[campaign.Viewer].Faction.Faith).Count} spells";
}
