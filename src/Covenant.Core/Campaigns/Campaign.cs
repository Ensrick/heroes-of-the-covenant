using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>The campaign itself. It carries out commands by the rules of the world map.</summary>
public sealed partial class Campaign(GameContent content, WorldMap map, CampaignState state) : CampaignView(content, map, state)
{
    private readonly List<CampaignEvent> _events = [];

    /// <summary>
    /// What somebody has looked at in this turn, from where and how far. Land never changes, so looking there again shows
    /// nothing new.
    /// </summary>
    private readonly HashSet<(int Player, GridPoint Centre, int Distance)> _explored = [];
    private int _turnExplored;

    /// <summary>
    /// The world as each player knows it, and how many of their discoveries are on it. Another campaign with the same state may
    /// have led them there, so this never takes for granted that they were made here.
    /// </summary>
    private readonly Dictionary<int, (WorldMap Map, int Discoveries)> _drawn = [];

    /// <summary>Shows every player their homeland, and lets the creatures know of the lairs that are still empty. Only a new campaign needs this.</summary>
    public void Begin()
    {
        foreach (Site lair in State.Sites.Where(site => site.Guards.Count == 0 && PlaceOf(site).Kind == PlaceKind.Lair))
        {
            lair.EmptyUntil = State.Turn + Wild.DrawRefillTurns(this, lair);
        }

        for (int player = 0; player < State.Players.Count; player++)
        {
            // Whoever sets out with the lord comes from the capital, where all of them stand now.
            AdoptStrangers(player);
            foreach (Army army in State.Armies.Where(army => army.Owner == player))
            {
                Explore(player, army.Position, Content.Rules.Sight.Homeland);
            }

            Knowledge knowledge = State.Players[player].Knowledge;
            foreach (Site site in State.Sites.Where(site => knowledge.IsExplored(Map.Grid.IndexOf(site.Position))))
            {
                knowledge.Remember(State.Turn, site);
            }
        }

        LookAround();
        FollowPlan();
        BeginChronicles();
    }

    /// <summary>The campaign as a player knows it right now. Ask again after every command.</summary>
    public PlayerView ViewOf(int player) => new(this, player);

    /// <summary>The campaign as it really is, for a player whose game is over and who looks back at it.</summary>
    public PlayerView RevealTo(int player) => State.Winner is not null || State.Players[player].IsDefeated ? new(this, player, isRevealed: true)
        : throw new InvalidOperationException("Nobody may see everything who can still play.");

    /// <summary>What a player knows of what another one knows. All views share it, because it takes room for the whole world.</summary>
    internal Knowledge NoKnowledge => field ??= Knowledge.None(Map.Grid.Count);

    /// <summary>The world as a player knows it right now. Most of it is as before, so only what is new gets drawn.</summary>
    internal WorldMap MapOf(int player)
    {
        Knowledge knowledge = State.Players[player].Knowledge;
        int discoveries = knowledge.Discoveries.Count;
        if (!_drawn.TryGetValue(player, out (WorldMap Map, int Discoveries) drawn))
        {
            drawn = (new WorldMap(Map.Grid, [.. Enumerable.Range(0, Map.Grid.Count).Select(tile => knowledge.IsExplored(tile) ? Map.TerrainAt(tile) : PlayerView.Unexplored)]), discoveries);
            _drawn[player] = drawn;
        }
        else if (drawn.Discoveries < discoveries)
        {
            drawn = (drawn.Map.With([.. knowledge.Discoveries.Skip(drawn.Discoveries).Select(tile => (tile, Map.TerrainAt(tile)))]), discoveries);
            _drawn[player] = drawn;
        }

        return drawn.Map;
    }

