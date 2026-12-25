namespace Covenant.Core.Definitions;

/// <summary>When an ability does something.</summary>
public enum AbilityKind
{
    /// <summary>When its champion is told to use it, once in every battle.</summary>
    Order,

    /// <summary>By itself, as long as its champion is in the battle.</summary>
    Battle,

    /// <summary>By itself, for the army with which its champion marches.</summary>
    March,

    /// <summary>On the map, when its champion is told to do it at a place of others.</summary>
    Deed,
}

/// <summary>What a champion does secretly at a place of others, see <see cref="DeedRules"/>.</summary>
public enum DeedKind
{
    /// <summary>Takes gold: from a rival what the place makes in some turns, and from a lair a share of what is there.</summary>
    Steal,

    /// <summary>Damages a place of a rival, so that for some turns it makes nothing but food, and nobody joins or builds there.</summary>
    Sabotage,
}

/// <summary>How somebody hides in the middle of a battle.</summary>
/// <param name="Clear">No enemy may be this close, in milli-tiles from the middle of one figure to that of another.</param>
/// <param name="UnhurtMs">For this long nobody may have hurt them.</param>
/// <param name="StrikesHardMs">Their first blow is critical, and so are all others in this time after it.</param>
public sealed record HideDef(int Clear, int UnhurtMs, int StrikesHardMs);

/// <summary>
/// What champions of some kinds can do because of what they are. Skills are learned on top of that, and spells belong to those with
/// mana. Its numbers say all that it does.
/// </summary>
/// <param name="Units">Ids of every <see cref="UnitDef"/> that has it. All of them are champions.</param>
/// <param name="Worth">Gold that it is worth to an army in a battle at level 1, measured by the report on abilities.</param>
/// <param name="Radius">
/// Own squads that have their middle this close to the middle of the champion are helped as well, in milli-tiles. 0 for the champion
/// alone.
/// </param>
/// <param name="DurationMs">For how long an order works.</param>
/// <param name="Change">What is different about those whom it reaches, or null. By itself it helps only the others, and never the champion.</param>
/// <param name="Worst">The worst that the force of a hit can do to those whom an order reaches, or null for no difference.</param>
/// <param name="Sweep">Whom the blows of the champion hit beside the one that they aim at, or null.</param>
/// <param name="Force">The force of the blows of the champion, in basis points of the usual one, or null for no difference.</param>
/// <param name="Spared">How much of the damage of shots and spells the champion and those around are spared, in basis points.</param>
/// <param name="WhileFightingMs">It only works while the champion fights hand to hand, and for this long afterwards. 0 for all the time.</param>
/// <param name="Hide">How the champion hides, or null for whoever does not.</param>
/// <param name="Quiet">From how much of the usual distance others see the army of the champion, in basis points. 0 for no difference.</param>
/// <param name="Tends">
/// So much health the army gets back for each point of mana that the champion has left when the next turn of their side begins, at
/// level 1. It grows with the level like spells that heal.
/// </param>
/// <param name="Deed">What the champion does at places of others, or null. How that goes says <see cref="GameRules.Deeds"/>.</param>
public sealed record AbilityDef(
    string Id, string Name, IReadOnlyList<string> Units, AbilityKind Kind, int Worth = 0, int Radius = 0, int DurationMs = 0, SquadChange? Change = null,
    Stagger? Worst = null, SweepDef? Sweep = null, int? Force = null, int Spared = 0, int WhileFightingMs = 0, HideDef? Hide = null, int Quiet = 0, int Tends = 0, DeedKind? Deed = null);
