using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>
/// Picks targets for one side, and gives up a battle that is as good as lost. It only issues orders a player could issue. It does
/// not tell shooters to fight hand to hand yet, and leaves them as the player told them when it takes over.
/// </summary>
/// <param name="choice">
/// Somebody else's way to choose the enemy whom a squad goes for, or -1 for nobody. Only reports use it, to measure the captains
/// against others.
/// </param>
/// <param name="plan">What the captain prefers. Null for what the seed of the battle says.</param>
public sealed partial class BattleAi(int side, Func<Battle, BattleSquad, int>? choice = null, BattlePlan? plan = null)
{
    private const int ThinkTicks = Battle.TicksPerSecond / 2;

    /// <summary>
    /// Fast shooters let nobody who comes for them get closer than the first of these, and then ride the second one away. They turn
    /// earlier if nobody comes after them any more and nobody is closer than the third one.
    /// </summary>
    private const int Danger = 4 * BattlePoint.Tile;
    private const int Flight = 7 * BattlePoint.Tile;
    private const int AtEase = 6 * BattlePoint.Tile;

    /// <summary>How far behind the middle of the others a champion goes who is hurt badly, and how close to that place is close enough.</summary>
    private const int Behind = 6 * BattlePoint.Tile;
    private const int Sheltered = 2 * BattlePoint.Tile;

    /// <summary>How far a caster walks for a spell.</summary>
    private const int Detour = 3 * BattlePoint.Tile;

    /// <summary>Gold that 100 mana have to be worth.</summary>
    private const int LeastWorth = 90;

    /// <summary>For this long a fight goes on as it is, so what lasts longer is worth no more.</summary>
    private const int TypicalFightMs = 15_000;

    /// <summary>
    /// In that time a squad does about as much harm as it is worth. But whoever comes later is missed only in part, because its
    /// enemies wait for it as well. Counted at one part in this many, the computer does best with spells that change speed.
    /// </summary>
    private const int WorthOfTime = 4;

    /// <summary>Whoever has kept their place for this long is not on the way to anybody.</summary>
    private const int StandingMs = 500;

    /// <summary>
    /// A side gives up once it is worth less than this share of the enemy, in basis points and without those who are leaving.
    /// Hardly anybody has ever won from there, while a part of the army can still get away.
    /// </summary>
    private const int AsGoodAsLost = 5000;

    /// <summary>
    /// Everybody goes for champions, and most of them fall long before that. So they leave once their side is worth less than this
    /// share of the enemy and they have lost half of their health.
    /// </summary>
    private const int DangerousForChampions = 7500;

    /// <summary>
    /// Nobody leaves before the battle has cost their side one part in this many of its strength. An army that is far too weak
    /// would otherwise run away turn after turn without a blow, and nobody could ever catch it.
    /// </summary>
    private const int LeastLost = 3;

    /// <summary>
    /// Between these shares of the enemy, in basis points, two sides are about equal, and the one that is still in step when the other
    /// one comes has lost. All others stay in line until somebody is near: whoever is far stronger wins together at the least cost, and
    /// whoever is far weaker only loses more of those who could still get away.
    /// </summary>
    private const int FarWeaker = 6667;
    internal const int FarStronger = 15_000;

    public void Act(Battle battle)
    {
        if (battle.Tick % ThinkTicks != 0 || !IsAnyoneThere(battle))
        {
            return;
        }

        long share = HasFought(battle) ? ShareOf(battle) : long.MaxValue;
        BattleSquad[] ours = [.. battle.Squads.Where(squad => squad.Side == side && IsFighting(squad))];
        Rng dice = battle.DiceOfCaptain(side);
        int drawn = dice.Next(BattlePlan.All.Count);
        BattlePlan own = plan ?? BattlePlan.All[drawn];
        int aside = dice.Between(-1, 1) * own.Aside;
        BattleRide? ride = choice is null ? BattleRide.Of(battle, side, own) : null;
        BattleTargets? targets = choice is null ? new(battle, side, own, ours, dice, ride is not null) : null;
        int staying = ours.Length;
        BattleLine line = new(battle, side, ours, enemy => targets?.Teases(enemy) == true, own.Open, () => ShareOf(battle) is > FarWeaker and < FarStronger, targets is null ? 0 : aside, goesToMeet: targets is not null && own.GoesToMeet);
        foreach (BattleSquad squad in battle.Squads)
        {
            if (squad.Side != side || !IsFighting(squad))
            {
                continue;
            }

            SquadOrder order = squad.CanFlee && ShouldLeave(squad, share, isLast: staying == 1 && battle.HasReserve(side)) ? SquadOrder.Retreat : Decide(battle, squad, line, targets, ride, own);
            staying -= order.Kind == OrderKind.Retreat ? 1 : 0;
            int pace = order.Kind == OrderKind.Advance ? line.PaceOf(squad) : 0;
            if (squad.Order != order || squad.Pace != pace)
            {
                battle.Give(new BattleCommand(side, squad.Index, order, pace));
            }
        }
    }