    public CommandResult Execute(CampaignCommand command)
    {
        _events.Clear();
        string? refusal = State switch
        {
            { Winner: not null } => "refusal.game-over",
            { Pending: not null } when command is not (FightAutomatically or ArrangeArmy) => "refusal.battle-pending",
            _ => command switch
            {
                MoveArmy move => Move(move),
                RideOut order => Send(order),
                Besiege order => Begin(order),
                SackPlace order => Sack(order),
                ArrangeArmy order => Arrange(order),
                RecruitSquad order => Recruit(order),
                ConstructBuilding order => Construct(order),
                GrowSettlement order => Grow(order),
                CallOffBuilding order => CallOff(order),
                SetGoal order => Aim(order),
                KeepFollowers order => Keep(order),
                PromoteLord order => Promote(order),
                LearnSkill order => Learn(order),
                StudySkill order => Begin(order),
                SendFollowers order => Send(order),
                EnlistGuard order => Enlist(order),
                HireMercenary order => Hire(order),
                BuyArtifact order => Buy(order),
                BuySet order => Buy(order),
                BuyTrade order => Deal(order),
                HireOnTheRoad order => Hire(order),
                BuyArtifactOnTheRoad order => Buy(order),
                BuySetOnTheRoad order => Buy(order),
                BuyTradeOnTheRoad order => Deal(order),
                DirectFollowers order => Direct(order),
                AssignWorkers order => Assign(order),
                GiveSet order => Give(order),
                ForgeKit order => Forge(order),
                EnchantKit order => Enchant(order),
                HealArmy order => Heal(order),
                Scry order => Look(order),
                BringBackHero order => BringBack(order),
                DoDeed order => Do(order),
                FightAutomatically => FightPending(),
                EndTurn => EndCurrentTurn(),
                _ => throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command)),
            },
        };
        if (refusal is null)
        {
            SeeWhatFollows();
        }

        return new CommandResult(refusal, [.. _events]);
    }

    /// <summary>What happens by itself after everything that somebody has done, and after every battle, whoever led it.</summary>
    private void SeeWhatFollows()
    {
        WelcomeCastles();
        ThankArmies();
        ComeHome();
        LiftSieges();
        LookAround();
        FollowPlan();
        KeepChronicles();
    }

    /// <summary>Sets up the battle that is waiting. The same campaign always produces the same battlefield and dice.</summary>
    public Battle CreatePendingBattle()
    {
        PendingBattle pending = State.Pending ?? throw new InvalidOperationException("No battle is waiting.");
        Army attacker = FindArmy(pending.AttackingArmy)!;
        return EncounterAt(pending.Target, attacker.Squads, attacker.Owner).Begin(State.Seed, State.BattleCount);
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
        SeeWhatFollows();
        return new CommandResult(null, [.. _events]);
    }

    /// <summary>
    /// After everything that happens, nobody studies any more who has left their school, whoever has joined shows what they are best at, and all
    /// players learn what they can see. Word of a loss always reaches the last owner.
    /// </summary>
    private void LookAround()
    {
        EndStudies();
        NameSpecializations();
        foreach (CampaignEvent happened in _events)
        {
            (string? lost, int from) = happened switch
            {
                SiteTaken taken => (taken.Site, taken.From),
                LairFilled filled => (filled.Site, filled.From),
                _ => (null, Player.Nobody),
            };
            if (from != Player.Nobody)
            {
                State.Players[from].Knowledge.Remember(State.Turn, State.Sites.Single(site => site.Id == lost));
            }
        }

        for (int player = 0; player < State.Players.Count; player++)
        {
            LookAround(player);
        }
    }

    /// <summary>A player remembers everything that they see right now, and what their spies know.</summary>
    /// <returns>Whether there is something among it that can open a way, or close one.</returns>
    private bool LookAround(int player)
    {
        bool isNew = false;
        Lookout lookout = new(this, player);
        foreach ((GridPoint position, int sight) in lookout.Watchers)
        {
            isNew |= Explore(player, position, sight);
        }

        foreach (Site site in State.Sites.Where(site => site.Owner != player && lookout.Sees(site.Position)))
        {
            isNew |= State.Players[player].Knowledge.Remember(State.Turn, site);
            isNew |= IsAtPeace(site) && HearOfLand(player, site);
        }

        State.Players[player].Knowledge.Remember(State.Armies.FindAll(army => army.Owner != player && lookout.Sees(army)), lookout.Sees);
        return isNew | AskSpies(player, lookout);
    }

    private bool Explore(int player, GridPoint centre, int distance)
    {
        if (_turnExplored != State.Turn)
        {
            _explored.Clear();
            _turnExplored = State.Turn;
        }

        if (!_explored.Add((player, centre, distance)))
        {
            return false;
        }

        bool isNew = false;
        foreach (GridPoint point in Map.Grid.TilesWithin(centre, distance))
        {
            isNew |= State.Players[player].Knowledge.See(State.Turn, Map.Grid.IndexOf(point));
        }

        return isNew;
    }

    private string? Move(MoveArmy move)
    {
        // Castles decide for themselves, after everybody has had their turn.
        if (FindArmy(move.Army) is not { } army || (army.Castle is null ? army.Owner : Player.Nobody) != State.ActivePlayer)
        {
            return FindArmy(move.Army) is { Castle: not null } riders && riders.Owner == State.ActivePlayer ? "refusal.riders" : "refusal.not-your-army";
        }

        List<Squad> marching = [.. army.Squads.Where(squad => move.Squads?.Contains(squad.Id) ?? true)];
        if (marching.Count == 0)
        {
            return "refusal.nobody-marches";
        }

        // The path is the one that the player has seen, even if it leads into the unknown.
        CampaignView known = KnownTo(army.Owner);
        if (known.AreRidersInTheWay(army, Map.Grid.Wrap(move.To)))
        {
            return "refusal.riders";
        }

        if (known.PlanTravel(army, move.To, marching) is not { } plan)
        {
            return "refusal.no-path";
        }

        if (plan is { EndsAtGate: true, Steps: 0 })
        {
            return known.IsAtPeace(known.SiteAt(plan.Path.Destination)!) ? "refusal.at-peace" : "refusal.siege";
        }

        if (plan.ReachableSteps == 0)
        {
            return "refusal.no-movement";
        }

        if (marching.Count < army.Squads.Count)
        {
            army = Detach(army, marching);
        }

        // Also if they only attack somebody next to the town and come back to it.
        marching.ForEach(squad => EndStudy(army.Owner, squad));

        while (plan is { ReachableSteps: > 0 } && March(army, plan, known))
        {
            plan = KnownTo(army.Owner).PlanTravel(army, move.To);
        }

        return null;
    }

    /// <summary>The creatures that roam the world need no view of their own, because they only notice what is close to them.</summary>
    private CampaignView KnownTo(int owner) => owner == Player.Nobody ? this : ViewOf(owner);

    /// <param name="known">What the player knew when they gave the order.</param>
    /// <returns>Whether the army could go on, but has seen something that can change its way.</returns>
    private bool March(Army army, TravelPlan plan, CampaignView known)
    {
        foreach (PathStep step in plan.Path.Steps.Take(plan.ReachableSteps))
        {
            // Whoever did not know of the castle looks for another way as soon as they see it.
            if (SiteAt(step.Point) is { } inTheWay && (IsAtPeace(inTheWay) || IsShutTo(army.Owner, inTheWay)))
            {
                return false;
            }

            army.Squads.ForEach(squad => squad.Movement = Math.Max(0, squad.Movement - step.Cost));
            if (IsHostile(army.Owner, step.Point))
            {
                State.Pending = new PendingBattle(army.Id, step.Point);
                _events.Add(new BattleBegan(army.Id, step.Point));
                return false;
            }

            if (step.Point == plan.Path.Destination && army.Castle is null && ArmyAt(step.Point) is { } friend)
            {
                Merge(army, friend);
                TakeArtifacts(friend);
                return false;
            }

            GridPoint from = army.Position;
            army.Position = step.Point;
            _events.Add(new ArmyMoved(army.Id, from, step.Point));
            bool isConquest = SiteAt(army.Position) is { } place && place.Owner != army.Owner && !Raids.PassesBy(this, army, place);
            Occupy(army);
            if (isConquest)
            {
                CheckDefeats();
            }

            if (State.Winner is not null || FindArmy(army.Id) is null || (isConquest && army.IsGoingHome))
            {
                // It was the last town of the last rival, or creatures have settled there, or raiders have done what they came for.
                return false;
            }

            // Nobody can stop where a friend stands, but friends have already seen everything that is close to them.
            if (army.Owner == Player.Nobody || State.Armies.Exists(other => other != army && other.Position == army.Position))
            {
                continue;
            }

            bool isNew = LookAround(army.Owner);
            bool isInterrupted = FollowPlan();
            if (FindSurprise(army.Owner, plan.Path.Destination, known) is { } surprise)
            {
                _events.Add(new ArmyHalted(army.Id, surprise));
                return false;
            }

            if (isNew || isInterrupted)
            {
                return !isInterrupted;
            }
        }

        return false;
    }

    /// <summary>Where a player sees an army that they did not know of, or their goal if its guards are stronger than they knew.</summary>
    private GridPoint? FindSurprise(int player, GridPoint goal, CampaignView known)
    {
        Lookout lookout = new(this, player);
        if (State.Armies.Find(army => army.Owner != player && known.FindArmy(army.Id) is null && lookout.Sees(army)) is { } stranger)
        {
            return stranger.Position;
        }

        return SiteAt(goal) is { } site && site.Owner != player && lookout.Sees(goal) && StrengthOf(site.Defenders()) > StrengthOf(known.SiteAt(goal)?.Defenders() ?? [])
            ? goal : null;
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

    /// <summary>Whoever comes to others stands behind them in the order of the army, and keeps their own order.</summary>
    private void Merge(Army army, Army into)
    {
        into.Squads.AddRange(army.Squads);
        State.Armies.Remove(army);
        _events.Add(new ArmiesMerged(army.Id, into.Id));
    }

    /// <summary>Takes over an undefended site on the army's tile, also in passing. So an army never stands at a place of others.</summary>
    private int Occupy(Army army)
    {
        TakeArtifacts(army);
        if (SiteAt(army.Position) is not { } site || site.Owner == army.Owner)
        {
            return 0;
        }

        bool isLair = PlaceOf(site).Kind == PlaceKind.Lair;
        if (army is { Owner: Player.Nobody, Castle: not null })
        {
            if (!Raids.PassesBy(this, army, site))
            {
                Raid(army, site);
            }

            return 0;
        }

        if (army.Owner == Player.Nobody)
        {
            if (!isLair)
            {
                // Creatures stay where there is something to eat.
                site.Guards.AddRange(army.Squads);
                site.Folk = army.Folk;
                State.Armies.Remove(army);
                _events.Add(new ArmyDestroyed(army.Id));
            }

            int victim = site.Owner;
            ChangeOwner(site, Player.Nobody);
            Scatter(site, victim);
            return 0;
        }

        if (isLair && !State.Players[army.Owner].Cleared.Contains(site.Id))
        {
            State.Players[army.Owner].Cleared.Add(site.Id);
        }

        if (isLair && site.EmptyUntil is null)
        {
            Owe(site, army.Owner);
        }

        int loot = site.Loot + FixedMath.ApplyBasisPoints(site.Loot, BenefitsOf(army.Squads).Sum(benefit => benefit.Loot));
        Earn(army.Owner, loot, GoldReason.Loot, to: army);
        site.Loot = 0;
        site.EmptyUntil = isLair ? site.EmptyUntil ?? (State.Turn + Wild.DrawRefillTurns(this, site)) : null;
        site.Folk = isLair ? site.Folk : null;
        int loser = site.Owner;
        ChangeOwner(site, army.Owner);
        Scatter(site, loser);
        site.TakenOn = State.ActivePlayer == army.Owner ? State.Turn : null;
        return loot;
    }

    /// <summary>The new owner has decided nothing here yet, so nobody stays or works because they were told to.</summary>
    private void ChangeOwner(Site site, int owner)
    {
        _events.Add(new SiteTaken(site.Id, site.Owner, owner));
        EndGoal(site);
        site.TakenFrom = site.Owner == Player.Nobody ? site.TakenFrom : site.Owner;
        site.Owner = owner;
        site.Recruited = 0;
        ForgetDeeds(site);
        site.Settled = 0;
        site.KeepsEveryone = false;
        site.TakenOn = null;
        site.Siege = null;
        site.Vision = null;
        site.Work.Clear();
        PassOnWorks(site);
        LoseHome(site);
        LoseRiders(site);
    }

    private string? Recruit(RecruitSquad order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer)
        {
            return "refusal.not-your-place";
        }

        if (site.IsResting)
        {
            return Damaged;
        }

        if (AttitudeAt(site, site.Owner) == Attitude.Hostile)
        {
            return "refusal.hostile";
        }

        if (!Content.Units.TryGetValue(order.Unit, out UnitDef? unit) || !RecruitsAt(site).Contains(unit))
        {
            return "refusal.not-for-hire";
        }

        if (!RecruitableTroops(site).Contains(unit))
        {
            return "refusal.no-building";
        }

        if (RecruitsLeftAt(site) == 0)
        {
            return "refusal.no-recruits";
        }

        if (!HasFollowerFor(site, unit))
        {
            return "refusal.no-followers";
        }

        if (!Pay(site.Owner, PriceAt(site, unit), at: site, by: null))
        {
            return "refusal.no-gold";
        }

        site.Recruited++;
        TakeFollowers(site, unit.TakesFollower ? 1 : 0);
        Squad squad = Newcomer(unit.Id, LevelOfRecruits(site, unit), site.Owner, PeopleOf(site));
        Adopt(squad, site.Owner, site);
        Army army = Gather(site, squad);
        _events.Add(new SquadRecruited(site.Owner, site.Id, army.Id, army.Position, squad.Id, unit.Id));
        return null;
    }

    /// <summary>A new squad of a people. It only says of them what is not the same for the player whom it follows, and nothing if it follows nobody.</summary>
    private Squad Newcomer(string unit, int level, int owner, FactionDef? people)
    {
        FactionDef? ruler = owner == Player.Nobody ? null : State.Players[owner].Faction;
        bool isForeign = ruler is not null && people is not null;
        return Squad.Fresh(
            Content, State.TakeId(), unit, level, isForeign && people!.Faith != ruler!.Faith ? people.Faith : null, isForeign && people!.Culture != ruler!.Culture ? people.Culture : null);
    }

    /// <summary>
    /// A new squad of a place joins the army there, at the end of its order, or forms a new one. A champion among them takes what
    /// lies at the place.
    /// </summary>
    /// <returns>The army that it belongs to now.</returns>
    private Army Gather(Site site, Squad squad)
    {
        if (ArmyAt(site.Position) is { Castle: not null } riders)
        {
            MakeRoom(riders);
        }

        if (ArmyAt(site.Position) is not { } host)
        {
            host = new Army { Id = State.TakeId(), Owner = site.Owner, Position = site.Position, Squads = [] };
            State.Armies.Add(host);
        }

        host.Squads.Add(squad);
        TakeArtifacts(host);
        return host;
    }

    private string? Keep(KeepFollowers order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer || site.Owner == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        if (PlaceOf(site).Kind != PlaceKind.Village)
        {
            return "refusal.nobody-leaves";
        }

        site.KeepsEveryone = order.Everyone;
        return null;
    }

    private string? Promote(PromoteLord order)
    {
        if (State.ActivePlayer == Player.Nobody || ChampionsOf(State.ActivePlayer).All(champion => champion.Id != order.Squad))
        {
            return "refusal.not-your-champion";
        }

        Player player = State.Players[State.ActivePlayer];
        if (player.Lord is not null)
        {
            return "refusal.has-lord";
        }

        player.Lord = order.Squad;
        _events.Add(new LordPromoted(State.ActivePlayer, order.Squad));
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
        Site? site = SiteAt(pending.Target);
        List<Squad> defenders = DefendersAt(pending.Target);
        int defender = OwnerAt(pending.Target);
        int home = site?.Home.Count ?? 0;
        SquadSpec? captive = site is null || attacker.Owner == Player.Nobody ? null : CaptiveOf(site);
        Kit? set = site is null || attacker.Owner == Player.Nobody ? null : SetOf(site);

        // Experience follows the worth of what the other side lost, whoever won and however it was fought. Everybody who was on
        // the field has the same share in it. The fallen take theirs with them, but whoever was only injured learns as well.
        int attackerWorth = WorthLeftOf(attacker.Squads);
        int defenderWorth = WorthLeftOf(defenders);
        (ArmyForce attacking, ArmyForce defending) = (ForceOf(attacker.Squads), ForceOf(defenders));
        WriteBack(battle, Battle.Attacker, attacker.Squads);
        WriteBack(battle, Battle.Defender, defenders);
        List<Squad> fought = [.. attacker.Squads, .. defenders];
        HashSet<int> injured = [.. battle.Squads.Where(battle.Recovers).Select(squad => squad.SquadId)];
        foreach (List<Squad>? group in new[] { attacker.Squads, defenders, defendingArmy?.Squads, site?.Guards, site?.Home, site?.Riders })
        {
            group?.RemoveAll(squad => squad.FigureHealth.Count == 0);
        }

        if (site is not null)
        {
            MissHome(site, home);
        }

        KeepNewSets(attacker);
        int attackerLosses = attackerWorth - WorthLeftOf(attacker.Squads);
        int defenderLosses = defenderWorth - WorthLeftOf(defenders);
        Dictionary<int, int> learned = [];
        int attackerExperience = Reward(attacker.Owner, attacker.Squads, OnTheField(battle, Battle.Attacker), defenderLosses, learned);
        int defenderExperience = Reward(defender, defenders, OnTheField(battle, Battle.Defender), attackerLosses, learned);

        // Whatever level they have reached now, they lie there with the last of their strength.
        fought.Where(squad => injured.Contains(squad.Id)).ToList().ForEach(LeaveBarelyAlive);

        State.Pending = null;
        State.BattleCount++;
        int loot = 0;
        if (battle.Outcome == BattleOutcome.AttackerWins && attacker.Squads.Count > 0)
        {
            loot = ClearTarget(attacker, defendingArmy, site, pending.Target);
            if (captive is not null)
            {
                Free(captive, site!);
            }

            if (set is not null)
            {
                Find(set, site!, attacker);
            }
        }
        else
        {
            attacker.Squads.ForEach(squad => squad.Movement = 0);
        }

        Remember(attacker.Owner, fought.Take(attacking.Squads));
        Remember(defender, fought.Skip(attacking.Squads));

        // Without a winner the attacker withdraws, and whoever is left of the defenders holds the field.
        bool hasDefenders = !battle.HasLost(Battle.Defender) && defenders.Count > 0;
        Inherit(
            battle.Outcome switch
            {
                BattleOutcome.AttackerWins => attacker,
                BattleOutcome.DefenderWins => defendingArmy,
                _ => null,
            },
            [.. battle.HasLost(Battle.Defender) ? [] : fought.Take(attacking.Squads), .. hasDefenders ? [] : fought.Skip(attacking.Squads)]);
        _events.Add(new BattleResolved(
            attacker.Owner, defender, pending.Target, battle.Outcome, attackerExperience, defenderExperience, loot,
            [.. fought.Select(squad => SquadLeft.Of(squad) with { IsInjured = injured.Contains(squad.Id) })])
        {
            Attacking = attacking.After(fought.Take(attacking.Squads)),
            Defending = defending.After(fought.Skip(attacking.Squads)),
            Learned = learned,
        });
        if (attacker.Squads.Count == 0)
        {
            TakeFromRaiders(attacker, defender, defendingArmy);
        }

        RemoveIfEmpty(attacker);
        RemoveIfEmpty(defendingArmy);
        if (attacker is { Castle: null, Squads.Count: > 0 } && State.Armies.Find(army => army != attacker && army.Position == attacker.Position) is { } others)
        {
            // Those who marched off to attack did not get away from the others, so they are one army again.
            Merge(attacker, others);
        }

        MissLords();
        CheckDefeats();
    }

    private int ClearTarget(Army attacker, Army? defendingArmy, Site? site, GridPoint target)
    {
        Lose(site?.Guards);
        Lose(site?.Home);
        Lose(site?.Riders);
        if (defendingArmy is { Squads.Count: > 0 })
        {
            if (RefugeOf(defendingArmy, attacker) is { } refuge)
            {
                _events.Add(new ArmyMoved(defendingArmy.Id, target, refuge));
                defendingArmy.Position = refuge;
                defendingArmy.HasFled = true;

                // Otherwise the same army could attack again at once, and the second time nobody gets away.
                attacker.Squads.ForEach(squad => squad.Movement = 0);
            }
            else
            {
                Lose(defendingArmy.Squads);
            }
        }

        int carried = defendingArmy is { Squads.Count: 0 } ? TakeFromRaiders(defendingArmy, attacker.Owner, attacker) : 0;
        RemoveIfEmpty(defendingArmy);
        _events.Add(new ArmyMoved(attacker.Id, attacker.Position, target));
        attacker.Position = target;
        return carried + Occupy(attacker);

        // Whoever has nowhere to go is lost, even if they left the field alive.
        static void Lose(List<Squad>? squads)
        {
            squads?.ForEach(squad => squad.FigureHealth.Clear());
            squads?.Clear();
        }
    }

    /// <summary>The champions of a player who have fallen, or had nowhere to go, are not forgotten.</summary>
    /// <param name="fought">Everybody who was in the battle, when it is clear who is left.</param>
    private void Remember(int owner, IEnumerable<Squad> fought)
    {
        if (owner == Player.Nobody)
        {
            return;
        }

        foreach (Squad hero in fought.Where(squad => squad.FigureHealth.Count == 0 && Content.Units[squad.Unit].Role == UnitRole.Champion))
        {
            (hero.Movement, hero.StaysToday, hero.HealedToday, hero.Study) = (0, false, false, null);
            State.Players[owner].Fallen.Add(new FallenHero(State.Turn, hero));
            _events.Add(new HeroFell(owner, hero.Id, hero.Unit, hero.Level, IsLord: State.Players[owner].Lord == hero.Id));
        }
    }

    private static void WriteBack(Battle battle, int side, List<Squad> squads)
    {
        foreach (BattleSquad fought in battle.Squads.Where(squad => squad.Side == side))
        {
            Squad squad = squads.Single(candidate => candidate.Id == fought.SquadId);
            squad.Mana = fought.Mana;
            squad.FigureHealth.Clear();
            squad.FigureHealth.AddRange(fought.Figures.Where(figure => figure.IsAlive).Select(figure => figure.Health));
            if (battle.Recovers(fought))
            {
                LeaveBarelyAlive(squad);
            }
        }
    }

    /// <summary>One figure is left of the squad, with one point of health.</summary>
    private static void LeaveBarelyAlive(Squad squad)
    {
        squad.FigureHealth.Clear();
        squad.FigureHealth.Add(1);
    }

    /// <summary>The ids of all squads of one side who were on the field, also of those who have fallen or left it.</summary>
    private static int[] OnTheField(Battle battle, int side) => [.. battle.Squads.Where(squad => squad.Side == side).Select(squad => squad.SquadId)];

    /// <summary>Everybody who was on the field and is still there learns from what the other side has lost.</summary>
    /// <param name="squads">Those who are left of the side.</param>
    /// <param name="present">See <see cref="OnTheField"/>.</param>
    /// <param name="learned">See <see cref="BattleResolved.Learned"/>.</param>
    /// <returns>The share that each of them had.</returns>
    private int Reward(int owner, List<Squad> squads, int[] present, int lost, Dictionary<int, int> learned)
    {
        Squad[] learners = [.. squads.Where(squad => present.Contains(squad.Id))];
        int each = learners.Length == 0 || lost <= 0 ? 0 : Combat.ShareOf(Content.Rules, lost, present.Length);
        foreach (int squad in present)
        {
            learned[squad] = 0;
        }

        foreach (Squad squad in learners)
        {
            learned[squad.Id] = FixedMath.ApplyBasisPoints(each, ExperienceShareOf(owner, squad));
            squad.Experience += learned[squad.Id];
            RaiseTo(squad, Combat.LevelFor(Content.Rules, squad.Experience));
        }

        return each;
    }

    private void RaiseTo(Squad squad, int level)
    {
        if (Strengthen(squad, level))
        {
            _events.Add(new SquadLevelled(squad.Id, level));
        }
    }

    /// <summary>A squad gains the experience of a higher level if it lacks it, and the level itself.</summary>
    /// <returns>Whether it had not reached that level yet.</returns>
    internal bool Strengthen(Squad squad, int level)
    {
        if (level <= squad.Level)
        {
            return false;
        }

        // New health is added to each figure, so a level never makes a wounded squad worse off.
        UnitDef unit = Content.Units[squad.Unit];
        int gained = Combat.AtLevel(Content.Rules, unit, unit.Health, level) - Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level);
        for (int figure = 0; figure < squad.FigureHealth.Count; figure++)
        {
            squad.FigureHealth[figure] += gained;
        }

        squad.Experience = Math.Max(squad.Experience, Combat.ExperienceFor(Content.Rules, level));
        squad.Level = level;
        return true;
    }

    private void RemoveIfEmpty(Army? army)
    {
        if (army is { Squads.Count: 0 } && State.Armies.Remove(army))
        {
            _events.Add(new ArmyDestroyed(army.Id));
        }
    }

    /// <summary>A faction whose lord has fallen goes on without one, until the player promotes somebody else.</summary>
    private void MissLords()
    {
        for (int player = 0; player < State.Players.Count; player++)
        {
            if (State.Players[player].Lord is not null && ArmyOfLord(player) is null)
            {
                (State.Players[player].Lord, State.Players[player].HasLostLord) = (null, true);
                _events.Add(new LordFell(player));
            }
        }
    }

    private void CheckDefeats()
    {
        for (int player = 0; player < State.Players.Count; player++)
        {
            if (!State.Players[player].IsDefeated && !CanGoOn(player))
            {
                Defeat(player);
            }
        }

        EndWithoutRivals();
    }

    private void Defeat(int player)
    {
        Player fallen = State.Players[player];
        (fallen.IsDefeated, fallen.Lord, fallen.HasLostLord) = (true, null, true);
        fallen.NewSets.Clear();
        fallen.Fallen.Clear();
        _events.Add(new PlayerDefeated(player));
        Disband(player);
    }

    /// <summary>Ends the game when fewer than two players are left.</summary>
    private void EndWithoutRivals()
    {
        int[] standing = [.. Enumerable.Range(0, State.Players.Count).Where(index => !State.Players[index].IsDefeated)];
        if (standing.Length < 2)
        {
            // All hits of a tick land together, so the last two armies can destroy each other.
            End(standing.Length == 1 ? standing[0] : Player.Nobody);
        }
    }

    private void End(int winner)
    {
        State.Winner = winner;
        _events.Add(new CampaignEnded(winner));
    }

    /// <summary>
    /// Nobody follows a player who is out of the game. Their places still have guards, but no owner, and those who live there
    /// stay. Followers on their way have nowhere to go.
    /// </summary>
    private void Disband(int player)
    {
        foreach (Army army in State.Armies.Where(army => army.Owner == player).ToList())
        {
            State.Armies.Remove(army);
            _events.Add(new ArmyDestroyed(army.Id));
        }

        State.Journeys.RemoveAll(journey => journey.Owner == player);
        Inherit(victor: null, robbed: []);
        foreach (Site site in State.Sites.Where(site => site.Owner == player))
        {
            ChangeOwner(site, Player.Nobody);
        }
    }

    private string? EndCurrentTurn()
    {
        if (State.ActivePlayer != Player.Nobody)
        {
            PutOnSets(State.ActivePlayer);
            Station(State.ActivePlayer);
            AdoptStrangers(State.ActivePlayer);
        }

        State.Sites.ForEach(site => site.TakenOn = null);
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

        if (State.ActivePlayer == Player.Nobody)
        {
            // Followers who belong to nobody arrive when a new turn begins, before anybody's turn, and so do travellers.
            State.Turn++;
            ArriveAll(Player.Nobody);
            MoveTravellers();
        }

        State.ActivePlayer = next;
        BeginTurn(next);
        return null;
    }

    /// <summary>
    /// Guards and bands rest, those who belong to nobody grow stronger, and then the lairs stir. Nobody heals who is about to go
    /// hungry, but whoever defends their home feeds themselves.
    /// </summary>
    private void BeginWildTurn()
    {
        Refresh(Player.Nobody);
        ReturnHome(Player.Nobody);
        HashSet<int> hungry = [.. Enumerable.Range(0, State.Players.Count).Where(player => HungerOf(player).Missing > 0)];
        foreach (Squad squad in State.Sites.Where(site => !hungry.Contains(site.Owner)).SelectMany(site => site.Guards)
            .Concat(State.Sites.SelectMany(site => (Squad[])[.. site.Home, .. site.Riders])).Concat(State.Armies.Where(army => army.Owner == Player.Nobody || army.Castle is not null).SelectMany(army => army.Squads)))
        {
            Heal(squad, Content.Rules.HealingPerTurn);
        }

        Repair(Player.Nobody);
        Wild.GrowStronger(this);
        Wild.StirLairs(this, _events);
        Raids.SetOut(this, _events);
    }

    /// <summary>The armies of a player can march again, and flee again.</summary>
    private void Refresh(int owner)
    {
        foreach (Army army in State.Armies.Where(army => army.Owner == owner))
        {
            army.HasFled = false;
            int gained = BenefitsOf(army.Squads).Sum(benefit => benefit.March);
            army.Squads.ForEach(squad => (squad.Movement, squad.StaysToday, squad.HealedToday, squad.Mana) = (Content.Units[squad.Unit].March + gained, false, false, FullMana(owner, squad)));
        }

        foreach (Squad squad in State.Sites.Where(site => site.Owner == owner).SelectMany(site => site.Riders))
        {
            squad.Movement = Content.Units[squad.Unit].March;
        }
    }

    private void BeginTurn(int active)
    {
        State.Players[active].Knowledge.ForgetWhoPassed();

        // The game starts with everyone rested and paid. Otherwise those who move later would pay once more, and have
        // new followers first.
        bool isFirst = State.Turn == 1;
        bool isPaid = isFirst || PayAndRest(active);

        // What stands from now on pays from the next turn on, so everybody gets just what the last turn said. But it teaches those who
        // cast, and those who defend their homes learn from a new guild at once.
        FinishWorks(active);
        FinishStudies(active);
        TeachEveryone(active);
        Refresh(active);
        ReturnHome(active);
        if (!isFirst)
        {
            MoveFollowers(active);
        }

        _events.Add(new TurnBegan(State.Turn, active, isPaid));
    }

    /// <summary>The gold of a player pays for their realm, and every army rests that has got what it needs.</summary>
    /// <returns>False when the gold was not enough for the realm. Then it is gone, nobody whom the realm supplies heals, and whoever has no food goes hungry.</returns>
    private bool PayAndRest(int active)
    {
        foreach (Site site in State.Sites.Where(site => site.Owner == active))
        {
            site.Recruited = 0;
            site.IsResting = site.IsDamaged;
        }

        Player player = State.Players[active];
        Hunger hunger = HungerOf(active);
        int perTurn = NetIncomeOf(active);
        Repair(active);
        bool isPaid = Earn(active, perTurn, GoldReason.Upkeep, to: null) == 0;
        player.TradeDeal = Math.Max(0, player.TradeDeal - 1);
        if (hunger.Missing > 0)
        {
            GoHungry(active, hunger);
        }

        foreach (Army army in State.Armies.Where(army => army.Obeys(active) && HasBeenPaid(army)))
        {
            int shelter = SiteAt(army.Position) is { } site && site.Owner == active ? PlaceOf(site).Healing : 0;
            int gained = BenefitsOf(army.Squads).Sum(benefit => benefit.Healing);
            army.Squads.ForEach(squad => Heal(squad, Content.Rules.HealingPerTurn + shelter + gained));

            // Their mana comes back after this, so what they have now is what they did not need.
            Tend(army, army.Squads.Sum(TendingOf));
        }

        return isPaid;

        bool HasBeenPaid(Army army) => SupplyOf(army) != Supply.Abroad && isPaid;
    }

    /// <summary>
    /// The more food is missing, the worse: chance decides for every follower, at home or on their way, whether they leave,
    /// starve or stay, and all soldiers who eat lose health. It goes on every turn until there is enough food again.
    /// </summary>
    private void GoHungry(int player, Hunger hunger)
    {
        FoodRules rules = Content.Rules.Food;
        (int leave, int starve, int weaken) = (ShareOf(rules.Leave), ShareOf(rules.Starve), ShareOf(rules.Weaken));
        (int left, int starved) = (0, 0);
        Rng dice = Rng.ForPurpose(State.Seed, $"hunger-{player}", State.Turn);
        foreach (Site site in State.Sites.Where(site => site.Owner == player))
        {
            TakeFollowers(site, GoneOf(site.Followers));
        }

        foreach (Journey journey in State.Journeys.Where(journey => journey.Owner == player))
        {
            journey.Followers -= GoneOf(journey.Followers);
        }

        State.Journeys.RemoveAll(journey => journey.Followers == 0);
        Squad[] weakened = [.. EatersOf(player)];
        foreach (Squad squad in weakened)
        {
            UnitDef unit = Content.Units[squad.Unit];
            int lost = FixedMath.ApplyBasisPoints(Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level), weaken);
            for (int figure = 0; figure < squad.FigureHealth.Count; figure++)
            {
                squad.FigureHealth[figure] = Math.Max(1, squad.FigureHealth[figure] - lost);
            }
        }

        _events.Add(new HungerStruck(player, hunger, left, starved, weakened.Length));

        int GoneOf(int followers)
        {
            int[] fates = [.. Enumerable.Range(0, followers).Select(_ => dice.Between(0, FixedMath.Whole - 1))];
            (int leaving, int dying) = (fates.Count(fate => fate < leave), fates.Count(fate => fate >= leave && fate < leave + starve));
            (left, starved) = (left + leaving, starved + dying);
            return leaving + dying;
        }

        int ShareOf(int whole) => FixedMath.MulDiv(whole, hunger.Missing, hunger.Needed);
    }

    /// <summary>
    /// Makes squads what their types are now, because a pack can have changed some since a game was saved. Nobody keeps more health than a
    /// rested one has today. Where a type has fewer figures now, the healthiest stay, and what the others had heals them, so nobody is hurt
    /// by it. Those whose race has joined another one can be larger or smaller now. They keep the health of the whole squad, as far as the
    /// new one has room for it.
    /// </summary>
    public void FitSquads()
    {
        foreach (Squad squad in AllSquads().Select(all => all.Squad))
        {
            UnitDef unit = Content.Units[squad.Unit];
            int full = Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level);
            bool hasJoined = _joined.Contains(squad);
            if (!hasJoined && squad.FigureHealth.Count <= unit.Figures && squad.FigureHealth.TrueForAll(health => health <= full))
            {
                continue;
            }

            int[] health = [.. squad.FigureHealth.Select(figure => hasJoined ? figure : Math.Min(figure, full)).OrderDescending()];
            List<int> fitting = HealthWith(health.Take(unit.Figures), unit, full, health.Skip(unit.Figures).Sum());
            squad.FigureHealth.Clear();
            squad.FigureHealth.AddRange(fitting);
        }
    }
}
