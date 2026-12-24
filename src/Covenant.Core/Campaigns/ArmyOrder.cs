namespace Covenant.Core.Campaigns;

/// <summary>
/// In which order a computer player lets the squads of an army stand, for places where not all of them fight at once. The strongest
/// come first, as they are worth the most where there is little room. That won the most battles of all orders that were tried. The
/// wounded are worth less, so they come last.
/// </summary>
internal static class ArmyOrder
{
    /// <returns>The next squad that has to stand somewhere else, or null if all armies of the player are in order.</returns>
    public static ArrangeArmy? Choose(CampaignView campaign, int player)
    {
        // Everybody begins everywhere in an army as small as this, so its order does not matter.
        int fewest = campaign.Content.Places.Values.Min(place => place.Slots);
        return campaign.State.Armies.Where(army => army.Owner == player && army.Squads.Count > fewest)
            .Select(army => NextMove(campaign, army)).FirstOrDefault(move => move is not null);
    }

    /// <summary>
    /// As few squads move as possible, so a single wounded one goes to its place with one command, however large the army is. All
    /// others already stand in the right order among themselves.
    /// </summary>
    private static ArrangeArmy? NextMove(CampaignView campaign, Army army)
    {
        Squad[] wanted = [.. army.Squads.OrderByDescending(squad => campaign.StrengthOf([squad]))];
        int[] ranks = [.. army.Squads.Select(squad => Array.IndexOf(wanted, squad))];
        bool[] stays = LongestInOrder(ranks);
        int moved = Array.IndexOf(stays, false);
        if (moved < 0)
        {
            return null;
        }

        // Right behind the last of those who stay and belong before it. Once it has left its place, all behind it move up.
        int last = Array.FindLastIndex(ranks, rank => rank < ranks[moved] && stays[Array.IndexOf(ranks, rank)]);
        return new ArrangeArmy(army.Id, army.Squads[moved].Id, last < moved ? last + 1 : last);
    }

    /// <returns>For each of these different numbers whether it belongs to the longest row of them that only rises.</returns>
    private static bool[] LongestInOrder(int[] numbers)
    {
        int[] lengths = new int[numbers.Length];
        int[] previous = new int[numbers.Length];
        for (int place = 0; place < numbers.Length; place++)
        {
            previous[place] = -1;
            for (int earlier = 0; earlier < place; earlier++)
            {
                if (numbers[earlier] < numbers[place] && lengths[earlier] > (previous[place] < 0 ? 0 : lengths[previous[place]]))
                {
                    previous[place] = earlier;
                }
            }

            lengths[place] = 1 + (previous[place] < 0 ? 0 : lengths[previous[place]]);
        }

        bool[] belongs = new bool[numbers.Length];
        for (int place = Array.IndexOf(lengths, lengths.Max()); place >= 0; place = previous[place])
        {
            belongs[place] = true;
        }

        return belongs;
    }
}
