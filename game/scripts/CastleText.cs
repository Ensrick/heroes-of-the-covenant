using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What the player reads about a castle whose lord lives in peace. The rules are in docs/design/world.md, "Castles".</summary>
internal static class CastleText
{
    /// <summary>For the panel: that nobody can attack it, and what its lord still wants. Empty for all other places.</summary>
    public static string About(PlayerView campaign, Site site)
    {
        if (!campaign.IsAtPeace(site))
        {
            return string.Empty;
        }

        IReadOnlyList<Wish> wishes = campaign.WishesOf(site, campaign.Viewer);
        return wishes.Count == 0 ? "Its lord lives in peace and asks for nothing."
            : $"Its lord lives in peace, and joins you with the whole castle once the land around it is safe. {Done(wishes)}\n{Left(campaign, wishes)}";
    }

    /// <summary>For the note at the mouse.</summary>
    public static string Brief(PlayerView campaign, Site site) => Done(campaign.WishesOf(site, campaign.Viewer));

    /// <summary>What there is to do, in one sentence: "Still to do: beat those in Wolf den, and take Village."</summary>
    public static string Left(PlayerView campaign, IReadOnlyList<Wish> wishes)
    {
        string[] parts = [.. new[] { ("beat those in", Names(isLair: true)), ("take", Names(isLair: false)) }.Where(part => part.Item2.Length > 0).Select(part => $"{part.Item1} {part.Item2}")];
        return parts.Length == 0 ? string.Empty : $"Still to do: {string.Join(", and ", parts)}.";

        string Names(bool isLair) => string.Join(", ", wishes
            .Where(wish => !wish.IsDone && campaign.PlaceOf(wish.Place).Kind == PlaceKind.Lair == isLair)
            .GroupBy(wish => wish.Place.Name).Select(same => same.Count() == 1 ? same.Key : $"{same.Key} ({same.Count()})"));
    }

    /// <summary>"2 of 5 done."</summary>
    public static string Done(IReadOnlyList<Wish> wishes) => $"{wishes.Count(wish => wish.IsDone)} of {wishes.Count} done.";
}
