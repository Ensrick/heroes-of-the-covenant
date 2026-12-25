using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What is being built, and how long it takes, in words.</summary>
internal static class ConstructionText
{
    /// <summary>How many letters fit beside each other in the list at the left.</summary>
    public const int LongestLine = 38;

    private const int MostLines = 3;

    public static string Turns(int turns) => turns == 1 ? "1 turn" : $"{turns} turns";

    /// <summary>What it takes to have something, like "75 gold, 3 turns".</summary>
    public static string CostOf(int price, int turns) => $"{EffectText.Gold(price)} gold, {Turns(turns)}";

    /// <summary>Like "2 turns left".</summary>
    public static string Left(int turns) => $"{Turns(turns)} left";

    /// <summary>The same for a building that is under way at a place. Null for every other one.</summary>
    public static string? LeftOf(PlayerView campaign, Site site, BuildingDef building) =>
        site.UnderWay.Find(work => work.Building == building.Id) is { } work ? Left(campaign.TurnsLeft(work)) : null;

    /// <summary>What a place will have or be once this is done.</summary>
    public static string NameOf(PlayerView campaign, Site site, Construction work) =>
        work.Building is { } building ? campaign.Content.Buildings[building].Name : campaign.Content.Places[campaign.PlaceOf(site).Grows!.Into].Name;

    /// <summary>Everything that is under way at a place, whatever is done first at the beginning.</summary>
    public static IEnumerable<Construction> InOrder(Site site) => site.UnderWay.OrderBy(work => work.Stands);

    /// <summary>All of it in one line, like "Barracks in 1, Market in 3 turns".</summary>
    public static string Listed(PlayerView campaign, Site site) => string.Join(", ", WithTimes(campaign, site));

    /// <summary>The same for a narrow list.</summary>
    public static string InShortLines(PlayerView campaign, Site site) => InShortLines(WithTimes(campaign, site));

    /// <summary>Names for a narrow list, in a few lines if one is too short. The last of them has all the rest.</summary>
    public static string InShortLines(IEnumerable<string> works)
    {
        List<string> lines = [];
        foreach (string work in works)
        {
            if (lines.Count > 0 && (lines.Count == MostLines || lines[^1].Length + work.Length + 3 <= LongestLine))
            {
                lines[^1] += $", {work}";
            }
            else
            {
                lines.Add(work);
            }
        }

        return string.Join(",\n", lines);
    }

    private static IEnumerable<string> WithTimes(PlayerView campaign, Site site)
    {
        Construction[] works = [.. InOrder(site)];
        return works.Select((work, number) => $"{NameOf(campaign, site, work)} in {(number == works.Length - 1 ? Turns(campaign.TurnsLeft(work)) : $"{campaign.TurnsLeft(work)}")}");
    }

    /// <summary>What a player gets back for something that they do not go on with.</summary>
    public static string Refund(PlayerView campaign, Construction work) => work.Paid == 0 ? "Nothing comes back, because you have paid nothing for it since this place became yours."
        : campaign.RefundFor(work) == work.Paid ? $"All of the {EffectText.Gold(work.Paid)} gold comes back, because it began this turn."
        : $"{EffectText.Gold(campaign.RefundFor(work))} of the {EffectText.Gold(work.Paid)} gold comes back.";
}
