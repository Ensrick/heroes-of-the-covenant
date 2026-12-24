using Covenant.Core.Definitions;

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
        foreach (BattleSquad helped in reached)
        {
            Raise(helped, new Voice(ability, Tick + (ability.DurationMs / TickMs), helped == squad));
        }

        _news.Add(new AbilityUsed(squad.Index, ability, reached.Length));
        return true;
    }

    /// <summary>Why a champion cannot use an ability now. The first reason, if there are several.</summary>
    /// <param name="ability">Place in <see cref="BattleSquad.Abilities"/>.</param>
    public static AbilityHurdle HurdleFor(BattleSquad squad, int ability) =>
        squad.IsUsed(ability) ? AbilityHurdle.Used
        : squad.FigureList.Exists(figure => figure.IsAlive && (figure.IsInterrupted || figure.Thrown != default)) ? AbilityHurdle.Down
        : AbilityHurdle.None;

    /// <summary>Everyone whom an ability helps when a champion uses it now, or as long as it works by itself: the champion and those around.</summary>
    public IEnumerable<BattleSquad> ReachedBy(BattleSquad squad, AbilityDef ability)
    {
        BattlePoint centre = squad.Centre;
        return _squads.Where(other => other == squad
            || (ability.Radius > 0 && other.Side == squad.Side && other.IsActive && other.Centre.SquaredDistanceTo(centre) <= (long)ability.Radius * ability.Radius));
    }

    /// <summary>The same ability a second time only makes it last longer.</summary>
    private static void Raise(BattleSquad squad, Voice voice)
    {
        int known = squad.VoiceList.FindIndex(other => other.Ability.Id == voice.Ability.Id);
        if (known < 0)
        {
            squad.VoiceList.Add(voice);
            return;
        }

        Voice before = squad.VoiceList[known];
        squad.VoiceList[known] = voice with { EndsAt = Math.Max(before.EndsAt, voice.EndsAt), IsOwn = before.IsOwn || voice.IsOwn };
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

    private static void Surround(BattleSquad squad, Aura aura)
    {
        int known = squad.AuraList.FindIndex(other => other.Ability.Id == aura.Ability.Id);
        if (known < 0)
        {
            squad.AuraList.Add(aura);
        }
        else if (!aura.IsOwn)
        {
            squad.AuraList[known] = aura;
        }
    }
}
