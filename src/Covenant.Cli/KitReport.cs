using System.Collections.Frozen;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Whether it is as good to carry shields as to fight with both hands, which are the numbers of the unit files, and whether better
/// things of each kind are worth in battle what they count for the strength of an army.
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

    /// <summary>How strong whole armies are whose things of one kind, or of all of them, are better made, and how much stronger the game takes them for.</summary>
    /// <param name="troops">The conventional types as they are in the unit files.</param>
    /// <param name="edge">See <see cref="Appraiser.EdgeOfTenPercent"/>.</param>
    public static void PrintCraft(GameContent content, IReadOnlyList<UnitDef> troops, int edge, List<string> problems)
    {
        const int Tolerance = 200;

        // An army that is much better wins nearly everything, so beyond this its lead says hardly any more how much better it is.
        const int MostToCompare = 1000;
        GameContent plain = WithoutCustoms(content);
        FactionDef people = PeopleWith(content, Grip.BothHands);
        (string Name, Kit Kit)[] kits =
        [
            .. from kind in Kit.Kinds
               where content.Rules.Equipment.Steps?.Of(kind) is not null
               from steps in Enumerable.Range(1, content.Rules.Equipment.Best)
               select ($"{kind.ToString().ToLowerInvariant()} +{steps}", new Kit(0).With(kind, steps)),
            .. Enumerable.Range(1, content.Rules.Equipment.Best).Select(steps => ($"all of it +{steps}", new Kit(steps))),
        ];

        // Everybody in the same army costs about as much, so the usual gain of a type is that of the army.
        int[] counted = [.. kits.Select(kit => (int)troops.Average(type => GearWorth.GainFrom(content.Rules, type, SquadChange.Sum(content.CraftOf(type, kit.Kit)))))];
        int[] leads = new int[counted.Length];
        int[] expected = new int[counted.Length];
        Parallel.For(0, 2 * counted.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row =>
        {
            int step = row / 2;
            if (row % 2 == 0)
            {
                leads[step] = Appraiser.LeadOf(plain, people, troops, Battles, edge, seed: 1, kits[step].Kit);
            }
            else
            {
                expected[step] = Appraiser.LeadOfBetter(content.Rules, troops, counted[step], Battles, edge, seed: 1);
            }
        });
        Console.WriteLine($"Better things for a whole army of all types, from {Battles} battles each. They should lead by as much as an army whose figures are all better by what the strength counts for them. Above {MostToCompare / 100}% a lead hardly grows any more.");
        Console.WriteLine($"{"everybody has",-15}{"leads by",10}{"counts for",12}{"which leads by",16}");
        for (int step = 0; step < leads.Length; step++)
        {
            Console.WriteLine($"{kits[step].Name,-15}{leads[step] / 100m,9:F1}%{counted[step] / 100m,11:F1}%{expected[step] / 100m,15:F1}%");
            if (Math.Abs(leads[step] - expected[step]) > Tolerance && Math.Min(leads[step], expected[step]) <= MostToCompare)
            {
                problems.Add($"Better things ({kits[step].Name}) count for {counted[step] / 100m:F1}% more strength. An army that much better leads by {expected[step] / 100m:F1}%, but they lead by {leads[step] / 100m:F1}%.");
            }
        }
    }

    /// <summary>
    /// How strong whole armies are whose weapons and armour are all consecrated, and how much stronger the game takes them for. The
    /// weapons work in every battle, and the armour only where somebody casts.
    /// </summary>
    /// <param name="troops">The conventional types as they are in the unit files.</param>
    /// <param name="edge">See <see cref="Appraiser.EdgeOfTenPercent"/>.</param>
    public static void PrintBlessing(GameContent content, IReadOnlyList<UnitDef> troops, int edge, List<string> problems)
    {
        const int Tolerance = 200;
        if (content.Rules.Equipment.Blessing is not { } blessing)
        {
            return;
        }

        GameContent plain = WithoutCustoms(content);
        FactionDef people = PeopleWith(content, Grip.BothHands);

        // Their own spells would hurt them less anyway, so both sides cast those of a faith that has nothing to do with theirs.
        string faith = content.Faiths.Keys.Order(StringComparer.Ordinal).First(other => content.AttitudeOf(people.Faith, other) == Attitude.Distant);
        UnitDef caster = content.Rules.StartingArmy.Select(squad => content.Units[squad.Unit]).First(unit => unit.Mana > 0);
        int best = content.Rules.Equipment.Best;
        int[][] leads = [new int[best], new int[best], new int[best]];
        Parallel.For(0, 3 * best, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row =>
        {
            int step = row / 3;
            Kit kit = new(0, Blessing: step + 1);
            leads[row % 3][step] = (row % 3) switch
            {
                0 => Appraiser.LeadOf(plain, people, troops, Battles, edge, seed: 1, kit),
                1 => Appraiser.LeadOf(plain, people, troops, Battles, edge, seed: 1, kit, caster, content.SpellsOf(faith)),
                _ => Appraiser.LeadOfBetter(content.Rules, troops, kit.Blessing * blessing.Worth, Battles, edge, seed: 1),
            };
        });
        Console.WriteLine($"Consecrated weapons and armour for a whole army of {people.Name}, against others who resist nothing, from {Battles} battles each. In the second column a {caster.Name} on both sides casts the spells of {content.Faiths[faith].Name}.");
        Console.WriteLine($"{"everybody has",-15}{"leads by",10}{"with spells",13}{"counts for",12}{"which leads by",16}");
        for (int step = 0; step < best; step++)
        {
            int counted = (step + 1) * blessing.Worth;
            Console.WriteLine($"{$"+{step + 1}",-15}{leads[0][step] / 100m,9:F1}%{leads[1][step] / 100m,12:F1}%{counted / 100m,11:F1}%{leads[2][step] / 100m,15:F1}%");
            if (Math.Min(Math.Abs(leads[0][step] - leads[2][step]), Math.Abs(leads[1][step] - leads[2][step])) > Tolerance)
            {
                problems.Add($"Weapons and armour consecrated +{step + 1} count for {counted / 100m:F1}% more strength. An army that much better leads by {leads[2][step] / 100m:F1}%, but they lead by {leads[0][step] / 100m:F1}%, or {leads[1][step] / 100m:F1}% where somebody casts.");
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
