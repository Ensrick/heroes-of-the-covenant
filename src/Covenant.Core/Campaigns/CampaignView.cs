using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// A campaign as it is, or as somebody knows it, with everything that follows from it by the rules. Nothing here changes
/// it: only <see cref="Campaign"/> carries out commands.
/// </summary>
public class CampaignView(GameContent content, WorldMap map, CampaignState state)
{
    public GameContent Content { get; } = content;

    public WorldMap Map { get; } = map;

    public CampaignState State { get; } = state;

    public Army? FindArmy(int id) => State.Armies.Find(army => army.Id == id);

    public Army? ArmyAt(GridPoint point) => State.Armies.Find(army => army.Position == point);

    public Site? SiteAt(GridPoint point) => State.Sites.Find(site => site.Position == point);

    /// <summary>False during the turn of the creatures that roam the world, which comes last in each round.</summary>
    public bool IsHumanTurn => IsHuman(State.ActivePlayer);

    /// <summary>Whether a human has to defend themselves in the battle that is waiting.</summary>
    public bool IsHumanAttacked => State.Pending is { } battle && IsHuman(OwnerAt(battle.Target));

    /// <summary>Player who would defend a tile, or <see cref="Player.Nobody"/>.</summary>
    public int OwnerAt(GridPoint point) => ArmyAt(point)?.Owner ?? SiteAt(point)?.Owner ?? Player.Nobody;

    /// <summary>The army on a tile, side by side with the guards of the site there. Empty when nobody would defend it.</summary>
    public List<Squad> DefendersAt(GridPoint point) => [.. ArmyAt(point)?.Squads ?? [], .. SiteAt(point)?.Guards ?? []];

    /// <summary>Gold that the places of a player pay every turn.</summary>
    public int IncomeOf(int player) =>
        FixedMath.ApplyBasisPoints(State.Sites.Where(site => site.Owner == player).Sum(IncomeOf), State.Players[player].Income);

    /// <summary>Gold that a place pays every turn, unless the difficulty changes it for its owner.</summary>
    public int IncomeOf(Site site) => PlaceOf(site).Income + SumOfLevels(site, level => level.Income);

    /// <summary>Goods that the places of a player make every turn.</summary>
    public Goods YieldsOf(int player) => ShareOf(player, Goods.Sum(State.Sites.Where(site => site.Owner == player).Select(YieldsOf)));

    /// <summary>Goods that a place makes every turn, unless the difficulty changes it for its owner.</summary>
    public Goods YieldsOf(Site site) => PlaceOf(site).Yields + Goods.Sum(LevelsAt(site).Select(level => level.Yields));

    /// <summary>Goods that the armies and buildings of a player need every turn. Guards need none, and levels change nothing.</summary>
    public Goods NeedsOf(int player) => NeedsOf(player, BestOfTowns(player, level => level.Relief));

    /// <summary>
    /// Goods that a squad needs every turn, before its army and its realm save anything. Whoever comes from a town of
    /// another faith can ask its ruler for more, and a lord asks for nothing.
    /// </summary>
    public Goods NeedsOf(int player, Squad squad)
    {
        Goods needs = squad.Id == State.Players[player].Lord ? default : Content.Units[squad.Unit].Needs;
        return squad.Faith is { } faith ? WithSurcharge(needs, Content.AttitudeOf(faith, State.Players[player].Faction.Faith)) : needs;
    }

    /// <summary>Gold that a player has more or less after every turn, when everything left over or missing has been traded.</summary>
    public int NetIncomeOf(int player) => IncomeOf(player) + Trade.GoldFor(Content.Rules.Trade, YieldsOf(player) - NeedsOf(player));

    /// <summary>The same for the owner of a place when one more squad has been recruited there.</summary>
    public int NetIncomeOf(Site place, UnitDef recruit)
    {
        int player = place.Owner;
        Goods needs = NeedsOf(player, BestOfTowns(player, level => level.Relief), NeedsAt(place, recruit), HostAt(place));
        return IncomeOf(player) + Trade.GoldFor(Content.Rules.Trade, YieldsOf(player) - needs);
    }

