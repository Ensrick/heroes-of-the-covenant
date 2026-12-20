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

    /// <summary>Player who would defend a tile, or <see cref="Player.Nobody"/>.</summary>
    public int OwnerAt(GridPoint point) => ArmyAt(point)?.Owner ?? SiteAt(point)?.Owner ?? Player.Nobody;

    /// <summary>The army on a tile, or else the guards of the site there. Empty when nobody would defend it.</summary>
    public List<Squad> DefendersAt(GridPoint point) => ArmyAt(point)?.Squads ?? SiteAt(point)?.Guards ?? [];

    /// <summary>The slowest squad sets the pace.</summary>
    public int FullMovement(Army army) => army.Squads.Min(squad => Content.Units[squad.Unit].March);

    /// <summary>What moving would do, for showing the path before committing to it.</summary>
    public TravelPlan? PlanTravel(Army army, GridPoint to)
    {
        GridPoint destination = Map.Grid.Wrap(to);
        TravelPath? path = Pathfinder.Find(Map, army.Position, destination, point => IsHostile(army.Owner, point));
        if (path is null)
        {
            return null;
        }

        int movement = army.Movement;
        bool isRested = movement == FullMovement(army);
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

        // Stopping halfway on a friendly army's tile is not possible, except at the end, where they merge.
        while (steps > 0 && steps < path.Steps.Count && ArmyAt(path.Steps[steps - 1].Point) is not null)
        {
            steps--;
        }

        return new TravelPlan(path, steps, IsHostile(army.Owner, destination));
    }

    /// <summary>Sets up the battle that is waiting. The same campaign always produces the same battlefield and dice.</summary>
    public Battle CreatePendingBattle()
    {
        PendingBattle pending = State.Pending ?? throw new InvalidOperationException("No battle is waiting.");
        Army attacker = FindArmy(pending.AttackingArmy)!;
        List<Squad> defenders = DefendersAt(pending.Target);
        Arena arena = ArenaFactory.Create(Rng.ForPurpose(State.Seed, "arena", State.BattleCount));
        Rng dice = Rng.ForPurpose(State.Seed, "battle", State.BattleCount);
        return new Battle(Content.Rules, arena, Setups(attacker.Squads), Setups(defenders), dice);
    }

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

    private string? Move(MoveArmy move)
    {
        if (FindArmy(move.Army) is not { } army || army.Owner != State.ActivePlayer)
        {
            return "refusal.not-your-army";
        }

        if (PlanTravel(army, move.To) is not { } plan)
        {
            return "refusal.no-path";
        }

        if (plan.ReachableSteps == 0)
        {
            return "refusal.no-movement";
        }

        foreach (PathStep step in plan.Path.Steps.Take(plan.ReachableSteps))
        {
            army.Movement = Math.Max(0, army.Movement - step.Cost);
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
        }

        Occupy(army);
        return null;
    }

    private void Merge(Army army, Army into)
    {
        int room = Content.Rules.ArmyMaximumSquads - into.Squads.Count;
        List<Squad> joining = [.. army.Squads.Take(room)];
        if (joining.Count == 0)
        {
            return;
        }

        into.Squads.AddRange(joining);
        into.Movement = Math.Min(into.Movement, army.Movement);
        army.Squads.RemoveAll(joining.Contains);
        if (army.Squads.Count == 0)
        {
            State.Armies.Remove(army);
            _events.Add(new ArmiesMerged(army.Id, into.Id));
        }
    }

    /// <summary>Takes over an undefended site on the army's tile.</summary>
    private int Occupy(Army army)
    {
        if (SiteAt(army.Position) is not { } site || site.Owner == army.Owner)
        {
            return 0;
        }

        int loot = site.Loot;
        site.Owner = army.Owner;
        site.Loot = 0;
        State.Players[army.Owner].Gold += loot;
        return loot;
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
            attacker.Movement = 0;
        }

        _events.Add(new BattleResolved(
            attacker.Owner, defender, pending.Target, battle.Outcome, attackerExperience, defenderExperience, loot));
        RemoveIfEmpty(attacker);
        if (defendingArmy is not null)
        {
            RemoveIfEmpty(defendingArmy);
        }

        CheckDefeats();
    }

    private int ClearTarget(Army attacker, Army? defendingArmy, Site? site, GridPoint target)
    {
        site?.Guards.Clear();
        if (defendingArmy is { Squads.Count: > 0 })
        {
            if (FreeTileBeside(target, attacker.Position) is { } refuge)
            {
                _events.Add(new ArmyMoved(defendingArmy.Id, target, refuge));
                defendingArmy.Position = refuge;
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

    /// <summary>Where a beaten army flees to: a free tile, as far from the attacker as possible.</summary>
    private GridPoint? FreeTileBeside(GridPoint point, GridPoint awayFrom)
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

    private List<SquadSetup> Setups(List<Squad> squads) =>
        [.. squads.Select(squad => new SquadSetup(squad.Id, Content.Units[squad.Unit], squad.Level, [.. squad.FigureHealth]))];

    private static void WriteBack(Battle battle, int side, List<Squad> squads)
    {
        foreach (BattleSquad fought in battle.Squads.Where(squad => squad.Side == side))
        {
            Squad squad = squads.Single(candidate => candidate.Id == fought.SquadId);
            squad.FigureHealth.Clear();
            squad.FigureHealth.AddRange(fought.Figures.Where(figure => figure.IsAlive).Select(figure => figure.Health));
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
            if (!player.IsDefeated && !State.Armies.Exists(army => army.Owner == index))
            {
                player.IsDefeated = true;
                _events.Add(new PlayerDefeated(index));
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

    private string? EndCurrentTurn()
    {
        do
        {
            State.ActivePlayer++;
            if (State.ActivePlayer == State.Players.Count)
            {
                State.ActivePlayer = 0;
                State.Turn++;
                State.Sites.ForEach(site => site.Guards.ForEach(Heal));
            }
        }
        while (State.Players[State.ActivePlayer].IsDefeated);

        foreach (Army army in State.Armies.Where(army => army.Owner == State.ActivePlayer))
        {
            army.Movement = FullMovement(army);
            army.Squads.ForEach(Heal);
        }

        _events.Add(new TurnBegan(State.Turn, State.ActivePlayer));
        return null;
    }

    /// <summary>Living figures recover first. What is left over brings fallen ones back, so a surviving squad regrows.</summary>
    private void Heal(Squad squad)
    {
        UnitDef unit = Content.Units[squad.Unit];
        int full = Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level);
        int healing = FixedMath.ApplyBasisPoints(full * unit.Figures, Content.Rules.HealingPerTurn);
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
