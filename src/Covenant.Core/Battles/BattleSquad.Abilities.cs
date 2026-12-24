using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>An ability that somebody has used and that still works on a squad.</summary>
/// <param name="EndsAt">The tick on which it ends.</param>
/// <param name="IsOwn">Whether the squad has used it itself. What an ability does for the blows of its champion helps nobody else.</param>
public readonly record struct Voice(AbilityDef Ability, int EndsAt, bool IsOwn);

/// <summary>An ability that helps a squad by itself, for as long as whoever has it is close.</summary>
/// <param name="IsOwn">Whether only the squad itself has it. A change is for those around a champion, and not for the champion.</param>
public readonly record struct Aura(AbilityDef Ability, bool IsOwn);

/// <content>What the abilities of champions make different about a squad.</content>
public sealed partial class BattleSquad
{
    /// <summary>Nobody has hurt it for this long at least, or for longer.</summary>
    internal const int LongUnhurtMs = 60_000;

    private uint _used;

    /// <summary>What it can be told to do, once in every battle. The place in this list is the number of the ability.</summary>
    public IReadOnlyList<AbilityDef> Abilities { get; }

    /// <summary>What it does by itself.</summary>
    public IReadOnlyList<AbilityDef> Standing { get; }

    /// <summary>Abilities that somebody has used and that still work on it. Two champions who use the same one do not add up.</summary>
    public IReadOnlyList<Voice> Voices => VoiceList;

    /// <summary>What helped it in the last tick because of those around it. Two champions who have the same one do not add up either.</summary>
    public IReadOnlyList<Aura> Auras => AuraList;

    /// <summary>Whether it has used an ability up in this battle.</summary>
    public bool IsUsed(int ability) => (_used & (1u << ability)) != 0;

    /// <summary>How much of the damage of shots and spells it is spared, in basis points.</summary>
    public int Spared
    {
        get
        {
            int most = 0;
            foreach (Aura aura in AuraList)
            {
                most = Math.Max(most, aura.Ability.Spared);
            }

            return most;
        }
    }

    /// <summary>The worst that the force of a hit can do to it now.</summary>
    internal Stagger WorstStagger
    {
        get
        {
            Stagger worst = Unit.WorstStagger;
            foreach (Voice voice in VoiceList)
            {
                worst = voice.Ability.Worst is { } limit && limit < worst ? limit : worst;
            }

            return worst;
        }
    }

    /// <summary>Whom its blows hit beside the one that they aim at. Null for nobody.</summary>
    internal SweepDef? Sweep => OwnVoice(ability => ability.Sweep is not null)?.Sweep ?? Unit.Melee.Sweep;

    /// <summary>The force of its blows, in basis points of the usual one.</summary>
    internal int ForceShare => OwnVoice(ability => ability.Force is not null)?.Force ?? FixedMath.Whole;

    internal List<Voice> VoiceList { get; } = [];

    internal List<Aura> AuraList { get; } = [];

    /// <summary>For how much longer it counts as somebody who has just fought hand to hand. 0 for whoever has no ability that asks for it.</summary>
    internal int FoughtMs { get; set; }

    /// <summary>For how long nobody has hurt it, up to <see cref="LongUnhurtMs"/>.</summary>
    internal int UnhurtMs { get; set; } = LongUnhurtMs;

    internal void Use(int ability) => _used |= 1u << ability;

    /// <summary>Everything about abilities that decides the rest of the battle. What helps it by itself follows from where everybody is.</summary>
    internal void AddAbilitiesTo(StateHash hash)
    {
        if (Abilities.Count + Standing.Count > 0)
        {
            hash.Add(_used);
            hash.Add(FoughtMs);
            hash.Add(UnhurtMs);
        }

        foreach (Voice voice in VoiceList)
        {
            hash.Add(voice.Ability.Id);
            hash.Add(voice.EndsAt);
            hash.Add(voice.IsOwn ? 1 : 0);
        }
    }

    private AbilityDef? OwnVoice(Predicate<AbilityDef> isIt)
    {
        foreach (Voice voice in VoiceList)
        {
            if (voice.IsOwn && isIt(voice.Ability))
            {
                return voice.Ability;
            }
        }

        return null;
    }

    private int SumOfAbilities(Func<SquadChange, int> part)
    {
        int sum = 0;
        foreach (Voice voice in VoiceList)
        {
            sum += voice.Ability.Change is { } change ? part(change) : 0;
        }

        foreach (Aura aura in AuraList)
        {
            sum += !aura.IsOwn && aura.Ability.Change is { } change ? part(change) : 0;
        }

        return sum;
    }
}
