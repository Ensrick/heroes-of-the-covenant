using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>Something that the lord of a castle wants done in their land.</summary>
/// <param name="Place">A lair where somebody has to be beaten, or a hamlet or village that has to be taken.</param>
/// <param name="IsDone">Whether the player whom they were asked about has done it.</param>
public sealed record Wish(Site Place, bool IsDone);

/// <content>
/// Castles out in the country. Some of them are held by marauders. In the others a lord lives in peace, and joins whoever makes the land around
/// them safe.
/// </content>
public partial class CampaignView
{
    /// <summary>
    /// Whether a lord lives in this castle who serves nobody. Nobody can attack or enter it. Once marauders have driven the lord out, they come
    /// back for whoever frees the castle, like all people who defend their home.
    /// </summary>
    public bool IsAtPeace(Site site) => site.Owner == Player.Nobody && site.Guards.Count == 0 && PlaceOf(site).Kind == PlaceKind.Castle;

    /// <summary>All places in the land of a castle, as far as this view knows them.</summary>
    public IEnumerable<Site> LandOf(Site castle) => State.Sites.Where(site => site.Castle == castle.Id);

    /// <summary>
    /// What the lord of a castle asks of a player before they join them: to beat whoever lives in the lairs of their land, and to hold its villages
    /// and hamlets. Towns and temples are too large for that. Of a lair where nobody lives they only speak to whoever has cleared it.
    /// </summary>
    public IReadOnlyList<Wish> WishesOf(Site castle, int player) =>
    [
        .. from site in LandOf(castle)
           let kind = PlaceOf(site).Kind
           let isCleared = kind == PlaceKind.Lair && State.Players[player].Cleared.Contains(site.Id)
           where kind is PlaceKind.Village or PlaceKind.Hamlet || (kind == PlaceKind.Lair && (isCleared || site.Guards.Count > 0))
           select new Wish(site, isCleared || (kind != PlaceKind.Lair && site.Owner == player)),
    ];

    /// <summary>Every tile where a lord lives in peace, so that nobody can pass.</summary>
    private IEnumerable<GridPoint> TilesAtPeace => State.Sites.Where(IsAtPeace).Select(site => site.Position);
}
