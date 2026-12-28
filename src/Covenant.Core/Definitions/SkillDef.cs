namespace Covenant.Core.Definitions;

/// <summary>
/// What a champion brings to their army: something precious that they carry, or one rank of a skill. Its numbers say all that
/// it does, and several of them add up.
/// </summary>
public interface IBenefit
{
    public string Name { get; }

    /// <summary>Whom <see cref="Army"/> is for: only squads that can shoot, only those that cannot, or null for everybody.</summary>
    public bool? Shoots { get; }

    /// <summary>What is different in battle about every squad in the army of the champion, as far as <see cref="Shoots"/> lets it.</summary>
    public SquadChange? Army { get; }

    /// <summary>What is different in battle about the champion alone.</summary>
    public SquadChange? Bearer { get; }

    /// <summary>Movement that the squads of the army have in addition every turn.</summary>
    public int March { get; }

    /// <summary>How much farther the army sees.</summary>
    public int Sight { get; }

    /// <summary>Share of full health that the squads of the army regain in addition every turn.</summary>
    public int Healing { get; }

    /// <summary>What the champion has in addition every turn, if they have any mana.</summary>
    public int Mana { get; }

    /// <summary>How much more gold the army finds in a place that it takes, in basis points of what is there.</summary>
    public int Loot { get; }
}

/// <summary>
/// What a champion can learn when they gain a level. Its numbers are those of one rank: with two ranks it helps twice as much.
/// Of each skill only the highest rank in an army counts, so several champions never add the same one up. Only what helps
/// the champion alone helps each of them.
/// </summary>
/// <param name="Shoots">See <see cref="IBenefit.Shoots"/>.</param>
/// <param name="Army">See <see cref="IBenefit.Army"/>.</param>
/// <param name="Bearer">See <see cref="IBenefit.Bearer"/>.</param>
/// <param name="March">See <see cref="IBenefit.March"/>.</param>
/// <param name="Sight">See <see cref="IBenefit.Sight"/>.</param>
/// <param name="Healing">See <see cref="IBenefit.Healing"/>.</param>
/// <param name="Mana">See <see cref="IBenefit.Mana"/>.</param>
/// <param name="Loot">See <see cref="IBenefit.Loot"/>.</param>
/// <param name="SchoolOnly">
/// Whether champions only learn it at a school, see <see cref="BuildingDef.Studies"/>. Then nobody chooses it at a new level, and it is
/// never the skill that is somebody's own. It is for what only some of them could use.
/// </param>
public sealed record SkillDef(
    string Id, string Name, bool? Shoots = null, SquadChange? Army = null, SquadChange? Bearer = null, int March = 0, int Sight = 0, int Healing = 0, int Mana = 0,
    int Loot = 0, bool SchoolOnly = false) : IBenefit
{
    /// <summary>Whether it helps in battle. All others help on the way.</summary>
    public bool IsForBattle => Army is not null || Bearer is not null || Mana > 0;

    /// <summary>Whether it does something for the champion alone. Then it helps everybody who knows it, whoever else in the army does.</summary>
    public bool HelpsAlone => Bearer is not null || Mana > 0;
}
