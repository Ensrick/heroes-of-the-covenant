using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Simple ways to lead a part of an army by hand against archers behind a wall, for reports that ask what the captains miss. Each is called
/// before every tick, right after the captain of the side has given orders, and leaves everybody else to them.
/// </summary>
internal static class Flanking
{
    /// <summary>How often somebody looks after the squads. It is as often as the captains do, so theirs never stand.</summary>
    private const int LookTicks = Battle.TicksPerSecond / 2;

    /// <summary>Riders keep this far away from the enemies whom they ride around.</summary>
    private const int Around = 5 * BattlePoint.Tile;

    /// <summary>Whoever is this close to where they should be rides on.</summary>
    private const int CloseEnough = 2 * BattlePoint.Tile;

    /// <summary>Riders who fight hand to hand, and those who shoot.</summary>
    public static bool IsMounted(BattleSquad squad) => squad.Unit.Role == UnitRole.Cavalry;

    /// <summary>What a captain can see at the start of a battle. Shares are in percent of what everybody on a side is worth.</summary>
    /// <param name="Shooters">Archers among the enemies.</param>
    /// <param name="AllShooters">All enemies who shoot and keep away, also the mounted ones and those who throw.</param>
    /// <param name="Catchers">Enemies who fight hand to hand and are fast enough to stop the riders who are led.</param>
    /// <param name="Spears">Enemies with spears.</param>
    /// <param name="Riders">Those of the own side who are led.</param>
    /// <param name="Mounted">All of the own side who ride.</param>
    /// <param name="OwnShooters">Those of the own side who shoot.</param>
    /// <param name="Speed">Of the slowest of those who are led, in percent of the fastest enemy on foot who fights hand to hand. 999 if there is none.</param>
    /// <param name="Room">How many tiles are free beside the enemies, on the side where there are more.</param>
    public readonly record struct View(int Shooters, int AllShooters, int Catchers, int Spears, int Riders, int Mounted, int OwnShooters, int Speed, int Room);

    public static View Look(Battle battle, int side)
    {
        BattleSquad[] ours = [.. battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.Unit.Role != UnitRole.Champion)];
        BattleSquad[] enemies = [.. battle.Squads.Where(squad => squad.Side != side && squad.IsActive && Battle.CanSee(side, squad) && squad.Unit.Role != UnitRole.Champion)];
        BattleSquad[] led = Array.FindAll(ours, squad => squad.Unit is { Ranged: null, Role: UnitRole.Cavalry });
        int slowest = led.Length == 0 ? 0 : led.Min(squad => squad.Speed);
        int onFoot = enemies.Where(squad => !Battle.KeepsItsDistance(squad) && squad.Unit.Role != UnitRole.Cavalry).Select(squad => squad.Speed).DefaultIfEmpty().Max();
        int[] aside = [.. enemies.Select(squad => battle.Arena.FromMiddle(squad.Centre).Aside)];
        int half = Math.Min(battle.Arena.Width, battle.Arena.Height) / 2;
        return new View(
            Share(enemies, IsSoft), Share(enemies, Battle.KeepsItsDistance), Share(enemies, squad => !Battle.KeepsItsDistance(squad) && squad.Speed * 5 / 4 >= slowest), Share(enemies, squad => squad.Unit.Braces),
            Share(ours, led.Contains), Share(ours, IsMounted), Share(ours, squad => squad.Unit.Ranged is not null), onFoot == 0 ? 999 : 100 * slowest / onFoot,
            aside.Length == 0 ? 0 : half - (Math.Min(aside.Max(), -aside.Min()) / BattlePoint.Tile));