    /// <summary>
    /// Lets the champions of the side cast and use their abilities, and leaves everything else to whoever leads it. What they were
    /// told comes first: while they walk, retreat or cast a spell of the player, they choose nothing, and whoever holds a place or
    /// attacks somebody only casts on those in reach. Afterwards they go on with it.
    /// </summary>
    public void Cast(Battle battle)
    {
        if (battle.Tick % ThinkTicks != 0 || !IsAnyoneThere(battle))
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.Spells.Count + squad.Abilities.Count > 0 && squad.CastingMs == 0))
        {
            SquadOrder told = squad.Told;
            if (told.Kind is OrderKind.Move or OrderKind.Retreat or OrderKind.Cast)
            {
                continue;
            }

            UseAbility(battle, squad, [.. battle.Squads.Where(enemy => told.Kind == OrderKind.Attack && enemy.Index == told.TargetSquad)]);
            SquadOrder order = BestSpell(battle, squad, mayWalk: told.Kind is OrderKind.Guard or OrderKind.Advance) ?? told;
            if (squad.Order != order)
            {
                battle.Give(new BattleCommand(side, squad.Index, order, squad.Pace, IsOwnChoice: order != told));
            }
        }
    }

    /// <summary>Whether the other side has anybody on the field. Between two waves of it, everybody goes on with what they were told.</summary>
    private bool IsAnyoneThere(Battle battle) => battle.Squads.Any(squad => squad.Side != side && squad.IsActive);

    /// <summary>Plays the rest of a battle with an AI on both sides. Automatic battles are exactly this.</summary>
    /// <param name="watch">Is told everything that happens. It cannot change anything.</param>
    public static void PlayOut(Battle battle, Action<BattleEvent>? watch = null)
    {
        BattleAi attacker = new(Battle.Attacker);
        BattleAi defender = new(Battle.Defender);
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            foreach (BattleEvent happened in battle.Step())
            {
                watch?.Invoke(happened);
            }
        }
    }

    /// <param name="share">See <see cref="ShareOf"/>.</param>
    /// <param name="isLast">Whether others wait, and nobody else is there. If a champion left then, they would not come in any more.</param>
    private static bool ShouldLeave(BattleSquad squad, long share, bool isLast) => share < AsGoodAsLost
        || (!isLast && share < DangerousForChampions && squad.Unit.Role == UnitRole.Champion && squad.Figures.Sum(figure => (long)Math.Max(0, figure.Health)) * 2 < FullHealth(squad));

    /// <summary>Whether the battle has cost this side so much already that nobody can blame them for leaving.</summary>
    private bool HasFought(Battle battle)
    {
        long before = battle.StrengthInReserve(side);
        long lost = 0;
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side))
        {
            (before, lost) = (before + squad.StrengthAtStart, lost + squad.StrengthAtStart - squad.Strength);
        }

        return lost * LeastLost >= before;
    }

    /// <summary>What everybody on this side who goes on fighting is worth, in basis points of what the enemy has. Those who wait count, too.</summary>
    private long ShareOf(Battle battle)
    {
        long ours = battle.StrengthInReserve(side);
        long theirs = battle.StrengthInReserve(1 - side);
        foreach (BattleSquad squad in battle.Squads.Where(IsFighting))
        {
            (ours, theirs) = squad.Side == side ? (ours + squad.Strength, theirs) : (ours, theirs + squad.Strength);
        }

        return theirs == 0 ? long.MaxValue : ours * FixedMath.Whole / theirs;
    }

    private static bool IsFighting(BattleSquad squad) => squad.IsActive && squad.Order.Kind != OrderKind.Retreat;

    private SquadOrder Decide(Battle battle, BattleSquad squad, BattleLine line, BattleTargets? targets, BattleRide? ride, BattlePlan own)
    {
        if (squad.CastingMs > 0)
        {
            return squad.Order;
        }

        if (ride?.OrderFor(squad) is { } around)
        {
            return around;
        }

        // Whoever goes back behind the others first does for them what helps them too. They hide for nobody any more, and keep what is
        // only for their own blows.
        BattlePoint? shelter = choice is null ? ShelterOf(battle, squad, own) : null;

        // Nobody hides before the battle has come close to them.
        BattleSquad? victim = UseAbility(battle, squad, line.IsOpen && shelter is null ? battle.Squads : [], isForOthers: shelter is not null);
        if (shelter is null && Ambush(battle, squad, victim) is { } ambush)
        {
            return ambush;
        }

        if (BestSpell(battle, squad, mayWalk: shelter is null) is { } spell)
        {
            return spell;
        }

        if (shelter is { } place)
        {
            bool isThere = squad.Centre.SquaredDistanceTo(place) <= (long)Sheltered * Sheltered;
            bool isOnTheWay = squad.Order.Kind == OrderKind.Move && squad.Order.Destination.SquaredDistanceTo(place) <= (long)Sheltered * Sheltered;
            return isThere ? SquadOrder.Hold : isOnTheWay ? squad.Order : SquadOrder.MoveTo(place);
        }

        // Spears can only stop a charge while their squad waits for it.
        if (squad.Unit.Braces && battle.IsCharged(squad))
        {
            return SquadOrder.Guard;
        }

        if (squad.Order.Kind == OrderKind.Move && (choice is not null || !line.IsOpen || (Battle.KeepsItsDistance(squad) && IsFollowed(battle, squad))))
        {
            return squad.Order;
        }

        if (Escape(battle, squad) is { } refuge)
        {
            return SquadOrder.MoveTo(refuge);
        }

        if (line.OrderFor(squad) is { } together)
        {
            return together;
        }

        if (targets is not null)
        {
            return targets.OrderFor(squad);
        }

        int target = choice!(battle, squad);
        return target < 0 ? SquadOrder.Guard : SquadOrder.AttackSquad(target);
    }

    /// <summary>
    /// Where a champion goes who is hurt badly: behind the others of their side who fight, seen from the enemy. There they still cast
    /// and shoot, and strike at whoever comes. Null for everybody else, and as long as the others need them to win: whoever is worth so
    /// much decides many battles, and nobody spares them by losing one.
    /// </summary>
    private BattlePoint? ShelterOf(Battle battle, BattleSquad squad, BattlePlan own)
    {
        if (squad.Unit.Role != UnitRole.Champion || squad.Figures.Sum(figure => (long)Math.Max(0, figure.Health)) * FixedMath.Whole >= FullHealth(squad) * own.Care)
        {
            return null;
        }

        BattleSquad[] others = [.. battle.Squads.Where(other => other.Side == side && IsFighting(other) && other.Unit.Role != UnitRole.Champion)];
        BattleSquad[] enemies = [.. battle.Squads.Where(other => other.Side != side && IsFighting(other))];
        if (others.Length == 0 || enemies.Length == 0
            || others.Sum(other => (long)other.Strength) * FixedMath.Whole < (enemies.Sum(enemy => (long)enemy.Strength) + battle.StrengthInReserve(1 - side)) * own.Sure)
        {
            return null;
        }

        // Everybody knows that somebody hides, but not where.
        BattleSquad[] seen = Array.FindAll(enemies, enemy => Battle.CanSee(side, enemy));
        BattlePoint ours = MiddleOf(others);
        BattlePoint theirs = seen.Length == 0 ? ours : MiddleOf(seen);
        long between = FixedMath.Sqrt(ours.SquaredDistanceTo(theirs));
        return battle.Arena.Clamp(between < BattlePoint.Tile ? battle.Arena.Beside(ours, side, -Behind, aside: 0)
            : new BattlePoint(ours.X + (int)((ours.X - theirs.X) * (long)Behind / between), ours.Y + (int)((ours.Y - theirs.Y) * (long)Behind / between)));

        static BattlePoint MiddleOf(BattleSquad[] squads)
        {
            BattlePoint[] centres = [.. squads.Select(squad => squad.Centre)];
            return new BattlePoint((int)(centres.Sum(centre => (long)centre.X) / centres.Length), (int)(centres.Sum(centre => (long)centre.Y) / centres.Length));
        }
    }

    /// <summary>The spell that does most for its mana. Null when nothing is worth it, or while the battle is still far away.</summary>
    /// <param name="mayWalk">Whether the caster may leave its place for it.</param>
    private static SquadOrder? BestSpell(Battle battle, BattleSquad caster, bool mayWalk)
    {
        if (!caster.CastsAlone || caster.Spells.All(spell => spell.Mana > caster.Mana))
        {
            return null;
        }

        BattlePoint centre = caster.Centre;
        (long[] dealt, long[] taken) = Losses(battle, caster.Side);
        long best = LeastWorth;
        SquadOrder? found = null;
        for (int number = 0; number < caster.Spells.Count; number++)
        {
            SpellDef spell = caster.Spells[number];
            foreach (BattleSquad target in battle.Squads.Where(target => battle.CanCast(caster, number, target.Index)))
            {
                SquadOrder order = SquadOrder.Cast(number, target.Index);
                long worth = !IsWithin(spell, target) ? 0
                    : battle.AffectedBy(spell, target).Where(squad => Battle.CanSee(caster.Side, squad)).Sum(squad => WorthOf(battle, caster, spell, squad, dealt[squad.Index], taken[squad.Index])) * 100 / spell.Mana;
                worth = caster.Order == order ? worth * 4 / 3 : worth;
                if (worth > best)
                {
                    (best, found) = (worth, order);
                }
            }
        }

        return found;

        bool IsWithin(SpellDef spell, BattleSquad target)
        {
            long reach = spell.Range + Detour;
            return mayWalk ? centre.SquaredDistanceTo(target.Centre) <= reach * reach : Battle.IsInReach(caster, spell, target);
        }
    }

    /// <summary>What every squad makes others lose at the moment, and what it loses itself, in gold per 1000 seconds, as one side sees it.</summary>
    private static (long[] Dealt, long[] Taken) Losses(Battle battle, int side)
    {
        long[] dealt = new long[battle.Squads.Count];
        long[] taken = new long[battle.Squads.Count];
        foreach (BattleFigure figure in battle.Figures)
        {
            long damage = Battle.CanSee(side, battle.SquadOf(figure.Id)) ? battle.DamagePerSecond(figure) : 0;
            if (damage > 0)
            {
                BattleSquad victims = battle.SquadOf(figure.Victim);
                long gold = damage * 1000 * victims.Unit.Price / FullHealth(victims);
                dealt[battle.SquadOf(figure.Id).Index] += gold;
                taken[victims.Index] += gold;
            }
        }

        return (dealt, taken);
    }

    private static long FullHealth(BattleSquad squad) => (long)squad.MaximumHealth * squad.Unit.Figures;

    /// <summary>Gold that the effect of a spell on one squad is worth to its caster. Only what really happens counts.</summary>
    /// <param name="dealt">See <see cref="Losses"/>.</param>
    /// <param name="taken">See <see cref="Losses"/>.</param>
    private static long WorthOf(Battle battle, BattleSquad caster, SpellDef spell, BattleSquad squad, long dealt, long taken)
    {
        long left = squad.Figures.Sum(figure => Math.Max(0, figure.Health));
        long damage = Math.Min(left, FixedMath.ApplyBasisPoints(Battle.Resisted(battle.StrengthOf(caster, spell.Damage), spell, squad), FixedMath.Whole - squad.Spared));
        long healing = Math.Min(battle.StrengthOf(caster, spell.Healing), squad.Figures.Sum(figure => figure.IsAlive ? squad.MaximumHealth - figure.Health : 0));
        long worth = (damage + healing) * squad.Unit.Price / FullHealth(squad);
        if (spell.Change is { } change && squad.Changes.All(entry => entry.Spell.Id != spell.Id))
        {
            worth += (spell.Target == SpellTarget.Friend ? 1 : -1) * WorthOfChange(battle, squad, change, Battle.DurationOf(spell, squad), dealt, taken);
        }

        return worth;
    }

    /// <summary>
    /// Gold that a change of a squad is worth to its side. A stronger squad makes others lose more, and so does one that strikes
    /// faster. A tougher one loses less itself, and one that moves faster is there sooner. What is only about blows helps nobody
    /// who shoots, and the other way round.
    /// </summary>
    private static long WorthOfChange(Battle battle, BattleSquad squad, SquadChange change, int duration, long dealt, long taken)
    {
        SquadChange effect = squad.EffectOf(change);
        long lasting = Math.Min(duration, TypicalFightMs);
        int stronger = effect.Attack + (squad.HasShotsLeft && !squad.FightsHandToHand ? effect.Shots + (effect.Aim * FixedMath.Whole / Math.Max(1, squad.Accuracy)) : effect.Blows);
        long more = dealt * (stronger - effect.Interval) / FixedMath.Whole * lasting / 1_000_000;
        long less = taken * effect.Armour / Math.Max(50, 100 + squad.Armour + effect.Armour) * lasting / 1_000_000;
        long most = squad.Figures.Sum(figure => (long)Math.Max(0, figure.Health)) * squad.Unit.Price / FullHealth(squad);
        long sooner = dealt > 0 || effect.Speed == 0 ? 0 : most * TimeSaved(battle, squad, effect.Speed, duration) / TypicalFightMs / WorthOfTime;
        return more + Math.Clamp(less, -most, most) + Math.Clamp(sooner, -most, most);
    }

    /// <summary>
    /// How much sooner another speed brings a squad to its nearest enemy, in milliseconds. Below 0 it comes later. Whoever
    /// stands still goes nowhere, however fast.
    /// </summary>
    /// <param name="speed">The change, in basis points of the present speed.</param>
    private static long TimeSaved(Battle battle, BattleSquad squad, int speed, int duration)
    {
        if (squad.Figures.All(figure => !figure.IsAlive || figure.StandingMs >= StandingMs))
        {
            return 0;
        }

        BattlePoint centre = squad.Centre;
        long[] ways = [.. battle.Squads.Where(enemy => enemy.Side != squad.Side && enemy.IsActive && Battle.CanSee(squad.Side, enemy)).Select(enemy => centre.SquaredDistanceTo(enemy.Centre))];
        if (ways.Length == 0)
        {
            return 0;
        }

        long nearest = FixedMath.Sqrt(ways.Min());
        int reach = squad.HasShotsLeft && !squad.FightsHandToHand ? squad.Range : squad.Unit.Melee.Reach;
        long way = Math.Max(0, nearest - reach - (2 * squad.Unit.Radius));

        // For as long as the change lasts, or until the squad is there, it covers more ground or less.
        long time = Math.Min(duration, way * 1000 / Math.Max(1, squad.Speed * (long)(FixedMath.Whole + speed) / FixedMath.Whole));
        return time * speed / FixedMath.Whole;
    }

    /// <summary>Whether shooters who run away still have to: somebody is close to them, or comes after them.</summary>
    private static bool IsFollowed(Battle battle, BattleSquad squad) => battle.Squads.Any(enemy =>
    {
        long distance = squad.Centre.SquaredDistanceTo(enemy.Centre);
        return enemy.Side != squad.Side && IsFighting(enemy) && Battle.CanSee(squad.Side, enemy)
            && (distance <= (long)AtEase * AtEase || (distance <= (long)Flight * Flight && ComesFor(enemy, squad)));
    });

    private static bool ComesFor(BattleSquad enemy, BattleSquad squad) => enemy.Quarry == squad.Index || Battle.IsComingFor(enemy, squad);

    /// <summary>
    /// Where shooters go when someone slower comes for them and is too close: the open side of the field from which they can
    /// shoot again. Null when there is no need, or no room. Shooters whom the player told to fight hand to hand
    /// have no need, nor have large creatures, and nobody runs away from enemies who leave or fight somebody else.
    /// </summary>
    private static BattlePoint? Escape(Battle battle, BattleSquad squad)
    {
        if (!Battle.KeepsItsDistance(squad))
        {
            return null;
        }

        BattlePoint centre = squad.Centre;
        BattleSquad[] enemies = [.. battle.Squads.Where(enemy => enemy.Side != squad.Side && IsFighting(enemy) && Battle.CanSee(squad.Side, enemy))];
        if (enemies.Where(enemy => ComesFor(enemy, squad)).MinBy(enemy => centre.SquaredDistanceTo(enemy.Centre)) is not { } nearest)
        {
            return null;
        }

        bool canBeCaught = nearest.Unit.Speed * 5 / 4 > squad.Unit.Speed;
        if (canBeCaught || centre.SquaredDistanceTo(nearest.Centre) > (long)Danger * Danger)
        {
            return null;
        }

        BattlePoint refuge = Torus.Directions
            .Select(direction => battle.Arena.Clamp(new BattlePoint(centre.X + (direction.X * Flight), centre.Y + (direction.Y * Flight))))
            .MaxBy(Distance);
        return Distance(refuge) > 4L * Danger * Danger ? refuge : null;

        long Distance(BattlePoint point) => enemies.Min(enemy => point.SquaredDistanceTo(enemy.Centre));
    }
}
