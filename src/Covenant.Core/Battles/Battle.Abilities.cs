using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>Tells a champion to use an ability. It keeps its order.</summary>
/// <param name="Ability">Place in <see cref="BattleSquad.Abilities"/>.</param>
public readonly record struct AbilityCall(int Side, int Squad, int Ability);

/// <summary>Why a champion cannot use an ability now.</summary>
public enum AbilityHurdle
{
    None,

    /// <summary>It is used up until the next battle.</summary>
    Used,

    /// <summary>The champion lies on the ground, flies or reels.</summary>
    Down,

    /// <summary>Nobody hides from somebody who stands right there. See <see cref="HideDef.Clear"/>.</summary>
    EnemyNear,

    /// <summary>Nor while somebody hurts them. See <see cref="HideDef.UnhurtMs"/>.</summary>
    JustHurt,
}

/// <content>
/// What champions can do beside fighting. Some of it they do when they are told to, once in every battle, and some of it by
/// themselves. None of it changes an order.
/// </content>
public sealed partial class Battle
{
    /// <summary>What has happened since the last tick. The next one tells it.</summary>
    private readonly List<BattleEvent> _news = [];

    /// <summary>Whether anybody has an ability that works by itself. Without any nobody looks who stands beside whom.</summary>
    private bool _hasStanding;

    /// <returns>False when there is no such ability, and when something prevents it now, see <see cref="HurdleFor"/>.</returns>
    public bool Give(AbilityCall call)
    {
        if (Commanded(call.Side, call.Squad) is not { } squad || call.Ability < 0 || call.Ability >= squad.Abilities.Count || HurdleFor(squad, call.Ability) != AbilityHurdle.None)
        {
            return false;
        }

        AbilityDef ability = squad.Abilities[call.Ability];
        BattleSquad[] reached = [.. ReachedBy(squad, ability)];
        squad.Use(call.Ability);
        if (ability.Change is not null || ability.Worst is not null || ability.Sweep is not null || ability.Force is not null)
        {
            foreach (BattleSquad helped in reached)
            {
                Raise(helped, new Voice(ability, Tick + (ability.DurationMs / TickMs), helped == squad));
            }
        }

        _news.Add(new AbilityUsed(squad.Index, ability, reached.Length));
        if (ability.Hide is { } hide)
        {
            Hide(squad, hide, ability.DurationMs);
        }

        return true;
    }

    /// <summary>Why a champion cannot use an ability now. The first reason, if there are several.</summary>
    /// <param name="ability">Place in <see cref="BattleSquad.Abilities"/>.</param>
    public AbilityHurdle HurdleFor(BattleSquad squad, int ability)
    {
        HideDef? hide = squad.Abilities[ability].Hide;
        return squad.IsUsed(ability) ? AbilityHurdle.Used
            : squad.FigureList.Exists(figure => figure.IsAlive && (figure.IsInterrupted || figure.Thrown != default)) ? AbilityHurdle.Down
            : hide is null ? AbilityHurdle.None
            : IsAnyoneWithin(squad, hide.Clear) ? AbilityHurdle.EnemyNear
            : squad.UnhurtMs < hide.UnhurtMs ? AbilityHurdle.JustHurt
            : AbilityHurdle.None;
    }

    /// <summary>
    /// Everyone whom an ability helps when a champion uses it now, or as long as it works by itself: the champion and those around.
    /// Whoever retreats does not listen to a champion any more, see <see cref="LeaveOthers"/>.
    /// </summary>
    public IEnumerable<BattleSquad> ReachedBy(BattleSquad squad, AbilityDef ability)
    {
        BattlePoint centre = squad.Centre;
        return _squads.Where(other => (other == squad
            || (ability.Radius > 0 && other.Side == squad.Side && other.IsActive && other.Centre.SquaredDistanceTo(centre) <= (long)ability.Radius * ability.Radius))
            && (ability.Kind == AbilityKind.Battle || ability.Radius == 0 || other.Order.Kind != OrderKind.Retreat));
    }

    /// <summary>
    /// Whether a side sees a squad. Everybody sees everything in a battle but an enemy who hides. Whoever looks for enemies asks this,
    /// for captains as for players. A body is in the way all the same, and whoever hits it by chance hits it.
    /// </summary>
    public static bool CanSee(int side, BattleSquad squad) => squad.Side == side || !squad.IsHidden;

    /// <summary>Whether a squad of the enemy, or of the own side, is there to be attacked or to be cast on.</summary>
    private bool CanFind(BattleSquad squad, int target) => IsActive(target) && CanSee(squad.Side, _squads[target]);

    /// <summary>Whether an enemy whom a squad sees is this close to it, from the middle of one figure to that of another.</summary>
    private bool IsAnyoneWithin(BattleSquad squad, int distance) => _squads.Exists(other => other.Side != squad.Side && other.IsActive && CanSee(squad.Side, other)
        && other.FigureList.Exists(enemy => enemy.IsAlive
            && squad.FigureList.Exists(figure => figure.IsAlive && figure.Position.SquaredDistanceTo(enemy.Position) <= (long)distance * distance)));