    /// <summary>The same for the owner of a town when it gets one more level of a building.</summary>
    public int NetIncomeOf(Site town, BuildingLevel level)
    {
        int player = town.Owner;
        int relief = Math.Max(BestOfTowns(player, other => other.Relief), SumOfLevels(town, other => other.Relief) + level.Relief);
        return IncomeOf(player) + FixedMath.ApplyBasisPoints(level.Income, State.Players[player].Income)
            + Trade.GoldFor(Content.Rules.Trade, YieldsOf(player) + ShareOf(player, level.Yields) - NeedsOf(player, relief) - level.Needs);
    }

    /// <summary>Whose troops someone recruits at a place. Towns keep their own people, and everywhere else those of the owner come.</summary>
    public FactionDef PeopleOf(Site site) => site.People ?? State.Players[site.Owner].Faction;

    /// <summary>What the people of a place make of a player as their ruler.</summary>
    public Attitude AttitudeAt(Site site, int player) =>
        site.People is { } people ? Content.AttitudeOf(people.Faith, State.Players[player].Faction.Faith) : Attitude.Loyal;

    /// <summary>Everyone whom the owner of a place can recruit there, now or with more magic. See <see cref="GameContent.FollowersOf"/> for the order.</summary>
    public IReadOnlyList<UnitDef> FollowersAt(Site site) => AttitudeAt(site, site.Owner) == Attitude.Hostile ? [] : Content.FollowersOf(PeopleOf(site));

    /// <summary>Everyone whom they can recruit there now, in the same order.</summary>
    public IReadOnlyList<UnitDef> RecruitableTroops(Site site) =>
        [.. FollowersAt(site).Where(unit => unit.MagicFor(PeopleOf(site)) <= MagicOf(site.Owner))];

    /// <summary>Gold that the owner of a place pays there for a squad.</summary>
    public int PriceAt(Site site, UnitDef unit) => WithSurcharge(unit.Price, AttitudeAt(site, site.Owner));

    /// <summary>Goods that a squad needs every turn when the owner of a place recruits it there.</summary>
    public Goods NeedsAt(Site site, UnitDef unit) => WithSurcharge(unit.Needs, AttitudeAt(site, site.Owner));

    /// <summary>Magic that the buildings of a player give.</summary>
    public int MagicOf(int player) => BestOfTowns(player, level => level.Magic);

    /// <summary>All spells of a player's faith. Those that need less magic come first, then the cheaper ones.</summary>
    public IReadOnlyList<SpellDef> SpellsOf(int player) =>
        [.. Content.Spells.Values.Where(spell => spell.Faith == State.Players[player].Faction.Faith)
            .OrderBy(spell => spell.Magic).ThenBy(spell => spell.Mana).ThenBy(spell => spell.Id, StringComparer.Ordinal)];

    /// <summary>Mana of a rested squad. Magic and artifacts give more to those who have any, whatever their faith.</summary>
    public int FullMana(int player, Squad squad)
    {
        int mana = Combat.ManaOf(Content.Rules, Content.Units[squad.Unit], squad.Level, player == Player.Nobody ? 0 : MagicOf(player));
        return mana == 0 ? 0 : mana + ArtifactsOf([squad]).Sum(artifact => artifact.Mana);
    }

    /// <summary>What the champions among these squads carry.</summary>
    public IReadOnlyList<ArtifactDef> ArtifactsOf(IReadOnlyCollection<Squad> squads) =>
        [.. State.Artifacts.Where(artifact => artifact.Bearer is { } bearer && squads.Any(squad => squad.Id == bearer)).Select(artifact => Content.Artifacts[artifact.Id])];

    /// <summary>Squads that can still be recruited at a site this turn.</summary>
    public int RecruitsLeftAt(Site site) => Math.Max(0, PlaceOf(site).Recruits + SumOfLevels(site, level => level.Recruits) - site.Recruited);

    /// <summary>Level of the squads that a player recruits.</summary>
    public int LevelOfRecruits(int player) => 1 + BestOfTowns(player, level => level.Training);

