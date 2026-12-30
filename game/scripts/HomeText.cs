using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>
/// What the player reads about those who defend a place: the people who live there, guards and an army. The rules are in
/// docs/design/settlements.md, "Home defence". In as few words as possible.
/// </summary>
internal static class HomeText
{
    /// <summary>For the sign on the panel of a place. The player knows how much room there is at their own places, and at all others only who stands there.</summary>
    /// <param name="isCrowded">Whether large text leaves room for a single number only. The explanation still says who they are.</param>
    public static string Short(PlayerView campaign, Site site, bool isCrowded)
    {
        bool isLair = campaign.PlaceOf(site).Kind == PlaceKind.Lair;
        if (site.Owner == campaign.Viewer && !isLair)
        {
            string guards = $"{site.Guards.Count} of {campaign.RoomAt(site)}";
            return !HasHome(campaign, site) ? guards : isCrowded ? Defenders(site.Defenders().Count) : $"Home defence {Present(campaign, site)}, guards {guards}";
        }

        List<Squad> defenders = site.Defenders();
        string strength = $"strength {campaign.StrengthOf(defenders)}";
        return isLair || defenders.Count == 0 || isCrowded ? strength : $"{Defenders(defenders.Count)}, {strength}";
    }

    /// <summary>For the explanation of that sign: who they are, how strong, and what else can come.</summary>
    public static string Explain(PlayerView campaign, Site site)
    {
        PlaceDef place = campaign.PlaceOf(site);
        bool isOurs = site.Owner == campaign.Viewer;
        bool hasHome = isOurs && HasHome(campaign, site);
        string rooms = EffectText.Rooms(campaign.RoomAt(site));
        (bool IsPresent, string Text)[] lines =
        [
            (site.Home.Count > 0, $"Home defence: {EffectText.Squads(site.Home.Select(squad => campaign.TitleOf(squad, site.Owner, site)))}.{(isOurs ? " They defend this place for free." : string.Empty)}"),
            (hasHome && campaign.HomeIsBackOn(site) is not null, WhoIsMissing(campaign, site)),
            (site.Riders.Count > 0, $"Riders: {EffectText.Squads(site.Riders.Select(squad => campaign.TitleOf(squad, site.Owner, site)))}."),
            (true, (site.Guards.Count == 0 ? "No guards." : $"Guards: {EffectText.Squads(site.Guards.Select(squad => campaign.TitleOf(squad, site.Owner, site)))}.")
                + (place.Kind == PlaceKind.Lair || site.Owner == Player.Nobody ? string.Empty : $" Room for {rooms}.")),
            (site.Defenders().Count > 0, $"Strength {campaign.StrengthOf(site.Defenders())}."),
            (site.Owner == Player.Nobody && place.Kind != PlaceKind.Lair, $"Whoever takes it has room for {rooms} of guards{(place.Home is { Count: > 0 } home ? $", and gets a home defence of {home.Count}: the first after {campaign.Content.Rules.Garrisons.HomeNewOwner} turns" : string.Empty)}."),
            (site.Home.Count > 0 && campaign.Content.Rules.Garrisons.HomeLevelTurns > 0, $"Every {campaign.Content.Rules.Garrisons.HomeLevelTurns} turns home defence gains a level."),
        ];
        return string.Join('\n', lines.Where(line => line.IsPresent).Select(line => line.Text));
    }

    /// <summary>For the words above the guards of a place of the player. Empty where nobody defends their home.</summary>
    public static string About(PlayerView campaign, Site site) => !HasHome(campaign, site) ? string.Empty
        : campaign.HomeIsBackOn(site) is null ? $"Home defence: {EffectText.Rooms(site.Home.Count)} for free. Guards come on top."
        : WhoIsMissing(campaign, site);

    /// <summary>After a conquest: how long the player has to hold a place alone. Empty where nobody will defend it, or somebody does already.</summary>
    public static string AfterConquest(PlayerView campaign, Site site) => !HasHome(campaign, site) || site.Home.Count > 0 || campaign.HomeIsBackOn(site) is not { } turn ? string.Empty
        : $"Nobody defends it yet: home defence comes from turn {turn} on, one squad after the other.";

    /// <summary>For the note at the mouse: whose army it is, or who holds the place there, and how many defend it.</summary>
    /// <param name="name">What they are called, or null if nobody says so.</param>
    /// <param name="isArmy">Whether that is an army, which stands beside those who defend the place.</param>
    /// <param name="isBrief">Whether the name says enough: of a lair, as on its panel, and wherever large text leaves no room for more.</param>
    public static string Who(string? name, bool isArmy, int defenders, bool isBrief) =>
        name is null ? Defenders(defenders) : defenders == 0 || isBrief ? name : $"{name}{(isArmy ? " and " : ", ")}{Defenders(defenders)}";

    /// <summary>For a kind of place, whoever holds it.</summary>
    public static string Of(GameContent content, PlaceDef place) =>
        $"Home defence of its people: {EffectText.Squads(content, place.Home ?? [])}";

    private static bool HasHome(PlayerView campaign, Site site) => campaign.HomeOf(site).Count > 0;

    private static string WhoIsMissing(PlayerView campaign, Site site) =>
        $"Home defence: {Present(campaign, site)} squads. The next one comes on turn {campaign.HomeIsBackOn(site)}.";

    /// <summary>One number while everybody is there, or else how many of them.</summary>
    private static string Present(PlayerView campaign, Site site)
    {
        int all = campaign.HomeOf(site).Count;
        return site.Home.Count >= all ? $"{site.Home.Count}" : $"{site.Home.Count} of {all}";
    }

    private static string Defenders(int count) => count == 1 ? "1 defender" : $"{count} defenders";
}
