using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <summary>What champions with a <see cref="DeedKind"/> can do at places of others, how likely it works, and what comes of it.</summary>
/// <param name="Reach">How close they have to be to the place, in movement points: 142 are two tiles in any direction.</param>
/// <param name="Movement">So much of their march they need for it. It takes all that is left.</param>
/// <param name="Odds">
/// How likely it works, in basis points: first for whoever has nothing against them, and then for every step that makes it harder.
/// </param>
/// <param name="Harm">The share of their full health that they lose when somebody catches them. Whoever has no more than that left cannot try.</param>
/// <param name="Watch">For so many turns nobody can do a deed anywhere in the realm afterwards, whether it worked or not.</param>
/// <param name="StolenTurns">What is stolen from a rival is what the place itself makes in so many turns.</param>
/// <param name="SabotagedTurns">For so many turns of its owner a place makes nothing but food.</param>
/// <param name="LairShare">The share of the gold in a lair that can be stolen, in basis points. The rest stays for whoever fights for it.</param>
/// <param name="LairMost">They never carry away more gold than this from a lair, however much is there.</param>
/// <param name="StrongLair">Lairs of this tier and above are a step harder, like towns.</param>
/// <param name="EasierAt">At each of these levels of the champion it gets a step easier, the lowest first.</param>
public sealed record DeedRules(
    int Reach, int Movement, IReadOnlyList<int> Odds, int Harm, int Watch, int StolenTurns, int SabotagedTurns, int LairShare, int LairMost, int StrongLair, IReadOnlyList<int> EasierAt)
{
    /// <summary>What can be stolen from a lair with so much gold.</summary>
    /// <param name="better">By how much whoever steals does it better, see <see cref="AbilityDef.Better"/>.</param>
    public int FromLairWith(int gold, int better) => Math.Min(gold, Math.Min(More(LairMost, better), FixedMath.ApplyBasisPoints(gold, More(LairShare, better))));

    /// <summary>For how many turns of its owner somebody damages a place. Only whole turns count.</summary>
    /// <param name="better">By how much they do it better, see <see cref="AbilityDef.Better"/>.</param>
    public int DamagedTurns(int better) => More(SabotagedTurns, better);

    internal static int More(int value, int better) => value + FixedMath.ApplyBasisPoints(value, better);
}