    /// <summary>Everything that can stand at a site, sorted by id. Nothing but towns has buildings.</summary>
    public IReadOnlyList<BuildingDef> BuildingsFor(Site site) =>
        PlaceOf(site).Ceiling > 0 ? [.. Content.Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal)] : [];

    /// <summary>What can be built next. Null when the building is complete, or when the town has no room for more of it.</summary>
    public BuildingLevel? NextLevelOf(Site site, BuildingDef building) =>
        building.Levels.Take(PlaceOf(site).Ceiling).ElementAtOrDefault(site.Buildings.GetValueOrDefault(building.Id));

    public PlaceDef PlaceOf(Site site) => Content.Places[site.Place];

    /// <summary>Artifacts are only found in dangerous lairs.</summary>
    public bool CanHoldArtifact(Site site) => PlaceOf(site) is { Kind: PlaceKind.Lair } place && place.Tier >= Content.Rules.Wild.ArtifactTier;

    /// <summary>The army that a player's lord leads. Null when the player has none.</summary>
    public Army? ArmyOfLord(int player) =>
        State.Armies.Find(army => army.Owner == player && army.Squads.Exists(squad => squad.Id == State.Players[player].Lord));

    /// <summary>All champions in the armies of a player. Each of them could be the lord.</summary>
    public IReadOnlyList<Squad> ChampionsOf(int player) =>
        [.. State.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads).Where(squad => Content.Units[squad.Unit].Role == UnitRole.Champion)];

    /// <summary>
    /// Whether a player still has an army, or a town whose people would join them. Without any of it they are out of the
    /// game. It does not matter if they can pay for anyone right now.
    /// </summary>
    public bool CanGoOn(int player) => State.Armies.Exists(army => army.Owner == player)
        || State.Sites.Exists(site => site.Owner == player && PlaceOf(site).Kind == PlaceKind.Town && AttitudeAt(site, player) != Attitude.Hostile);

    /// <summary>The army that new squads of a place join. Null when there is none, or no room in it.</summary>
    public Army? HostAt(Site site) => ArmyAt(site.Position) is { } army && army.Squads.Count < Content.Rules.ArmyMaximumSquads ? army : null;

    /// <summary>How far squads can march together in a turn. The slowest sets the pace.</summary>
    public int FullMovement(IReadOnlyCollection<Squad> squads) =>
        squads.Min(squad => Content.Units[squad.Unit].March) + ArtifactsOf(squads).Sum(artifact => artifact.March);

    /// <summary>How far squads can still march together in this turn.</summary>
    public static int MovementLeft(IEnumerable<Squad> squads) => squads.Min(squad => squad.Movement);

    /// <summary>What moving would do, for showing the path before committing to it.</summary>
    /// <param name="squads">Those who march. Null when everyone does.</param>
    public TravelPlan? PlanTravel(Army army, GridPoint to, IReadOnlyCollection<Squad>? squads = null)
    {
        squads ??= army.Squads;
        GridPoint destination = Map.Grid.Wrap(to);
        HashSet<GridPoint> hostile = HostileTo(army.Owner);
        bool endsInBattle = hostile.Contains(destination);
        if (Pathfinder.Find(Map, army.Position, destination, hostile.Contains) is not { } path)
        {
            return null;
        }

        int steps = StepsThisTurn(squads, path);
        if (endsInBattle && steps == path.Steps.Count && IsTaken(steps)
            && Pathfinder.Find(Map, army.Position, destination, point => hostile.Contains(point) || ArmyAt(point) is not null) is { } detour
            && StepsThisTurn(squads, detour) == detour.Steps.Count)
        {
            return new TravelPlan(detour, detour.Steps.Count, endsInBattle);
        }

        while (steps > 0 && IsTaken(steps))
        {
            steps--;
        }

        return new TravelPlan(path, steps, endsInBattle);

        // Nobody can stop where a friendly army stands, not even to attack the next tile. Only at the end they join it.
        bool IsTaken(int count)
        {
            int last = endsInBattle && count == path.Steps.Count ? count - 2 : count - 1;
            return last >= 0 && last < path.Steps.Count - 1 && ArmyAt(path.Steps[last].Point) is not null;
        }
    }

    /// <summary>What it costs an army to get to every tile, by tile index. Nobody can pass through others.</summary>
    /// <param name="limit">Tiles that cost more than this count as unreachable.</param>
    public int[] TravelCosts(Army army, int limit = Pathfinder.Unreachable) => Pathfinder.CostsFrom(Map, army.Position, HostileTo(army.Owner), limit);

    /// <summary>Whether the losers of the battle that is waiting could get away. Beaten attackers stay where they were, and guards never leave their place.</summary>
    public bool CanFlee(int side) => State.Pending is { } pending
        && (side == Battle.Attacker || (ArmyAt(pending.Target) is { } army && RefugeOf(army, FindArmy(pending.AttackingArmy)!) is not null));

    /// <summary>The turn in which the land here was last seen, or 0 if it never was. The campaign itself has no secrets.</summary>
    public virtual int SeenOn(GridPoint point) => State.Turn;

    /// <summary>Armies of others that the player has seen since their last turn began, but no longer sees. The campaign itself has no secrets.</summary>
    public virtual IEnumerable<Army> OutOfSight => [];

    /// <summary>Whether the land here is known. It never changes, so seeing it once is enough.</summary>
    public bool IsExplored(GridPoint point) => SeenOn(point) > 0;

    /// <summary>Whether an army or a place of a player has a tile in sight right now.</summary>
    public bool Sees(int player, GridPoint point) =>
        Watchers(player).Any(watcher => Map.Grid.Distance(watcher.Position, point) <= watcher.Sight);

    /// <summary>Whether a player can see an army where it stands.</summary>
    public bool Sees(int player, Army army) => army.Owner == player
        || Watchers(player).Any(watcher => Map.Grid.Distance(watcher.Position, army.Position) <= Math.Min(watcher.Sight, VisibilityOf(army.Squads)));

    /// <summary>From how far away others can see an army at most. Stealthy squads do not count, and among themselves are only seen from the next tile.</summary>
    public int VisibilityOf(IEnumerable<Squad> squads) => squads.Count(squad => !Content.Units[squad.Unit].Stealthy) is > 0 and int noticed
        ? Content.Rules.Sight.Smallest + (noticed * Content.Rules.Sight.PerSquad)
        : Torus.DiagonalStep;

    /// <summary>Price of a healthy squad of this level.</summary>
    public int WorthOf(Squad squad) => Combat.WorthOf(Content.Rules, Content.Units[squad.Unit], squad.Level);

    /// <summary>What squads are worth with the wounds they have. Prices are measured in battles, so this tells who should win.</summary>
    public int StrengthOf(IEnumerable<Squad> squads) => squads.Sum(squad =>
    {
        UnitDef unit = Content.Units[squad.Unit];
        long full = (long)Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level) * unit.Figures;
        return FixedMath.MulDiv(WorthOf(squad), squad.FigureHealth.Sum(), full);
    });

    /// <summary>Share of its experience that a squad keeps. A lord gets more than everybody else.</summary>
    public int ExperienceShareOf(int owner, Squad squad) =>
        owner != Player.Nobody && squad.Id == State.Players[owner].Lord ? FixedMath.Whole + Content.Rules.Lord.Experience
            : Content.Units[squad.Unit].Role == UnitRole.Champion ? FixedMath.Whole
            : ExperienceShareOf(owner);

    /// <summary>Share of their experience that a player's ordinary squads keep. The more races a faction mixes, the slower they learn.</summary>
    public int ExperienceShareOf(int owner) =>
        owner == Player.Nobody ? FixedMath.Whole : Content.Rules.ExperienceByRaces[State.Players[owner].Faction.RaceCount - 1];

    public bool IsHostile(int owner, GridPoint point) =>
        ArmyAt(point) is { } army ? army.Owner != owner : SiteAt(point) is { Guards.Count: > 0 } site && site.Owner != owner;

    /// <summary>A free tile that an army on this point can step onto, as far from the other point as possible.</summary>
    internal GridPoint? FreeTileBeside(GridPoint point, GridPoint awayFrom)
    {
        GridPoint? best = null;
        int bestDistance = 0;
        foreach (GridPoint direction in Torus.Directions)
        {
            GridPoint candidate = Map.Grid.Offset(point, direction);
            int distance = Map.Grid.Distance(candidate, awayFrom);
            if (distance > bestDistance && Map.CanStep(point, direction) && ArmyAt(candidate) is null && SiteAt(candidate) is null)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>Where a beaten army flees to. Leaving a battle at once costs nothing, so nobody gets away twice between two turns of their own.</summary>
    private protected GridPoint? RefugeOf(Army army, Army winner) => army.HasFled ? null : FreeTileBeside(army.Position, winner.Position);

    /// <summary>Every tile for which <see cref="IsHostile"/> holds. Much faster than asking for one tile after the other.</summary>
    private HashSet<GridPoint> HostileTo(int owner) =>
        [.. State.Armies.Select(army => army.Position).Concat(State.Sites.Select(site => site.Position)).Where(point => IsHostile(owner, point))];

    /// <summary>Everyone who looks around for a player, and how far they see.</summary>
    private protected IEnumerable<(GridPoint Position, int Sight)> Watchers(int player) =>
        State.Armies.Where(army => army.Owner == player).Select(army => (army.Position, Content.Rules.Sight.Army + ArtifactsOf(army.Squads).Sum(artifact => artifact.Sight)))
            .Concat(State.Sites.Where(site => site.Owner == player && PlaceOf(site).Sight > 0).Select(site => (site.Position, PlaceOf(site).Sight)));

    private int StepsThisTurn(IReadOnlyCollection<Squad> squads, TravelPath path)
    {
        int movement = MovementLeft(squads);
        bool isRested = squads.All(squad => squad.Movement >= Content.Units[squad.Unit].March);
        int steps = 0;
        foreach (PathStep step in path.Steps)
        {
            // A rested army can always take one step, however rough the ground, so it can never be stuck.
            if (step.Cost > movement && !(steps == 0 && isRested))
            {
                break;
            }

            movement -= step.Cost;
            steps++;
        }

        return steps;
    }

    /// <param name="relief">The share that all squads do without because of the best town, in basis points.</param>
    /// <param name="recruit">What someone needs who would come on top.</param>
    /// <param name="host">The army that they would join, if there is one.</param>
    private Goods NeedsOf(int player, int relief, Goods recruit = default, Army? host = null)
    {
        Army? led = ArmyOfLord(player);
        Goods withLord = Goods.Sum((led?.Squads ?? []).Select(squad => NeedsOf(player, squad)));
        Goods others = Goods.Sum(State.Armies.Where(army => army.Owner == player && army != led).SelectMany(army => army.Squads).Select(squad => NeedsOf(player, squad)));
        (withLord, others) = host is not null && host == led ? (withLord + recruit, others) : (withLord, others + recruit);
        return Without(Without(withLord, Content.Rules.Lord.Relief) + others, relief)
            + Goods.Sum(State.Sites.Where(site => site.Owner == player).SelectMany(LevelsAt).Select(level => level.Needs));
    }

    private static Goods Without(Goods goods, int share) => goods.Each(amount => amount - FixedMath.ApplyBasisPoints(amount, share));

    private int WithSurcharge(int amount, Attitude attitude) => amount + FixedMath.ApplyBasisPoints(amount, Content.Rules.Surcharges.For(attitude) ?? 0);

    private Goods WithSurcharge(Goods goods, Attitude attitude) => goods.Each(amount => WithSurcharge(amount, attitude));

    /// <summary>What the difficulty leaves a player of what their places make.</summary>
    private Goods ShareOf(int player, Goods goods) => goods.Each(amount => FixedMath.ApplyBasisPoints(amount, State.Players[player].Income));

    private IEnumerable<BuildingLevel> LevelsAt(Site site) => site.Buildings.SelectMany(building => Content.Buildings[building.Key].Levels.Take(building.Value));

    private int SumOfLevels(Site site, Func<BuildingLevel, int> part) => LevelsAt(site).Sum(part);

    /// <summary>What buildings do for a whole realm counts once, so the best town of the player decides.</summary>
    private int BestOfTowns(int player, Func<BuildingLevel, int> part) =>
        State.Sites.Where(site => site.Owner == player).Select(site => SumOfLevels(site, part)).DefaultIfEmpty().Max();

    private bool IsHuman(int player) => player != Player.Nobody && State.Players[player].IsHuman;
}
