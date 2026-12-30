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
    public static readonly TerrainDef Unexplored = new("unexplored", "Unexplored", Torus.StraightStep, "000000");

    private readonly Knowledge _knowledge;
    private readonly GridPoint? _start;
    private readonly bool _isRevealed;
    private readonly Lazy<bool[]> _inSight;

    /// <summary>The spies know more than the player sees, so they tell it now, before anything changes.</summary>
    private readonly IReadOnlyList<SpyWarning> _warnings;

    /// <summary>For each traveller in the view which one of all it is.</summary>
    private readonly int[] _travellers;

    /// <summary>What everyone gets and needs. A view shows one moment, but its screens and the computer ask for this many times.</summary>
    private readonly Dictionary<int, Realm> _realms = [];
    private readonly Dictionary<int, (ulong Places, Goods Needs)> _bases = [];

    /// <param name="isRevealed">Whether nothing is hidden any more, because the game is over.</param>
    internal PlayerView(Campaign truth, int player, bool isRevealed = false)
        : base(truth.Content, isRevealed ? truth.Map : truth.MapOf(player), Recall(truth, player, isRevealed, out int[] travellers))
    {
        _travellers = travellers;
        _isRevealed = isRevealed;
        Findings = truth.Findings;
        Viewer = player;
        _start = truth.StartOf(player);
        _knowledge = State.Players[player].Knowledge;
        _inSight = new Lazy<bool[]>(LookAround);
        _warnings = truth.WarningsFor(player);
    }

    /// <summary>Number of the player whose view it is.</summary>
    public int Viewer { get; }

    internal override int SeenOn(int tile) => _isRevealed ? State.Turn : _knowledge.SeenOn(tile);

    /// <summary>Everybody only knows their own.</summary>
    public override GridPoint? StartOf(int player) => player == Viewer ? _start : null;

    public override IEnumerable<Army> OutOfSight => _isRevealed ? [] : _knowledge.Armies.Where(seen => SeenOn(seen.Position) == State.Turn && FindArmy(seen.Id) is null);

    public override Army? LastSeenAt(GridPoint point) =>
        _isRevealed ? null : _knowledge.Armies.Find(seen => seen.Position == point && FindArmy(seen.Id) is null && SiteAt(point)?.Owner == seen.Owner);

    /// <summary>Nobody knows of what others are warned.</summary>
    public override IReadOnlyList<SpyWarning> WarningsFor(int player) => player == Viewer ? _warnings : [];

    /// <summary>Whether the player sees the land here right now. A small army could still go unnoticed.</summary>
    public bool IsInSight(GridPoint point) => _inSight.Value[Map.Grid.IndexOf(point)];

    /// <summary>Which one of all mercenaries and merchants this is, so that whoever goes after them finds the same ones in a later view.</summary>
    public int NumberOf(Traveller traveller) => _travellers[State.Travellers.IndexOf(traveller)];

    /// <summary>The one with this <see cref="NumberOf"/>. Null while the player does not see them.</summary>
    public Traveller? FindTraveller(int number) => Array.IndexOf(_travellers, number) is >= 0 and int index ? State.Travellers[index] : null;

    /// <summary>The turn in which a place looked like this.</summary>
    public int SeenOn(Site site) => site.Owner == Viewer ? State.Turn : _knowledge.Sites.Find(seen => seen.Site == site)?.Turn ?? State.Turn;

    /// <summary>
    /// Where an army would see the most land that is new to the player, for its way there. Null when nothing new is left that
    /// anybody could walk to without a battle.
    /// </summary>
    /// <param name="from">Where the army is, or the place around which the player wants to know more.</param>
    public GridPoint? WhereToLook(GridPoint from)
    {
        HashSet<GridPoint> hostile = HostileTo(Viewer);
        return Scout.FindLookout(this, new TravelField(Map, from, hostile), isOnlyForNewLand: true, avoided: hostile);
    }

    /// <summary>Nobody can tell where somebody else's squads have learned, so they could know all that the player has seen standing in places of their side.</summary>
    private protected override IReadOnlyCollection<string> TaughtTo(int owner, Squad squad) =>
        _isRevealed || owner is Player.Nobody || owner == Viewer ? base.TaughtTo(owner, squad) : BuildingsOf(owner);

    private protected override Realm RealmOf(int player)
    {
        if (!_realms.TryGetValue(player, out Realm? realm))
        {
            _realms[player] = realm = base.RealmOf(player);
        }

        return realm;
    }

    private protected override (ulong Places, Goods Needs) BasisOf(int player)
    {
        if (!_bases.TryGetValue(player, out (ulong Places, Goods Needs) basis))
        {
            _bases[player] = basis = base.BasisOf(player);
        }

        return basis;
    }

    private bool[] LookAround()
    {
        bool[] isInSight = new bool[Map.Grid.Count];
        if (_isRevealed)
        {
            Array.Fill(isInSight, true);
            return isInSight;
        }

        foreach ((GridPoint position, int sight) in new Lookout(this, Viewer).Watchers)
        {
            foreach (GridPoint tile in Map.Grid.TilesWithin(position, sight))
            {
                isInSight[Map.Grid.IndexOf(tile)] = true;
            }
        }

        return isInSight;
    }

    /// <summary>Everything of the player's own as it is, and of the others what is in sight, or what their places were like when they last were.</summary>
    /// <param name="travellers">See <see cref="_travellers"/>.</param>
    private static CampaignState Recall(Campaign truth, int player, bool isRevealed, out int[] travellers)
    {
        CampaignState state = truth.State;
        if (isRevealed)
        {
            travellers = [.. Enumerable.Range(0, state.Travellers.Count)];
            return state;
        }

        Knowledge knowledge = state.Players[player].Knowledge;
        PendingBattle? battle = state.Pending;
        bool isInBattle = battle is not null && (truth.FindArmy(battle.AttackingArmy)!.Owner == player || truth.OwnerAt(battle.Target) == player);
        Lookout lookout = new(truth, player);
        Dictionary<string, Site> remembered = knowledge.Sites.ToDictionary(seen => seen.Site.Id, seen => seen.Site, StringComparer.Ordinal);
        List<Army> armies = [.. state.Armies.Where(army => army.Owner == player || lookout.Sees(army))
            .Select(army => army.Owner == player || army.Squads.TrueForAll(squad => !squad.HasSecrets) ? army : army.AsSeen())];

        // Whoever sees their tile sees who they are, on the way and where they stay. Only the owner of that place knows more, and
        // whoever stands with them on the road.
        (int Number, Traveller Traveller)[] seen = [.. state.Travellers.Index().Where(other => IsGuest(other.Item) || lookout.Sees(other.Item.Position))
            .Select(other => (other.Index, IsGuest(other.Item) ? other.Item : IsMet(other.Item) ? other.Item.AsMet() : other.Item.AsSeen()))];
        travellers = [.. seen.Select(other => other.Number)];
        return new CampaignState
        {
            // With the real seed the dice of every battle could be known beforehand.
            Seed = Rng.ForPurpose(state.Seed, "view", player).NextUInt(),
            Edition = state.Edition,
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
                Home = other.Home,
                WatchUntil = other.WatchUntil,
                Knowledge = truth.NoKnowledge,
            })],
            Armies = armies,
            Sites = [.. state.Sites.Select(site => site.Owner == player ? site : remembered.GetValueOrDefault(site.Id)).OfType<Site>()],

            // Nobody can tell from outside what a lair of others holds.
            Artifacts = state.Artifacts.FindAll(artifact => armies.Exists(army => army.Squads.Exists(squad => squad.Id == artifact.Bearer))
                || state.Players[player].Fallen.Exists(fallen => fallen.Hero.Id == artifact.Bearer)
                || state.Sites.Exists(site => site.Id == artifact.Site && site.Owner == player)),
            Journeys = state.Journeys.FindAll(journey => journey.Owner == player),
            Travellers = [.. seen.Select(other => other.Traveller)],

            // What has happened to the player, but not why, nor who else came.
            Events = [.. state.Events.Where(planned => state.Players[player].Journal.Exists(entry => entry.Event == planned.Id))
                .Select(planned => planned with { When = new EventCause(), Then = planned.Then with { Creatures = null } })],
        };

        bool IsGuest(Traveller traveller) => state.Sites.Exists(site => site.Id == traveller.Site && site.Owner == player);

        bool IsMet(Traveller traveller) => state.Armies.Exists(army => army.Owner == player && truth.IsWith(army, traveller));
    }
}
