using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <content>How castles find a new lord to serve, and how players hear what their lords want. See <see cref="CampaignView.WishesOf"/>.</content>
public sealed partial class Campaign
{
    /// <summary>Whoever hears of a place from a lord sees the land around it once.</summary>
    private const int LandToldOf = 2 * Torus.StraightStep;

    /// <summary>
    /// Says of every place in whose land it lies: that of the closest castle, if it is close enough. Castles never move and no new ones appear, so it
    /// is done once, before a game begins.
    /// </summary>
    public void DivideLand()
    {
        Site[] castles = [.. State.Sites.Where(site => PlaceOf(site).Kind == PlaceKind.Castle)];
        foreach (Site site in State.Sites.Except(castles))
        {
            site.Castle = castles.Where(castle => Map.Grid.Distance(castle.Position, site.Position) <= PlaceOf(castle).Land)
                .MinBy(castle => Map.Grid.Distance(castle.Position, site.Position))?.Id;
        }
    }

    /// <summary>
    /// A lord whose land is safe joins whoever has made it so, with everybody who defends the castle. If several have done it at the same time, it is
    /// the first of them.
    /// </summary>
    private void WelcomeCastles()
    {
        foreach (Site castle in State.Sites.Where(IsAtPeace))
        {
            int player = Enumerable.Range(0, State.Players.Count).FirstOrDefault(HasDoneAll, Player.Nobody);
            if (player == Player.Nobody)
            {
                continue;
            }

            _events.Add(new SiteTaken(castle.Id, Player.Nobody, player));
            _events.Add(new CastleJoined(castle.Id, player));
            (castle.Owner, castle.HomeFor, castle.Folk) = (player, player, null);
            CallUpRiders(castle);

            // A land without any wishes would join whoever comes first in the list, on the first turn.
            bool HasDoneAll(int number) => !State.Players[number].IsDefeated && WishesOf(castle, number) is { Count: > 0 } wishes && wishes.All(wish => wish.IsDone);
        }
    }

    /// <summary>Whoever sees a castle where a lord lives in peace hears from them of every place in their land.</summary>
    /// <returns>Whether any of it was new.</returns>
    private bool HearOfLand(int player, Site castle)
    {
        bool isNew = false;
        Knowledge knowledge = State.Players[player].Knowledge;
        foreach (Site place in LandOf(castle).Where(place => place.Owner != player && !knowledge.Sites.Exists(seen => seen.Site.Id == place.Id)))
        {
            isNew |= Explore(player, place.Position, LandToldOf) | knowledge.Remember(State.Turn, place);
        }

        return isNew;
    }
}