        static int Share(BattleSquad[] squads, Predicate<BattleSquad> isMeant) =>
            (int)(100L * squads.Where(squad => isMeant(squad)).Sum(squad => (long)squad.StrengthAtStart) / Math.Max(1, squads.Sum(squad => (long)squad.StrengthAtStart)));
    }

    /// <summary>Captains lead both sides, and somebody leads a part of one of them on top, or of both, or nobody.</summary>
    public static void PlayOut(Battle battle, params ReadOnlySpan<Action<Battle>?> leads) => PlayOut(battle, new(Battle.Attacker), new(Battle.Defender), leads);

    /// <summary>The same with other captains.</summary>
    public static void PlayOut(Battle battle, BattleAi attacker, BattleAi defender, params ReadOnlySpan<Action<Battle>?> leads)
    {
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            foreach (Action<Battle>? lead in leads)
            {
                lead?.Invoke(battle);
            }

            battle.Step();
        }
    }

    /// <summary>Whom somebody leads by hand here: riders who fight hand to hand. In an army without any it is everybody who does.</summary>
    public static bool IsLed(Battle battle, BattleSquad squad)
    {
        return Fights(squad) && (squad.Unit.Role == UnitRole.Cavalry || !battle.Squads.Any(other => other.Side == squad.Side && Fights(other) && other.Unit.Role == UnitRole.Cavalry));

        static bool Fights(BattleSquad squad) => squad.Unit is { Ranged: null, Role: UnitRole.Cavalry or UnitRole.Infantry };
    }

    /// <summary>Archers and all others who stand behind everybody else.</summary>
    public static bool IsSoft(BattleSquad squad) => squad.Unit.Role == UnitRole.Missile;

    /// <summary>They go for the closest archers, whoever is in the way.</summary>
    public static Action<Battle> Straight(int side) => battle => Lead(battle, side, squad => Tell(battle, squad, SquadOrder.AttackSquad(ClosestSoft(battle, squad).Index)));

    /// <summary>
    /// Half of them ride around each wing, far away from everybody who fights hand to hand, and then into the archers from the side and from
    /// behind.
    /// </summary>
    public static Action<Battle> AroundBothWings(int side) => battle => GoAround(battle, side, hasTwoWings: true);

    /// <summary>All of them ride around the wing that is closer to them.</summary>
    public static Action<Battle> AroundOneWing(int side) => battle => GoAround(battle, side, hasTwoWings: false);

    /// <summary>The same, but only once somebody of the army fights hand to hand. Until then they stay with the captain.</summary>
    public static Func<int, Action<Battle>> OnceTheyFight(Func<int, Action<Battle>> way) => side =>
    {
        Action<Battle> lead = way(side);
        bool hasBegun = false;
        return battle =>
        {
            hasBegun = hasBegun || battle.Squads.Any(squad => squad.Side == side && !IsLed(battle, squad) && squad.IsActive && IsStruck(battle, squad));
            if (hasBegun)
            {
                lead(battle);
            }
        };
    };

    /// <summary>The same, and everybody else stays where they are until the first of them has reached the archers, or an enemy comes.</summary>
    public static Func<int, Action<Battle>> WhileOthersWait(Func<int, Action<Battle>> way) => side =>
    {
        Action<Battle> lead = way(side);
        bool waits = true;
        return battle =>
        {
            waits = waits && !battle.Squads.Any(squad => squad.Side == side && squad.IsActive && (IsLed(battle, squad) ? IsAtArchers(battle, squad) : battle.IsNear(squad)));
            foreach (BattleSquad squad in battle.Squads.Where(squad => waits && squad.Side == side && squad.IsActive && !IsLed(battle, squad)))
            {
                Tell(battle, squad, SquadOrder.Guard);
            }

            lead(battle);
        };
    };

    /// <summary>Everybody who fights hand to hand goes for whoever is closest from the first moment on, without any line.</summary>
    public static Action<Battle> Rush(int side) => battle => LeadAll(battle, side, squad => Tell(battle, squad, SquadOrder.AttackSquad(Closest(battle, squad).Index)));

    /// <summary>The same for the closest archers.</summary>
    public static Action<Battle> RushAtArchers(int side) => battle => LeadAll(battle, side, squad =>
    {
        if (battle.Squads.Any(enemy => IsSoftEnemy(enemy, side)))
        {
            Tell(battle, squad, SquadOrder.AttackSquad(ClosestSoft(battle, squad).Index));
        }
    });

    /// <summary>
    /// Some of the squads go for whomever the captain would choose if shooters counted so many times as much for them, by the ways that he
    /// would send them. It is the smallest change to a captain that there is: one number for some of his squads.
    /// </summary>
    /// <param name="isMeant">For whom. Null for the riders who are led.</param>
    public static Func<int, Action<Battle>> IfShootersCount(int times, Predicate<BattleSquad>? isMeant = null) => side =>
    {
        Dictionary<int, SquadOrder> told = [];
        return battle =>
        {
            if (battle.Tick % LookTicks != 0)
            {
                return;
            }

            // The captain has just told them something else. He has to see what they really do, or he would like that no better than anything new.
            BattleSquad[] led = [.. battle.Squads.Where(squad => squad.Side == side && squad.IsActive && (isMeant?.Invoke(squad) ?? IsLed(battle, squad)) && IsAfterSomebody(squad.Order))];
            Dictionary<int, SquadOrder> meant = led.ToDictionary(squad => squad.Index, squad => squad.Order);
            foreach (BattleSquad squad in led)
            {
                squad.Order = told.GetValueOrDefault(squad.Index, squad.Order);
            }

            SquadOrder[] wishes = led.Length == 0 ? [] : Imagine(battle, side, plan => plan with { Shooters = times * plan.Shooters });
            told = led.ToDictionary(squad => squad.Index, squad => wishes[squad.Index]);
            foreach (BattleSquad squad in led)
            {
                squad.Order = meant[squad.Index];
                Tell(battle, squad, told[squad.Index]);
            }
        };

        static bool IsAfterSomebody(SquadOrder order) => order.Kind is OrderKind.Attack or OrderKind.Move && order.TargetSquad >= 0;
    };

    /// <summary>Riders who fight hand to hand ride around both wings, and mounted archers shoot as if shooters counted so many times as much.</summary>
    public static Func<int, Action<Battle>> AroundWithArchers(int times) =>
        side => AroundBothWings(side) + IfShootersCount(times, squad => IsMounted(squad) && squad.Unit.Ranged is not null)(side);

    /// <summary>One way only for a battle that looks like it at the start, and otherwise nothing.</summary>
    public static Func<int, Action<Battle>> When(Predicate<View> isMeant, Func<int, Action<Battle>> way) => side =>
    {
        Action<Battle>? lead = null;
        bool hasLooked = false;
        return battle =>
        {
            if (!hasLooked)
            {
                (hasLooked, lead) = (true, isMeant(Look(battle, side)) ? way(side) : null);
            }

            lead?.Invoke(battle);
        };
    };

    /// <summary>
    /// A captain whom somebody asks for: "riders=4" for one to whom shooters count four times as much for riders who fight hand to hand,
    /// "mounted=4" for all who ride, "all=4" for everybody, and "around=4" for one who sends riders around both wings and has mounted
    /// archers shoot like that. With "free:" in front of it only when no enemy can catch those riders at the start, and with "wall:" only
    /// when besides that a quarter of the enemies are no shooters, and three fifths of the own side at most are such riders. Null for
    /// whoever nobody knows.
    /// </summary>
    public static Func<int, Action<Battle>>? Named(string word)
    {
        string[] parts = word.Split(':');
        if (parts.Length > 2 || parts[^1].Split('=') is not [var whom, var number] || !int.TryParse(number, out int times))
        {
            return null;
        }

        Func<int, Action<Battle>>? way = whom switch
        {
            "riders" => IfShootersCount(times),
            "mounted" => IfShootersCount(times, IsMounted),
            "all" => IfShootersCount(times, _ => true),
            "around" => AroundWithArchers(times),
            _ => null,
        };
        return way is null || parts.Length == 1 ? way : parts[0] switch
        {
            "free" => When(seen => seen.Catchers == 0, way),
            "wall" => When(seen => seen is { Catchers: 0, AllShooters: > 0 and <= 75, Riders: <= 60 }, way),
            _ => null,
        };
    }

    /// <summary>
    /// What the captain of a side would tell everybody now if the line were given up and he saw something differently, by the numbers of the
    /// squads. Nobody hears it.
    /// </summary>
    public static SquadOrder[] Imagine(Battle battle, int side, Func<BattlePlan, BattlePlan> change)
    {
        // The dice of a captain say first who he is, and then how far aside he goes. After that come his whims.
        Rng dice = battle.DiceOfCaptain(side);
        BattlePlan plan = BattlePlan.All[dice.Next(BattlePlan.All.Count)];
        dice.Between(-1, 1);
        BattleSquad[] ours = [.. battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.Order.Kind != OrderKind.Retreat)];
        BattleTargets targets = new(battle, side, change(plan), ours, dice, ridesAround: false);
        SquadOrder[] orders = [.. battle.Squads.Select(_ => SquadOrder.Guard)];
        foreach (BattleSquad squad in ours)
        {
            orders[squad.Index] = targets.OrderFor(squad);
        }

        return orders;
    }

    /// <summary>Whether anybody of a squad strikes at archers.</summary>
    public static bool IsAtArchers(Battle battle, BattleSquad squad) => squad.Figures.Any(figure => figure.IsAlive && figure.Victim >= 0 && IsSoft(battle.SquadOf(figure.Victim)));

    private static void GoAround(Battle battle, int side, bool hasTwoWings) => Lead(battle, side, squad =>
    {
        // Whoever has reached them stays there, and whoever rides at them already does not turn back.
        BattleSquad target = ClosestSoft(battle, squad);
        BattleSquad[] wall = [.. battle.Squads.Where(enemy => enemy.Side != side && enemy.IsActive && !IsSoft(enemy) && Battle.CanSee(side, enemy))];
        if (wall.Length == 0 || IsAtArchers(battle, squad) || squad.Order == SquadOrder.AttackSquad(target.Index))
        {
            Tell(battle, squad, SquadOrder.AttackSquad(target.Index));
            return;
        }

        // Seen from the side that attacks: how far ahead somebody is, and how far to one side.
        (int ahead, int aside) = Seen(squad.Centre);
        (int Ahead, int Aside)[] stands = [.. wall.Select(enemy => Seen(enemy.Centre))];
        (int targetAhead, int targetAside) = Seen(target.Centre);
        int right = Math.Max(targetAside, stands.Max(stand => stand.Aside)) + Around;
        int left = Math.Min(targetAside, stands.Min(stand => stand.Aside)) - Around;
        bool goesRight = hasTwoWings ? IsOnTheRight(squad) : right - aside < aside - left;
        int wing = goesRight ? right : left;
        bool isOutside = goesRight ? aside >= right - CloseEnough : aside <= left + CloseEnough;

        // First to the wing, then past it, and then at them. Whoever is beside them already needs no way around.
        if (ahead >= targetAhead - CloseEnough)
        {
            Tell(battle, squad, SquadOrder.AttackSquad(target.Index));
        }
        else
        {
            int first = Math.Max(ahead, Math.Min(stands.Min(stand => stand.Ahead), targetAhead) - Around);
            Tell(battle, squad, SquadOrder.MoveTo(isOutside ? Place(targetAhead + BattlePoint.Tile, wing) : Place(first, wing)));
        }

        (int Ahead, int Aside) Seen(BattlePoint point)
        {
            (int onwards, int beside) = battle.Arena.FromMiddle(point);
            return (side == Battle.Attacker ? onwards : -onwards, beside);
        }

        BattlePoint Place(int onwards, int beside) => battle.Arena.Clamp(battle.Arena.Beside(battle.Arena.Middle, side, onwards, beside));

        // By their numbers, so nobody changes the wing on the way.
        bool IsOnTheRight(BattleSquad squad)
        {
            int[] led = [.. battle.Squads.Where(other => other.Side == side && IsLed(battle, other)).Select(other => other.Index)];
            return Array.IndexOf(led, squad.Index) % 2 == 0;
        }
    });

    /// <summary>As long as there are archers. Afterwards the captain leads everybody again.</summary>
    private static void Lead(Battle battle, int side, Action<BattleSquad> tell)
    {
        if (battle.Tick % LookTicks != 0 || !battle.Squads.Any(enemy => IsSoftEnemy(enemy, side)))
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && squad.IsActive && IsLed(battle, squad)).ToArray())
        {
            tell(squad);
        }
    }

    private static void LeadAll(Battle battle, int side, Action<BattleSquad> tell)
    {
        if (battle.Tick % LookTicks != 0 || !battle.Squads.Any(enemy => enemy.Side != side && enemy.IsActive && Battle.CanSee(side, enemy)))
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.Unit is { Ranged: null, Role: not UnitRole.Champion }).ToArray())
        {
            tell(squad);
        }
    }

    private static bool IsSoftEnemy(BattleSquad enemy, int side) => enemy.Side != side && enemy.IsActive && IsSoft(enemy) && Battle.CanSee(side, enemy);

    private static BattleSquad ClosestSoft(Battle battle, BattleSquad squad) =>
        battle.Squads.Where(enemy => IsSoftEnemy(enemy, squad.Side)).MinBy(enemy => enemy.Centre.SquaredDistanceTo(squad.Centre))!;

    private static BattleSquad Closest(Battle battle, BattleSquad squad) =>
        battle.Squads.Where(enemy => enemy.Side != squad.Side && enemy.IsActive && Battle.CanSee(squad.Side, enemy)).MinBy(enemy => enemy.Centre.SquaredDistanceTo(squad.Centre))!;

    /// <summary>Whether somebody fights a squad hand to hand, or the squad somebody else.</summary>
    private static bool IsStruck(Battle battle, BattleSquad squad) => battle.Figures.Any(figure =>
        figure.IsAlive && figure.Victim >= 0 && (battle.SquadOf(figure.Victim) == squad || battle.SquadOf(figure.Id) == squad)
        && figure.Position.SquaredDistanceTo(battle.Figures[figure.Victim].Position) < 4L * BattlePoint.Tile * BattlePoint.Tile);

    private static void Tell(Battle battle, BattleSquad squad, SquadOrder order)
    {
        // A place that has hardly changed is no news.
        bool isKnown = squad.Order == order || (squad.Order.Kind == OrderKind.Move && order.Kind == OrderKind.Move && squad.Order.TargetSquad == order.TargetSquad
            && squad.Order.Destination.SquaredDistanceTo(order.Destination) <= (long)CloseEnough * CloseEnough);
        if (!isKnown)
        {
            battle.Give(new BattleCommand(squad.Side, squad.Index, order));
        }
    }
}
