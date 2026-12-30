using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <content>Who can attack a castle, and who has to besiege it first. The rules are in docs/design/world.md, "Castles".</content>
public partial class CampaignView
{
    /// <summary>
    /// Whether the gate of a castle is shut for somebody: others hold and defend it, and no siege equipment of theirs is ready before it. Where nobody
    /// defends a castle, nobody shuts the gate. Creatures never build anything, so they cannot attack one.
    /// </summary>
    public bool IsShutTo(int player, Site site) => Content.Rules.Sieges is not null && site.Owner != player && PlaceOf(site).Kind == PlaceKind.Castle
        && !IsAtPeace(site) && !IsEquipped(player, site) && DefendersAt(site.Position).Count > 0;

    /// <summary>The same for whatever stands on a tile.</summary>
    public bool IsShutTo(int player, GridPoint tile) => SiteAt(tile) is { } site && IsShutTo(player, site);

    /// <summary>Whether siege equipment of a player is ready before a castle.</summary>
    public bool IsEquipped(int player, Site castle) => castle.Siege is { } siege && siege.Player == player && State.Turn >= siege.Ready;

    /// <summary>Whether an army is where it could begin to besiege a castle, if it has the gold. Only one player at a time can do so.</summary>
    public bool CanBesiege(Army army, Site castle) =>
        army.Castle is null && castle.Siege is null && Map.Grid.AreAdjacent(army.Position, castle.Position) && IsShutTo(army.Owner, castle);

    /// <summary>The castle that an army besieges, whether its owner has the equipment already or not. Null if there is none.</summary>
    public Site? BesiegedBy(Army army) => army.Castle is not null ? null
        : State.Sites.Find(site => site.Siege is { } siege && siege.Player == army.Owner && Map.Grid.AreAdjacent(army.Position, site.Position));
}
