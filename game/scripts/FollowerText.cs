using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What the player reads about followers: who they are, where they go, and who decides that. In as few words as possible.</summary>
internal static class FollowerText
{
    /// <summary>On the switch, which is on or off for the whole realm.</summary>
    public const string Switch = "Followers go by themselves, in all your places";

    public const string AboutSwitch = "On: at the end of your turn, followers with nothing to do find work, or go on guard.\n"
        + "Off: they wait until you send them.\nThis holds for all your places, not only for this one.";

    /// <summary>Who lives at a place of the player and defends it, and where they go.</summary>
    public static string About(PlayerView campaign, Site place)
    {
        int idle = campaign.IdleAt(place);
        int arriving = campaign.ArrivingAt(place);
        string sent = place.Settled > 0 ? $", {place.Settled} of them sent by you" : string.Empty;
        string[] parts =
        [
            place.Followers == 0 ? "No followers live here." : $"Followers here: {place.Followers}{sent}. {(idle == place.Followers ? "None of them work." : idle == 0 ? "All of them work." : $"{idle} of them have nothing to do.")}",
            arriving > 0 ? $"On their way here: {arriving}." : string.Empty,
            HomeText.About(campaign, place),
            $"Guards: {place.Guards.Count} of {campaign.RoomAt(place)}.",
            NewGuards(campaign, place),
            place.Followers == 0 ? string.Empty : WhereTheyGo(campaign, place),
        ];
        return string.Join(' ', parts.Where(part => part.Length > 0));
    }

    /// <summary>The followers of the player who come to guard a place. Empty when there are none.</summary>
    public static string NewGuards(PlayerView campaign, Site place) => campaign.GuardsComingTo(place) is { Count: > 0 } guards
        ? $"On their way to stand guard: {EffectText.Squads(campaign.Content, guards)}." : string.Empty;

    /// <summary>Why nobody in a town joins a ruler. Null when they do.</summary>
    /// <param name="wouldBe">Whether they only would rule it.</param>
    public static string? WhyNobodyJoins(GameContent content, FactionDef people, FactionDef ruler, bool wouldBe = false) =>
        content.AttitudeOf(people.Faith, ruler.Faith) != Attitude.Hostile ? null
            : $"The people here follow {content.Faiths[people.Faith].Name}, against your {content.Faiths[ruler.Faith].Name}. So nobody {(wouldBe ? "would join" : "joins")} you.";

    /// <summary>What a town is still good for whose people do not join its ruler.</summary>
    public const string StillGoodFor = "They work and pay for you all the same, and you can build here.";

    /// <summary>For the top line: what fame does, where the new followers go, and what all of them do now. Never more than three lines.</summary>
    public static string AboutFame(PlayerView campaign, int player)
    {
        Site[] places = [.. campaign.State.Sites.Where(site => site.Owner == player)];
        bool hasVillage = Array.Exists(places, site => campaign.PlaceOf(site).Kind == PlaceKind.Village);
        int guards = places.Sum(site => site.Guards.Count);
        return $"Fame: every {campaign.Content.Rules.Followers.Fame} points bring you a new follower each turn.\n"
            + (hasVillage ? "They come to your villages. Every recruit takes one.\n" : "But they only come to villages, and you have none.\n")
            + $"Followers {places.Sum(site => site.Followers)}, at work {campaign.WorkOf(player).Sum(industry => industry.Workers)}, on guard {guards}, on their way {campaign.State.Journeys.Sum(journey => journey.Followers)}";
    }

    /// <summary>Where those go whom nobody has sent.</summary>
    private static string WhereTheyGo(PlayerView campaign, Site place)
    {
        int player = place.Owner;
        PlaceKind kind = campaign.PlaceOf(place).Kind;
        bool isByHand = campaign.State.Players[player].DirectsFollowers;
        bool hasTown = campaign.State.Sites.Exists(site => site.Owner == player && campaign.PlaceOf(site).Kind == PlaceKind.Town);
        string stay = $"The village keeps {campaign.Content.Rules.Followers.VillageKeeps} and all who work{(place.Settled > 0 ? " or were sent by you" : string.Empty)}.";
        return campaign.AttitudeAt(place, player) == Attitude.Hostile ? "Its people work here, but go nowhere for you."
            : kind switch
            {
                PlaceKind.Village when place.KeepsEveryone => "Nobody leaves this village.",
                PlaceKind.Village when isByHand => hasTown ? $"{stay} The others go to your closest town." : "The followers stay here, because you have no town.",
                PlaceKind.Village => $"{stay} The others go where there is work{(hasTown ? ", or to your closest town" : string.Empty)}.",
                _ when isByHand => "The followers wait until you send them.",
                PlaceKind.Town => "Those with nothing to do leave when your turn ends: first for work elsewhere"
                    + (campaign.GuardsFrom(place).Count > 0 ? ", then to stand guard where it is wanted." : ". Nobody here has learned to stand guard."),
                _ => "The followers stay here until you send them on.",
            };
    }
}
