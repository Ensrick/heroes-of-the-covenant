using Covenant.Core.Campaigns;

namespace Covenant.Game;

/// <summary>What the player hears of their followers on the way. Followers of others are none of their business.</summary>
internal static class FollowerNews
{
    /// <summary>
    /// A sentence for everyone who fled, went on or was lost, in the order in which it happened, one for all who arrived to live
    /// somewhere, and one for all new guards, place by place. Whatever happened to the followers of others is left out.
    /// </summary>
    public static IEnumerable<string> Describe(GameSession session, IEnumerable<CampaignEvent> events)
    {
        FollowerEvent[] heard = [.. events.OfType<FollowerEvent>().Where(news => news.Player == session.HumanPlayer)];
        foreach (FollowerEvent news in heard)
        {
            string? sentence = news switch
            {
                FollowersFled { To: { } refuge } fled => $"Fled from {NameOf(fled.From)}: {Count(fled.Followers)}, who {(fled.Followers == 1 ? "reaches" : "reach")} {NameOf(refuge)} on turn {fled.Arrives}.",
                FollowersFled fled => $"Fled from {NameOf(fled.From)}: {Count(fled.Followers)}, with no town or village of yours left to go to.",
                FollowersWentOn wentOn => $"{NameOf(wentOn.Lost)} is no longer yours, so {Count(wentOn.Followers)} on the way there {(wentOn.Followers == 1 ? "goes" : "go")} on to {NameOf(wentOn.To)}, "
                    + $"which they reach on turn {wentOn.Arrives}.",

                // They only go on to a town, so villages can be left.
                FollowersLost lost => $"Lost on the way to {NameOf(lost.To)}: {Count(lost.Followers)}, with no town of yours left to go to.",
                HungerStruck hungry => $"Hunger: there was no gold for {hungry.Hunger.Missing} of the {hungry.Hunger.Needed} food that your people need. {WhatHungerDid(hungry)}",
                _ => null,
            };
            if (sentence is not null)
            {
                yield return sentence;
            }
        }

        // Each of them fits into a row of the list at the left.
        FollowersArrived[] arrived = [.. heard.OfType<FollowersArrived>()];
        if (Places(arrived.Where(arrival => arrival.Guard is null)) is { Length: > 0 } living)
        {
            yield return $"Arrived: {living}.";
        }

        if (Places(arrived.Where(arrival => arrival.Guard is not null)) is { Length: > 0 } guarding)
        {
            yield return $"New guards: {guarding}.";
        }

        // Whoever comes or goes knows their places, even those that their side has lost since.
        string NameOf(string site) => session.View.State.Sites.Find(known => known.Id == site)?.Name ?? "a place";

        // Like "3 at Capital, 1 at Town", in the order in which they arrived.
        string Places(IEnumerable<FollowersArrived> arrivals) =>
            string.Join(", ", arrivals.GroupBy(arrival => arrival.Site).Select(place => $"{place.Sum(arrival => arrival.Followers)} at {NameOf(place.Key)}"));
    }

    /// <summary>Like "3 followers left, 1 follower starved, 4 squads lost health."</summary>
    private static string WhatHungerDid(HungerStruck hungry)
    {
        (int Number, string Text)[] all =
        [
            (hungry.Left, $"{Count(hungry.Left)} left"),
            (hungry.Starved, $"{Count(hungry.Starved)} starved"),
            (hungry.Weakened, $"{hungry.Weakened} {(hungry.Weakened == 1 ? "squad" : "squads")} lost health"),
        ];
        string text = string.Join(", ", all.Where(entry => entry.Number > 0).Select(entry => entry.Text));
        return text.Length > 0 ? $"{text}." : "Everybody has stayed so far.";
    }

    /// <summary>Like "1 follower" or "3 followers".</summary>
    private static string Count(int followers) => followers == 1 ? "1 follower" : $"{followers} followers";
}
