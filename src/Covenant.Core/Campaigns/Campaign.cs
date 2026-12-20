using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>Applies the rules of the world map to a <see cref="CampaignState"/>.</summary>
public sealed class Campaign(GameContent content, WorldMap map, CampaignState state)
{
    private readonly List<CampaignEvent> _events = [];

    public GameContent Content { get; } = content;

    public WorldMap Map { get; } = map;

    public CampaignState State { get; } = state;

    public CommandResult Execute(CampaignCommand command)
    {
        _events.Clear();
        string? refusal = State switch
        {
            { Winner: not null } => "refusal.game-over",
            { Pending: not null } when command is not FightAutomatically => "refusal.battle-pending",
            _ => command switch
            {
                MoveArmy move => Move(move),
                RecruitSquad order => Recruit(order),
                ConstructBuilding order => Construct(order),
                FightAutomatically => FightPending(),
                EndTurn => EndCurrentTurn(),
                _ => throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command)),
            },
        };
        return new CommandResult(refusal, [.. _events]);
    }

    public Army? FindArmy(int id) => State.Armies.Find(army => army.Id == id);

    public Army? ArmyAt(GridPoint point) => State.Armies.Find(army => army.Position == point);

    public Site? SiteAt(GridPoint point) => State.Sites.Find(site => site.Position == point);

    /// <summary>False during the turn of the creatures that roam the world, which comes last in each round.</summary>
    public bool IsHumanTurn => IsHuman(State.ActivePlayer);

    /// <summary>Whether a human has to defend themselves in the battle that is waiting.</summary>
    public bool IsHumanAttacked => State.Pending is { } battle && IsHuman(OwnerAt(battle.Target));

    /// <summary>Player who would defend a tile, or <see cref="Player.Nobody"/>.</summary>
    public int OwnerAt(GridPoint point) => ArmyAt(point)?.Owner ?? SiteAt(point)?.Owner ?? Player.Nobody;

    /// <summary>The army on a tile, or else the guards of the site there. Empty when nobody would defend it.</summary>
    public List<Squad> DefendersAt(GridPoint point) => ArmyAt(point)?.Squads ?? SiteAt(point)?.Guards ?? [];

    /// <summary>Gold that the places of a player pay every turn.</summary>
    public int IncomeOf(int player) => State.Sites.Where(site => site.Owner == player).Sum(IncomeOf);

    /// <summary>Gold that a place pays to its owner every turn.</summary>
    public int IncomeOf(Site site) => PlaceOf(site).Income + SumOfLevels(site, level => level.Income);

    /// <summary>Gold that the squads of a player cost every turn.</summary>
    public int UpkeepOf(int player) =>
        State.Armies.Where(army => army.Owner == player).Sum(army => army.Squads.Sum(squad => UpkeepOf(player, Content.Units[squad.Unit])));

    /// <summary>It does not grow with the level, so veterans pay off. Champions serve for nothing.</summary>
    public int UpkeepOf(int player, UnitDef unit) => unit.Role == UnitRole.Champion ? 0
        : FixedMath.ApplyBasisPoints(unit.Price, FixedMath.ApplyBasisPoints(Content.Rules.Upkeep, FixedMath.Whole - BestOfTemples(player, level => level.Relief)));

    /// <summary>Everyone whom a player can recruit, now or with more magic. Those who ask for less come first, then the cheaper ones.</summary>
    public IReadOnlyList<UnitDef> FollowersOf(int player) =>
        [.. Content.Units.Values.Where(unit => MagicFor(player, unit) is not null)
            .OrderBy(unit => MagicFor(player, unit)).ThenBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];

    /// <summary>Everyone whom a player can recruit now, in the same order.</summary>
    public IReadOnlyList<UnitDef> RecruitableTroops(int player) => [.. FollowersOf(player).Where(unit => MagicFor(player, unit) <= MagicOf(player))];

    /// <summary>Magic that a player needs to recruit a unit. Null if it never follows them.</summary>
    public int? MagicFor(int player, UnitDef unit) => unit.MagicFor(State.Players[player].Faction);

    /// <summary>Magic that the buildings of a player give.</summary>
    public int MagicOf(int player) => BestOfTemples(player, level => level.Magic);

    /// <summary>All spells of a player's faith. Those that need less magic come first, then the cheaper ones.</summary>
    public IReadOnlyList<SpellDef> SpellsOf(int player) =>
        [.. Content.Spells.Values.Where(spell => spell.Faith == State.Players[player].Faction.Faith)
            .OrderBy(spell => spell.Magic).ThenBy(spell => spell.Mana).ThenBy(spell => spell.Id, StringComparer.Ordinal)];

    /// <summary>Mana of a rested squad. Magic gives more to those who have any, whatever their faith.</summary>
    public int FullMana(int player, Squad squad) =>
        Combat.ManaOf(Content.Rules, Content.Units[squad.Unit], squad.Level, player == Player.Nobody ? 0 : MagicOf(player));

    /// <summary>Squads that can still be recruited at a site this turn.</summary>
    public int RecruitsLeftAt(Site site) => Math.Max(0, PlaceOf(site).Recruits + SumOfLevels(site, level => level.Recruits) - site.Recruited);

    /// <summary>Level of the squads that a player recruits.</summary>
    public int LevelOfRecruits(int player) => Math.Min(1 + BestOfTemples(player, level => level.Training), Content.Rules.TroopMaximumLevel);

    /// <summary>Everything that can stand at a site, sorted by id. Nothing but temples has buildings.</summary>
    public IReadOnlyList<BuildingDef> BuildingsFor(Site site) =>
        PlaceOf(site).Kind == PlaceKind.Temple ? [.. Content.Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal)] : [];

    /// <summary>What can be built next. Null when the building is complete.</summary>
    public static BuildingLevel? NextLevelOf(Site site, BuildingDef building) => building.Levels.ElementAtOrDefault(site.Buildings.GetValueOrDefault(building.Id));

    public PlaceDef PlaceOf(Site site) => Content.Places[site.Place];

    /// <summary>The army that a player's lord leads. Null when the lord has fallen.</summary>
    public Army? ArmyOfLord(int player) =>
        State.Armies.Find(army => army.Owner == player && army.Squads.Exists(squad => squad.Id == State.Players[player].Lord));

    /// <summary>How far squads can march together in a turn. The slowest sets the pace.</summary>
    public int FullMovement(IEnumerable<Squad> squads) => squads.Min(squad => Content.Units[squad.Unit].March);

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
    public int[] TravelCosts(Army army) => Pathfinder.CostsFrom(Map, army.Position, HostileTo(army.Owner).Contains);

    /// <summary>Every tile for which <see cref="IsHostile"/> holds. Much faster than asking for one tile after the other.</summary>
    private HashSet<GridPoint> HostileTo(int owner) =>
        [.. State.Armies.Select(army => army.Position).Concat(State.Sites.Select(site => site.Position)).Where(point => IsHostile(owner, point))];

    private int StepsThisTurn(IReadOnlyCollection<Squad> squads, TravelPath path)
    {
        int movement = MovementLeft(squads);
        bool isRested = squads.All(squad => squad.Movement == Content.Units[squad.Unit].March);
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

    /// <summary>Sets up the battle that is waiting. The same campaign always produces the same battlefield and dice.</summary>
    public Battle CreatePendingBattle()
    {
        PendingBattle pending = State.Pending ?? throw new InvalidOperationException("No battle is waiting.");
        Army attacker = FindArmy(pending.AttackingArmy)!;
        List<Squad> defenders = DefendersAt(pending.Target);
        Arena arena = ArenaFactory.Create(Rng.ForPurpose(State.Seed, "arena", State.BattleCount));
        Rng dice = Rng.ForPurpose(State.Seed, "battle", State.BattleCount);
        return new Battle(Content.Rules, arena, Setups(attacker.Squads, attacker.Owner), Setups(defenders, OwnerAt(pending.Target)), dice);
    }

    /// <summary>Whether the losers of the battle that is waiting could get away. Beaten attackers stay where they were, and guards never leave their place.</summary>
    public bool CanFlee(int side) => State.Pending is { } pending
        && (side == Battle.Attacker || (ArmyAt(pending.Target) is { } army && RefugeOf(army, FindArmy(pending.AttackingArmy)!) is not null));

    /// <summary>Writes the result of a finished battle back to the world.</summary>
    public CommandResult FinishPendingBattle(Battle battle)
    {
        if (!battle.IsOver || State.Pending is null)
        {
            throw new InvalidOperationException("Only a finished battle that was waiting can be written back.");
        }

        _events.Clear();
        Finish(battle, State.Pending);
        return new CommandResult(null, [.. _events]);
    }

    /// <summary>Price of a healthy squad of this level.</summary>
    public int WorthOf(Squad squad) =>
        Combat.AtLevel(Content.Rules, Content.Units[squad.Unit], Content.Units[squad.Unit].Price, squad.Level);

    /// <summary>What squads are worth with the wounds they have. Prices are measured in battles, so this tells who should win.</summary>
    public int StrengthOf(IEnumerable<Squad> squads) => squads.Sum(squad =>
    {
        UnitDef unit = Content.Units[squad.Unit];
        long full = (long)Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level) * unit.Figures;
        return FixedMath.MulDiv(WorthOf(squad), squad.FigureHealth.Sum(), full);
    });

    /// <summary>Share of their experience that a player's ordinary squads keep. The more races a faction mixes, the slower they learn.</summary>
    public int ExperienceShareOf(int owner) =>
        owner == Player.Nobody ? FixedMath.Whole : Content.Rules.ExperienceByRaces[State.Players[owner].Faction.RaceCount - 1];

    public bool IsHostile(int owner, GridPoint point) =>
        ArmyAt(point) is { } army ? army.Owner != owner : SiteAt(point) is { Guards.Count: > 0 } site && site.Owner != owner;

    private bool IsHuman(int player) => player != Player.Nobody && State.Players[player].IsHuman;

    private string? Move(MoveArmy move)
    {
        if (FindArmy(move.Army) is not { } army || army.Owner != State.ActivePlayer)
        {
            return "refusal.not-your-army";
        }

        List<Squad> marching = [.. army.Squads.Where(squad => move.Squads?.Contains(squad.Id) ?? true)];
        if (marching.Count == 0)
        {
            return "refusal.nobody-marches";
        }

        if (PlanTravel(army, move.To, marching) is not { } plan)
        {
            return "refusal.no-path";
        }

        if (plan.ReachableSteps == 0)
        {
            return "refusal.no-movement";
        }

        if (plan.ReachableSteps == plan.Path.Steps.Count && ArmyAt(plan.Path.Destination) is { } host
            && host.Owner == army.Owner && host.Squads.Count + marching.Count > Content.Rules.ArmyMaximumSquads)
        {
            return "refusal.army-full";
        }

        if (marching.Count < army.Squads.Count)
        {
            army = Detach(army, marching);
        }

        foreach (PathStep step in plan.Path.Steps.Take(plan.ReachableSteps))
        {
            marching.ForEach(squad => squad.Movement = Math.Max(0, squad.Movement - step.Cost));
            if (IsHostile(army.Owner, step.Point))
            {
                State.Pending = new PendingBattle(army.Id, step.Point);
                _events.Add(new BattleBegan(army.Id, step.Point));
                return null;
            }

            GridPoint from = army.Position;
            Army? friend = step.Point == plan.Path.Destination ? ArmyAt(step.Point) : null;
            if (friend is not null)
            {
                Merge(army, friend);
                return null;
            }

            army.Position = step.Point;
            _events.Add(new ArmyMoved(army.Id, from, step.Point));
            Occupy(army);
            if (FindArmy(army.Id) is null)
            {
                // Creatures have settled there.
                return null;
            }
        }

        return null;
    }

    /// <returns>The army of those who leave. Until they have taken their first step, it shares the tile with the others.</returns>
    private Army Detach(Army army, List<Squad> leaving)
    {
        Army part = new() { Id = State.TakeId(), Owner = army.Owner, Position = army.Position, Squads = [.. leaving] };
        army.Squads.RemoveAll(leaving.Contains);
        State.Armies.Add(part);
        _events.Add(new ArmySplit(army.Id, part.Id));
        return part;
    }

    private void Merge(Army army, Army into)
    {
        into.Squads.AddRange(army.Squads);
        State.Armies.Remove(army);
        _events.Add(new ArmiesMerged(army.Id, into.Id));
    }

    /// <summary>Takes over an undefended site on the army's tile, also in passing. So an army never stands at a place of others.</summary>
    private int Occupy(Army army)
    {
        if (SiteAt(army.Position) is not { } site || site.Owner == army.Owner)
        {
            return 0;
        }

        bool isLair = PlaceOf(site).Kind == PlaceKind.Lair;
        if (army.Owner == Player.Nobody)
        {
            if (!isLair)
            {
                // Creatures stay where there is something to eat.
                site.Guards.AddRange(army.Squads);
                State.Armies.Remove(army);
                _events.Add(new ArmyDestroyed(army.Id));
            }

            ChangeOwner(site, Player.Nobody);
            return 0;
        }

        int loot = site.Loot;
        State.Players[army.Owner].Gold += loot;
        site.Loot = 0;
        site.EmptyUntil = isLair ? site.EmptyUntil ?? (State.Turn + Wild.DrawRefillTurns(this, site)) : null;
        ChangeOwner(site, army.Owner);
        return loot;
    }

    private void ChangeOwner(Site site, int owner)
    {
        _events.Add(new SiteTaken(site.Id, site.Owner, owner));
        site.Owner = owner;
        site.Recruited = 0;
        site.HasBuilt = false;
    }

    private int SumOfLevels(Site site, Func<BuildingLevel, int> part) =>
        site.Buildings.Sum(building => Content.Buildings[building.Key].Levels.Take(building.Value).Sum(part));

    /// <summary>What buildings do for a whole realm counts once, so the best temple of the player decides.</summary>
    private int BestOfTemples(int player, Func<BuildingLevel, int> part) =>
        State.Sites.Where(site => site.Owner == player).Select(site => SumOfLevels(site, part)).DefaultIfEmpty().Max();

    private string? Recruit(RecruitSquad order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer)
        {
            return "refusal.not-your-place";
        }

        if (!Content.Units.TryGetValue(order.Unit, out UnitDef? unit) || MagicFor(site.Owner, unit) is not { } magic)
        {
            return "refusal.not-for-hire";
        }

        if (magic > MagicOf(site.Owner))
        {
            return "refusal.no-magic";
        }

        if (RecruitsLeftAt(site) == 0)
        {
            return "refusal.no-recruits";
        }

        Player player = State.Players[site.Owner];
        if (player.Gold < unit.Price)
        {
            return "refusal.no-gold";
        }

        // A full army does not close its place, even if it cannot move away. The recruits gather next to it.
        Army? army = ArmyAt(site.Position);
        GridPoint? position = army is null || army.Squads.Count < Content.Rules.ArmyMaximumSquads ? site.Position : FreeTileBeside(site.Position, site.Position);
        if (position is null)
        {
            return "refusal.army-full";
        }

        player.Gold -= unit.Price;
        site.Recruited++;
        Squad squad = Squad.Fresh(Content, State.TakeId(), unit.Id, LevelOfRecruits(site.Owner));
        if (army?.Position != position)
        {
            army = new Army { Id = State.TakeId(), Owner = site.Owner, Position = position.Value, Squads = [] };
            State.Armies.Add(army);
        }

        army.Squads.Add(squad);
        _events.Add(new SquadRecruited(site.Owner, site.Id, army.Id, army.Position, squad.Id, unit.Id));
        return null;
    }

    private string? Construct(ConstructBuilding order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer)
        {
            return "refusal.not-your-place";
        }

        if (BuildingsFor(site).FirstOrDefault(building => building.Id == order.Building) is not { } building || NextLevelOf(site, building) is not { } next)
        {
            return "refusal.nothing-to-build";
        }

        if (site.HasBuilt)
        {
            return "refusal.has-built";
        }

        Player player = State.Players[site.Owner];
        if (player.Gold < next.Price)
        {
            return "refusal.no-gold";
        }

        player.Gold -= next.Price;
        site.HasBuilt = true;
        site.Buildings[building.Id] = site.Buildings.GetValueOrDefault(building.Id) + 1;
        _events.Add(new BuildingFinished(site.Owner, site.Id, building.Id, site.Buildings[building.Id]));
        return null;
    }

    private string? FightPending()
    {
        if (State.Pending is not { } pending)
        {
            return "refusal.no-battle";
        }

        Battle battle = CreatePendingBattle();
        BattleAi.PlayOut(battle);
        Finish(battle, pending);
        return null;
    }

    private void Finish(Battle battle, PendingBattle pending)
    {
        Army attacker = FindArmy(pending.AttackingArmy)!;
        Army? defendingArmy = ArmyAt(pending.Target);
        Site? site = defendingArmy is null ? SiteAt(pending.Target) : null;
        List<Squad> defenders = DefendersAt(pending.Target);
        int defender = OwnerAt(pending.Target);

        // Experience follows the worth of what the other side lost, whoever won and however it was fought.
        int attackerStrength = StrengthOf(attacker.Squads);
        int defenderStrength = StrengthOf(defenders);
        WriteBack(battle, Battle.Attacker, attacker.Squads);
        WriteBack(battle, Battle.Defender, defenders);
        int attackerLosses = attackerStrength - StrengthOf(attacker.Squads);
        int defenderLosses = defenderStrength - StrengthOf(defenders);
        int attackerExperience = Reward(attacker.Owner, attacker.Squads, defenderLosses);
        int defenderExperience = Reward(defender, defenders, attackerLosses);

        State.Pending = null;
        State.BattleCount++;
        int loot = 0;
        if (battle.Outcome == BattleOutcome.AttackerWins && attacker.Squads.Count > 0)
        {
            loot = ClearTarget(attacker, defendingArmy, site, pending.Target);
        }
        else
        {
            attacker.Squads.ForEach(squad => squad.Movement = 0);
        }

        _events.Add(new BattleResolved(
            attacker.Owner, defender, pending.Target, battle.Outcome, attackerExperience, defenderExperience, loot));
        RemoveIfEmpty(attacker);
        RemoveIfEmpty(defendingArmy);
        if (attacker.Squads.Count > 0 && State.Armies.Find(army => army != attacker && army.Position == attacker.Position) is { } others)
        {
            // Those who marched off to attack did not get away from the others, so they are one army again.
            Merge(attacker, others);
        }

        CheckDefeats();
    }

    private int ClearTarget(Army attacker, Army? defendingArmy, Site? site, GridPoint target)
    {
        site?.Guards.Clear();
        if (defendingArmy is { Squads.Count: > 0 })
        {
            if (RefugeOf(defendingArmy, attacker) is { } refuge)
            {
                _events.Add(new ArmyMoved(defendingArmy.Id, target, refuge));
                defendingArmy.Position = refuge;
                defendingArmy.HasFled = true;
            }
            else
            {
                defendingArmy.Squads.Clear();
            }
        }

        RemoveIfEmpty(defendingArmy);
        if (IsHostile(attacker.Owner, target))
        {
            // The army outside a garrisoned place has fallen. The garrison still holds.
            return 0;
        }

        _events.Add(new ArmyMoved(attacker.Id, attacker.Position, target));
        attacker.Position = target;
        return Occupy(attacker);
    }

    /// <summary>Where a beaten army flees to. Leaving a battle at once costs nothing, so nobody gets away twice between two turns of their own.</summary>
    private GridPoint? RefugeOf(Army army, Army winner) => army.HasFled ? null : FreeTileBeside(army.Position, winner.Position);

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

    private List<SquadSetup> Setups(List<Squad> squads, int owner)
    {
        IReadOnlyList<SpellDef> spells = owner == Player.Nobody ? [] : [.. SpellsOf(owner).Where(spell => spell.Magic <= MagicOf(owner))];
        return [.. squads.Select(squad => new SquadSetup(
            squad.Id, Content.Units[squad.Unit], squad.Level, [.. squad.FigureHealth], squad.Mana, Content.Units[squad.Unit].Mana > 0 ? spells : []))];
    }

    private static void WriteBack(Battle battle, int side, List<Squad> squads)
    {
        bool hasLost = battle.Outcome == (side == Battle.Attacker ? BattleOutcome.DefenderWins : BattleOutcome.AttackerWins);
        List<BattleSquad> ours = [.. battle.Squads.Where(squad => squad.Side == side)];
        bool canCarry = !hasLost && ours.Exists(squad => squad.Figures.Any(figure => figure.IsAlive));
        foreach (BattleSquad fought in ours)
        {
            Squad squad = squads.Single(candidate => candidate.Id == fought.SquadId);
            squad.Mana = fought.Mana;
            squad.FigureHealth.Clear();
            squad.FigureHealth.AddRange(fought.Figures.Where(figure => figure.IsAlive).Select(figure => figure.Health));
            if (canCarry && squad.FigureHealth.Count == 0 && fought.Unit.Role == UnitRole.Champion)
            {
                // Only those who have to leave the field in a hurry leave their champion behind.
                squad.FigureHealth.Add(1);
            }
        }

        squads.RemoveAll(squad => squad.FigureHealth.Count == 0);
    }

    private int Reward(int owner, List<Squad> squads, int total)
    {
        if (squads.Count == 0 || total <= 0)
        {
            return 0;
        }

        int each = total / squads.Count;
        foreach (Squad squad in squads)
        {
            UnitDef unit = Content.Units[squad.Unit];
            squad.Experience += unit.Role == UnitRole.Champion ? each : FixedMath.ApplyBasisPoints(each, ExperienceShareOf(owner));
            int level = Combat.LevelFor(Content.Rules, unit, squad.Experience);
            if (level <= squad.Level)
            {
                continue;
            }

            // New health is added to each figure, so a level never makes a wounded squad worse off.
            int gained = Combat.AtLevel(Content.Rules, unit, unit.Health, level) - Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level);
            for (int figure = 0; figure < squad.FigureHealth.Count; figure++)
            {
                squad.FigureHealth[figure] += gained;
            }

            squad.Level = level;
            _events.Add(new SquadLevelled(squad.Id, level));
        }

        return each;
    }

    private void RemoveIfEmpty(Army? army)
    {
        if (army is { Squads.Count: 0 } && State.Armies.Remove(army))
        {
            _events.Add(new ArmyDestroyed(army.Id));
        }
    }

    private void CheckDefeats()
    {
        for (int index = 0; index < State.Players.Count; index++)
        {
            Player player = State.Players[index];
            if (!player.IsDefeated && ArmyOfLord(index) is null)
            {
                player.IsDefeated = true;
                _events.Add(new PlayerDefeated(index));
                Disband(index);
            }
        }

        int[] standing = [.. Enumerable.Range(0, State.Players.Count).Where(index => !State.Players[index].IsDefeated)];
        if (standing.Length < 2)
        {
            // All hits of a tick land together, so the last two armies can destroy each other.
            State.Winner = standing.Length == 1 ? standing[0] : Player.Nobody;
            _events.Add(new CampaignEnded(State.Winner.Value));
        }
    }

    /// <summary>Nobody follows a player without a lord. Their places still have guards, but no owner.</summary>
    private void Disband(int player)
    {
        foreach (Army army in State.Armies.Where(army => army.Owner == player).ToList())
        {
            State.Armies.Remove(army);
            _events.Add(new ArmyDestroyed(army.Id));
        }

        foreach (Site site in State.Sites.Where(site => site.Owner == player))
        {
            ChangeOwner(site, Player.Nobody);
        }
    }

    private string? EndCurrentTurn()
    {
        int next = State.ActivePlayer + 1;
        while (next < State.Players.Count && State.Players[next].IsDefeated)
        {
            next++;
        }

        if (next == State.Players.Count)
        {
            State.ActivePlayer = Player.Nobody;
            BeginWildTurn();
            return null;
        }

        State.Turn += State.ActivePlayer == Player.Nobody ? 1 : 0;
        State.ActivePlayer = next;
        BeginTurn(next);
        return null;
    }

    /// <summary>Guards and bands rest, then the lairs stir.</summary>
    private void BeginWildTurn()
    {
        Refresh(Player.Nobody);
        foreach (Squad squad in State.Sites.SelectMany(site => site.Guards).Concat(State.Armies.Where(army => army.Owner == Player.Nobody).SelectMany(army => army.Squads)))
        {
            Heal(squad, Content.Rules.HealingPerTurn);
        }

        Wild.StirLairs(this, _events);
    }

    /// <summary>The armies of a player can march again, and flee again.</summary>
    private void Refresh(int owner)
    {
        foreach (Army army in State.Armies.Where(army => army.Owner == owner))
        {
            army.HasFled = false;
            army.Squads.ForEach(squad => (squad.Movement, squad.Mana) = (Content.Units[squad.Unit].March, FullMana(owner, squad)));
        }
    }

    private void BeginTurn(int active)
    {
        Refresh(active);

        // The game starts with everyone rested and paid. Otherwise those who move later would pay once more.
        bool isPaid = State.Turn == 1 || PayAndRest(active);
        _events.Add(new TurnBegan(State.Turn, active, isPaid));
    }

    /// <returns>False when the gold was not enough. Then it is gone, and nobody heals.</returns>
    private bool PayAndRest(int active)
    {
        foreach (Site site in State.Sites.Where(site => site.Owner == active))
        {
            site.Recruited = 0;
            site.HasBuilt = false;
            GatherGarrison(site);
        }

        Player player = State.Players[active];
        int gold = player.Gold + IncomeOf(active) - UpkeepOf(active);
        player.Gold = Math.Max(0, gold);
        if (gold < 0)
        {
            return false;
        }

        foreach (Army army in State.Armies.Where(army => army.Owner == active))
        {
            int shelter = SiteAt(army.Position) is { } site && site.Owner == active ? PlaceOf(site).Healing : 0;
            army.Squads.ForEach(squad => Heal(squad, Content.Rules.HealingPerTurn + shelter));
        }

        return true;
    }

    /// <summary>One missing squad arrives every turn, until the garrison of the place is complete.</summary>
    private void GatherGarrison(Site site)
    {
        List<Squad> present = [.. site.Guards];
        IEnumerable<SquadSpec> behindWalls = site.Buildings.OrderBy(building => building.Key, StringComparer.Ordinal)
            .SelectMany(building => Content.Buildings[building.Key].Levels.Take(building.Value)).SelectMany(level => level.Garrison ?? []);
        foreach (SquadSpec wanted in PlaceOf(site).Garrison.Concat(behindWalls))
        {
            if (present.Find(squad => squad.Unit == wanted.Unit) is { } found)
            {
                present.Remove(found);
            }
            else
            {
                site.Guards.Add(Squad.Fresh(Content, State.TakeId(), wanted.Unit, wanted.Level));
                return;
            }
        }
    }

    /// <summary>Living figures recover first. What is left over brings fallen ones back, so a surviving squad regrows.</summary>
    /// <param name="share">Part of the squad's full health, in basis points.</param>
    private void Heal(Squad squad, int share)
    {
        UnitDef unit = Content.Units[squad.Unit];
        int full = Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level);
        int healing = FixedMath.ApplyBasisPoints(full * unit.Figures, share);
        for (int figure = 0; figure < squad.FigureHealth.Count; figure++)
        {
            int given = Math.Min(healing, full - squad.FigureHealth[figure]);
            squad.FigureHealth[figure] += given;
            healing -= given;
        }

        while (healing > 0 && squad.FigureHealth.Count < unit.Figures)
        {
            int given = Math.Min(healing, full);
            squad.FigureHealth.Add(given);
            healing -= given;
        }
    }
}
