namespace Covenant.Core.Campaigns;

/// <summary>
/// In which order a computer player lets the squads of an army stand, for places where not all of them fight at once. The strongest
/// come first, as they are worth the most where there is little room. That won the most battles of all orders that were tried. The
/// wounded are worth less, so they come last.
/// </summary>
internal static class ArmyOrder
{
    /// <returns>The next squad that has to move up, or null if all armies of the player are in order.</returns>
    public static ArrangeArmy? Choose(CampaignView campaign, int player)
    {
        // Everybody begins everywhere in an army as small as this, so its order does not matter.
        int fewest = campaign.Content.Places.Values.Min(place => place.Slots);
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner == player && army.Squads.Count > fewest))
        {
            Squad[] wanted = [.. army.Squads.OrderByDescending(squad => campaign.StrengthOf([squad]))];
            int place = Enumerable.Range(0, wanted.Length).FirstOrDefault(number => army.Squads[number] != wanted[number], -1);
            if (place >= 0)
            {
                return new ArrangeArmy(army.Id, wanted[place].Id, place);
            }
        }

        return null;
    }
}
