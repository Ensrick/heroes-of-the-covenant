using System.Collections.Frozen;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Whether it is as good to carry shields as to fight with both hands, which are the numbers of the unit files, and whether better
/// weapons and armour are worth in battle what they count for the strength of an army.
/// </summary>
internal static class KitReport
{
    private const int Battles = 800;

    /// <summary>Gold that every type with this choice is worth behind shields, and how strong whole armies are that have them.</summary>
    /// <param name="troops">The conventional types as they are in the unit files.</param>
    /// <param name="edge">See <see cref="Appraiser.EdgeOfTenPercent"/>.</param>
    public static void Print(GameContent content, IReadOnlyList<UnitDef> troops, int edge, List<string> problems)
    {
        const int PriceTolerance = 10;
        const int Tolerance = 200;
        if (content.Rules.Equipment.Shield is not { } shield)
        {
            return;
        }

        UnitDef[] types = [.. troops.Where(type => type.Arms is { Hands: true })];
        int[][] worth = new int[types.Length][];

        // With the same id they fight the same battles.
        Parallel.For(0, types.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row => worth[row] =
            [.. new[] { types[row], With(shield, types[row]) }.Select(version => Appraiser.WorthOf(content.Rules, version, troops, Battles, edge, seed: 1))]);
        Console.WriteLine($"Shields: gold that the same troops are worth without and with them, from {Battles} battles.");
        Console.WriteLine($"{"unit",-26}{"price",7}{"both hands",12}{"shields",9}");
        for (int row = 0; row < types.Length; row++)
        {
            Console.WriteLine($"{types[row].Id,-26}{types[row].Price,7}{worth[row][0],12}{worth[row][1],9}");
            if (Math.Abs(worth[row][1] - types[row].Price) * 100 > types[row].Price * PriceTolerance)
            {
                problems.Add($"{types[row].Id} costs {types[row].Price} but is worth {worth[row][1]} with a shield.");
            }
        }

        int lead = Appraiser.LeadOf(WithoutCustoms(content), PeopleWith(content, Grip.Shield), troops, Battles, edge, seed: 1);
        Console.WriteLine($"An army whose infantry has shields is {lead / 100m:F1}% better than the same one with both hands, from {Battles} battles.");
        if (Math.Abs(lead) > Tolerance)
        {
            problems.Add($"Shields and both hands are not worth the same: shields give {lead / 100m:F1}%.");
        }
    }

    /// <summary>How strong whole armies are whose weapons and armour are all better made, and how much stronger the game takes them for.</summary>
    /// <param name="troops">The conventional types as they are in the unit files.</param>
    /// <param name="edge">See <see cref="Appraiser.EdgeOfTenPercent"/>.</param>
    public static void PrintCraft(GameContent content, IReadOnlyList<UnitDef> troops, int edge, List<string> problems)
    {
        const int Tolerance = 300;
        GameContent plain = WithoutCustoms(content);
        FactionDef people = PeopleWith(content, Grip.BothHands);
        int[] leads = new int[content.Rules.Equipment.Best];
        Parallel.For(0, leads.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, step =>
            leads[step] = Appraiser.LeadOf(plain, people, troops, Battles, edge, seed: 1, new Kit(step + 1)));
        for (int craft = 1; craft <= leads.Length; craft++)
        {
            // Everybody in the same army costs about as much, so the usual gain of a type is that of the army.
            int counted = (int)troops.Average(type => Combat.GainFrom(type, SquadChange.Sum(content.CraftOf(new Kit(craft)))));
            Console.WriteLine($"An army whose weapons and armour are all +{craft} is {leads[craft - 1] / 100m:F1}% better, from {Battles} battles, and counts for {counted / 100m:F1}% more.");
            if (Math.Abs(leads[craft - 1] - counted) > Tolerance)
            {
                problems.Add($"Weapons and armour of +{craft} make an army {leads[craft - 1] / 100m:F1}% better, but it counts for {counted / 100m:F1}% more.");
            }
        }
    }

    /// <summary>The culture and the races shall not matter here.</summary>
    private static GameContent WithoutCustoms(GameContent content) => content with
    {
        Cultures = content.Cultures.Values.Select(culture => culture with { Customs = null }).ToFrozenDictionary(culture => culture.Id),
        Races = content.Races.Values.Select(race => race with { Deeper = null }).ToFrozenDictionary(race => race.Id),
    };

    private static FactionDef PeopleWith(GameContent content, Grip grip)
    {
        string standard = content.Races.Values.Single(race => race.Traits is null).Id;
        return content.ReadyMadeFactions()[0] with { Races = [standard, standard, standard], Grip = grip };
    }

    /// <summary>The same type as if the change were in its file.</summary>
    private static UnitDef With(SquadChange change, UnitDef type) => type with
    {
        Armour = type.Armour + change.Armour,
        Melee = type.Melee with { Attack = FixedMath.ApplyBasisPoints(type.Melee.Attack, FixedMath.Whole + change.Attack + change.Blows) },
    };
}