    /// <summary>
    /// From now on no enemy finds the squad. Whoever has struck at it has nobody, and whoever goes for it or casts on it goes on with
    /// something else in the next tick. What flies already still lands.
    /// </summary>
    private void Hide(BattleSquad squad, HideDef hide, int durationMs)
    {
        squad.Hiding = hide;
        squad.HiddenMs = durationMs;
        if (squad.Order.Kind == OrderKind.Cast)
        {
            GoOn(squad);
        }

        foreach (BattleFigure figure in _figures)
        {
            if (figure.Victim >= 0 && _squadOfFigure[figure.Victim] == squad)
            {
                figure.Victim = -1;
            }
        }

        _news.Add(new SquadHidden(squad.Index));
    }

    /// <summary>The first blow out of hiding is already one of those that strike hard. Does nothing for whoever does not hide.</summary>
    private void StrikeFromHiding(BattleSquad squad)
    {
        if (squad.IsHidden)
        {
            // This tick counts, however short it is.
            squad.StrikesHardMs = Math.Max(TickMs, squad.Hiding?.StrikesHardMs ?? 0);
            Uncover(squad);
        }
    }

    /// <summary>What a critical blow of one squad that is tried does to somebody of another one on average, after armour and defence.</summary>
    internal long HardBlowOf(BattleSquad squad, BattleSquad others) =>
        (long)BlowOf(squad, others) * _rules.CriticalDamage / FixedMath.Whole * squad.Unit.Melee.Accuracy / FixedMath.Whole * Combat.Landing(_rules, others.Unit) / FixedMath.Whole;

    private void Uncover(BattleSquad squad)
    {
        if (squad.IsHidden)
        {
            squad.HiddenMs = 0;
            _events.Add(new SquadUncovered(squad.Index));
        }
    }

    /// <summary>
    /// Whoever retreats runs for their life and does what nobody else does, so what a champion has told several squads ends for them.
    /// Otherwise a lord who has told everybody to stand together, and is slow himself, would hardly ever get away.
    /// </summary>
    private static void LeaveOthers(BattleSquad squad)
    {
        if (squad.Order.Kind == OrderKind.Retreat)
        {
            squad.VoiceList.RemoveAll(voice => voice.Ability.Radius > 0);
        }
    }

    /// <summary>The same ability a second time only makes it last longer. If one of the two champions does more with it, that counts.</summary>
    private static void Raise(BattleSquad squad, Voice voice)
    {
        int known = squad.VoiceList.FindIndex(other => other.Ability.Id == voice.Ability.Id);
        if (known < 0)
        {
            squad.VoiceList.Add(voice);
            return;
        }

        Voice before = squad.VoiceList[known];
        squad.VoiceList[known] = new Voice(before.Ability.Better > voice.Ability.Better ? before.Ability : voice.Ability, Math.Max(before.EndsAt, voice.EndsAt), before.IsOwn || voice.IsOwn);
    }

    /// <summary>Lets time go by for everything that champions have used, and looks whom the others help by themselves.</summary>
    private void AdvanceAbilities()
    {
        foreach (BattleSquad squad in _squads)
        {
            if (squad.VoiceList.Count > 0)
            {
                squad.VoiceList.RemoveAll(voice => voice.EndsAt <= Tick);
            }

            squad.UnhurtMs = Math.Min(BattleSquad.LongUnhurtMs, squad.UnhurtMs + TickMs);
            squad.FoughtMs = Math.Max(0, squad.FoughtMs - TickMs);
            squad.StrikesHardMs = Math.Max(0, squad.StrikesHardMs - TickMs);
            if (squad.HiddenMs > TickMs)
            {
                squad.HiddenMs -= TickMs;
            }
            else
            {
                Uncover(squad);
            }
        }

        if (!_hasStanding)
        {
            return;
        }

        foreach (BattleSquad squad in _squads)
        {
            squad.AuraList.Clear();
            foreach (AbilityDef ability in squad.Standing)
            {
                if (ability.WhileFightingMs > 0 && squad.FigureList.Exists(figure => _fights[figure.Id]))
                {
                    // In this tick, and for so long afterwards.
                    squad.FoughtMs = Math.Max(squad.FoughtMs, ability.WhileFightingMs + TickMs);
                }
            }
        }

        foreach (BattleSquad squad in _squads)
        {
            if (!squad.IsActive)
            {
                continue;
            }

            foreach (AbilityDef ability in squad.Standing)
            {
                if (ability.WhileFightingMs > 0 && squad.FoughtMs == 0)
                {
                    continue;
                }

                foreach (BattleSquad helped in ReachedBy(squad, ability))
                {
                    if (helped != squad || ability.Spared > 0)
                    {
                        Surround(helped, new Aura(ability, helped == squad));
                    }
                }
            }
        }
    }

    /// <summary>Two who have the same ability do not add up. If one of them does more with it, that counts.</summary>
    private static void Surround(BattleSquad squad, Aura aura)
    {
        int known = squad.AuraList.FindIndex(other => other.Ability.Id == aura.Ability.Id);
        if (known < 0)
        {
            squad.AuraList.Add(aura);
            return;
        }

        Aura before = squad.AuraList[known];
        squad.AuraList[known] = new Aura(aura.Ability.Better > before.Ability.Better ? aura.Ability : before.Ability, before.IsOwn && aura.IsOwn);
    }
}
