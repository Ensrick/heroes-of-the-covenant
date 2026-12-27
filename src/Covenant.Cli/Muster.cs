using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>What the same champion brings to both sides of a battle.</summary>
[Flags]
internal enum Champions
{
    None = 0,
    Strength = 1,
    WithAbilities = 3,
    WithSpells = 5,
    WithBoth = 7,
}

/// <summary>The armies of the table, and the battles between them. Every report that uses it sees the same armies on the same fields.</summary>
internal sealed class Muster(GameContent content, IReadOnlyList<UnitDef> troops)
{
    private readonly UnitDef[] _champions = [.. content.Units.Values.Where(unit => unit.Role == UnitRole.Champion).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
    private readonly FaithDef[] _faiths = [.. content.Faiths.Values.Where(faith => content.SpellsOf(faith.Id).Count > 0).OrderBy(faith => faith.Id, StringComparer.Ordinal)];

    /// <summary>What an ordinary squad costs on average.</summary>
    private readonly int _usualPrice = troops.Sum(unit => unit.Price) / troops.Count;

    /// <param name="Word">With this somebody asks for it.</param>
    /// <param name="Squads">The gold is enough for so many ordinary squads.</param>
    /// <param name="Slots">See <see cref="Battle.Slots"/>. Null in the open.</param>
    public sealed record Size(string Word, int Squads, int? Slots);

    /// <param name="Name">What it is called in a table.</param>
    /// <param name="Draw">Its squads for some gold.</param>
    public sealed record Entry(string Name, Func<int, Rng, UnitDef[]> Draw);

    /// <summary>In the open, everybody fights. At a place like a hamlet, twice as many as have room come.</summary>
    public static IReadOnlyList<Size> Sizes { get; } = [new("small", 6, null), new("large", 12, null), new("crowded", 12, 6)];

    /// <summary>In the order of the table.</summary>
    public IReadOnlyList<Entry> Armies { get; } =
        [.. Recipe.Sensible(troops).Select(recipe => new Entry(recipe.Name, recipe.Draw)), new("drawn by lot", (gold, dice) => Recipe.ForGold(Appraiser.Draw(troops, gold, dice), gold))];

    public static char LetterOf(int army) => (char)('A' + army);

    public int GoldFor(Size size) => size.Squads * _usualPrice;

    /// <summary>The same number gives an army the same squads, whoever it meets. Before the battle nobody has given an order yet.</summary>
    /// <param name="side">Of the first army.</param>
    /// <param name="champions">Whether both have the same champion on top, and what that can do.</param>
    /// <param name="only">The one ability that they have then. Null for all of theirs.</param>
    public Battle Begin(Entry ours, Entry theirs, int side, Size size, Champions champions, int number, AbilityDef? only = null)
    {
        (Entry attacker, Entry defender) = side == Battle.Attacker ? (ours, theirs) : (theirs, ours);
        return new Encounter(content.Rules, Setups(attacker, GoldFor(size), champions, number, only), Setups(defender, GoldFor(size), champions, number, only), number % 2 == 0 ? FieldLayout.Sides : FieldLayout.Corners, size.Slots)
            .Begin(seed: 12, number);
    }

    /// <summary>How many squads such an army has on average.</summary>
    public double SquadsOf(Entry army, Size size) => Enumerable.Range(0, 100).Average(number => Draw(army, GoldFor(size), number).Length);

    private static UnitDef[] Draw(Entry army, int gold, int number) => army.Draw(gold, Rng.ForPurpose(1, "table", number));

    /// <summary>The champion of both sides in a battle, and whose first spells they know.</summary>
    public (UnitDef? Champion, FaithDef? Faith) LeaderOf(int number)
    {
        Rng dice = Rng.ForPurpose(1, "champions", number);
        return _champions.Length == 0 ? default : (_champions[dice.Next(_champions.Length)], _faiths.Length == 0 ? null : _faiths[dice.Next(_faiths.Length)]);
    }

    /// <summary>The strongest stand first, as in the armies of computer players.</summary>
    private SquadSetup[] Setups(Entry army, int gold, Champions champions, int number, AbilityDef? only)
    {
        UnitDef[] units = Draw(army, gold, number);
        SpellDef[] spells = [];
        if (champions != Champions.None && LeaderOf(number) is ({ } champion, var faith))
        {
            units = [.. units, champion];
            spells = faith is null || !champions.HasFlag(Champions.WithSpells) ? [] : [.. content.SpellsOf(faith.Id).Where(spell => spell.Building is null)];
        }

        return [.. Duels.Setups([.. units.OrderByDescending(unit => Combat.StrengthOf(content.Rules, unit, 1, unit.Health * unit.Figures))], spells)
            .Select(squad => squad.Unit.Role == UnitRole.Champion && champions.HasFlag(Champions.WithAbilities) ? squad with { Abilities = [.. content.AbilitiesOf(squad.Unit).Where(ability => only is null || ability == only)] } : squad)];
    }
}
