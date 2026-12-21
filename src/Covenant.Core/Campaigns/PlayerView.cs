using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// A campaign as one player knows it. The interface and the computer decide by this, so neither of them can cheat: whatever
/// the player cannot know is not in it.
/// </summary>
public sealed class PlayerView : CampaignView
{
    /// <summary>Land that nobody has seen might be open ground. So there is always a way into the unknown.</summary>
    private static readonly TerrainDef Unexplored = new("unexplored", "Unexplored", Torus.StraightStep, "000000");

    private readonly Knowledge _knowledge;
    private readonly Lazy<HashSet<GridPoint>> _inSight;

    internal PlayerView(Campaign truth, int player)
        : base(truth.Content, DrawMap(truth, player), Recall(truth, player))
    {
        Viewer = player;
        _knowledge = State.Players[player].Knowledge;
        _inSight = new Lazy<HashSet<GridPoint>>(() => [.. Watchers(player).SelectMany(watcher => Map.Grid.TilesWithin(watcher.Position, watcher.Sight))]);
    }

    /// <summary>Number of the player whose view it is.</summary>
    public int Viewer { get; }

    public override int SeenOn(GridPoint point) => _knowledge.SeenOn(Map.Grid.IndexOf(point));

    public override IEnumerable<Army> OutOfSight => _knowledge.Armies.Where(seen => FindArmy(seen.Id) is null);

    /// <summary>Whether the player sees the land here right now. A small army could still go unnoticed.</summary>
    public bool IsInSight(GridPoint point) => _inSight.Value.Contains(point);

    /// <summary>The turn in which a place looked like this.</summary>
    public int SeenOn(Site site) => site.Owner == Viewer ? State.Turn : _knowledge.Sites.Find(seen => seen.Site == site)?.Turn ?? State.Turn;

    private static WorldMap DrawMap(Campaign truth, int player)
    {
        Torus grid = truth.Map.Grid;
        Knowledge knowledge = truth.State.Players[player].Knowledge;
        TerrainDef[] tiles = new TerrainDef[grid.Count];
        for (int tile = 0; tile < tiles.Length; tile++)
        {
            tiles[tile] = knowledge.IsExplored(tile) ? truth.Map.TerrainAt(grid.PointAt(tile)) : Unexplored;
        }

        return new WorldMap(grid, tiles);
    }

    /// <summary>Everything of the player's own as it is, and of the others what is in sight, or what their places were like when they last were.</summary>
    private static CampaignState Recall(Campaign truth, int player)
    {
        CampaignState state = truth.State;
        Knowledge knowledge = state.Players[player].Knowledge;
        PendingBattle? battle = state.Pending;
        bool isInBattle = battle is not null && (truth.FindArmy(battle.AttackingArmy)!.Owner == player || truth.OwnerAt(battle.Target) == player);
        List<Army> armies = state.Armies.FindAll(army => truth.Sees(player, army));
        return new CampaignState
        {
            // With the real seed the dice of every battle could be known beforehand.
            Seed = Rng.ForPurpose(state.Seed, "view", player).NextUInt(),
            Turn = state.Turn,
            ActivePlayer = state.ActivePlayer,
            Winner = state.Winner,
            Pending = isInBattle ? battle : null,
            Players = [.. state.Players.Select((other, number) => number == player ? other : new Player
            {
                Faction = other.Faction,
                IsHuman = other.IsHuman,
                IsDefeated = other.IsDefeated,
                Lord = other.Lord,
                HasLostLord = other.HasLostLord,
                Income = other.Income,
                Knowledge = Knowledge.None(truth.Map.Grid.Count),
            })],
            Armies = armies,
            Sites = [.. state.Sites.Select(site => site.Owner == player ? site : knowledge.Sites.Find(seen => seen.Site.Id == site.Id)?.Site).OfType<Site>()],

            // Nobody can tell from outside what a lair of others holds.
            Artifacts = state.Artifacts.FindAll(artifact => armies.Exists(army => army.Squads.Exists(squad => squad.Id == artifact.Bearer))
                || state.Sites.Exists(site => site.Id == artifact.Site && site.Owner == player)),
            Journeys = state.Journeys.FindAll(journey => journey.Owner == player),

            // Whoever sees their tile sees who they are, on the way and where they stay. Only the owner of that place knows more.
            Travellers = [.. state.Travellers.Where(traveller => IsGuest(traveller) || truth.Sees(player, traveller.Position))
                .Select(traveller => IsGuest(traveller) ? traveller : traveller.AsSeen())],

            // What has happened to the player, but not why, nor who else came.
            Events = [.. state.Events.Where(planned => state.Players[player].Journal.Exists(entry => entry.Event == planned.Id))
                .Select(planned => planned with { When = new EventCause(), Then = planned.Then with { Creatures = null } })],
        };

        bool IsGuest(Traveller traveller) => state.Sites.Exists(site => site.Id == traveller.Site && site.Owner == player);
    }
}
