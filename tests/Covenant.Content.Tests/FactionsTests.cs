using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>Who takes part in a game when the player does not choose everyone.</summary>
public class FactionsTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void The_chosen_come_first_and_then_the_ready_made_ones()
    {
        FactionDef own = Create("base:fire", "base:life", "base:norse");
        FactionDef chaos = Content.Factions["base:chaos"];
        IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, [own, chaos], 5, seed: 1);
        Assert.Equal(5, factions.Count);
        Assert.True(own.IsSamePeopleAs(factions[0]));
        Assert.Equal([chaos, Content.Factions["base:order"]], factions.Skip(1).Take(2));
        Assert.Equal([own, chaos], Factions.ForGame(Content, [own, chaos], 2, seed: 1));
    }

    /// <summary>There are 36 faiths, so for a while everybody has one of their own.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(36)]
    [InlineData(150)]
    public void Nobody_can_be_mistaken_for_somebody_else(int count)
    {
        IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, [], count, seed: 7);
        Assert.Equal(count, factions.Count);
        Assert.All(factions, faction => Assert.Matches("^[0-9a-f]{6}$", faction.Color));
        Assert.All(factions, faction => Assert.All(faction.Races, race => Assert.Contains(race, Content.Cultures[faction.Culture].Races)));
        Assert.Equal(count, factions.Select(faction => faction.Name).Distinct().Count());
        Assert.Equal(Math.Min(count, Content.Faiths.Count), factions.Select(faction => faction.Faith).Distinct().Count());
        for (int number = 0; number < count; number++)
        {
            Assert.DoesNotContain(factions.Take(number), factions[number].IsSamePeopleAs);
        }

        if (count <= 8)
        {
            string[] colors = [Factions.ColorOfNobody, .. factions.Select(faction => faction.Color)];
            Assert.All(colors.Index(), color => Assert.All(colors.Take(color.Index), earlier => Assert.True(DistanceOf(earlier, color.Item) >= 90, $"{earlier} {color.Item}")));
        }
    }

    [Fact]
    public void A_seed_brings_the_same_rivals_again_and_another_one_others()
    {
        string[] rivals = [.. Enumerable.Range(0, 5).Select(seed => Names((ulong)seed))];
        Assert.Equal(rivals, Enumerable.Range(0, 5).Select(seed => Names((ulong)seed)));
        Assert.Equal(5, rivals.Distinct().Count());

        static string Names(ulong seed) => string.Join(", ", Factions.ForGame(Content, [], 6, seed).Select(faction => faction.Name));
    }

    [Fact]
    public void Two_peoples_of_one_faith_have_different_names_and_colours()
    {
        FactionDef order = Content.Factions["base:order"];
        FactionDef norse = Factions.Distinguish(Content, Create("base:order", "base:order", "base:norse"), [order]);
        Assert.Equal("Norse Order", norse.Name);
        Assert.True(DistanceOf(order.Color, norse.Color) >= 90);
        FactionDef elves = Factions.Distinguish(Content, Create("base:order", "base:order", "base:norse", "base:elf"), [order, norse]);
        Assert.Equal("Elven Order", elves.Name);
    }

    [Fact]
    public void There_are_only_as_many_factions_as_there_are_peoples()
    {
        GameContent small = Content with
        {
            Faiths = Content.Faiths.Where(faith => faith.Key is "base:order" or "base:chaos").ToFrozenDictionary(),
            Cultures = Content.Cultures.Where(culture => culture.Key == "base:norse").Select(culture => culture.Value with { Races = ["base:human"] }).ToFrozenDictionary(culture => culture.Id),
            Factions = Content.Factions.Take(0).ToFrozenDictionary(),
        };
        Assert.Equal(2, Factions.ForGame(small, [], 2, seed: 1).Count);
        Assert.Throws<ContentException>(() => Factions.ForGame(small, [], 3, seed: 1));
    }

    private static FactionDef Create(string element, string other, string culture, string race = "base:human") =>
        Factions.Create(Content, "own:faction", Content.FaithOf(element, other)!, Content.Cultures[culture], [race, race, race]);

    private static double DistanceOf(string one, string two) =>
        Math.Sqrt(Enumerable.Range(0, 3).Sum(part => Math.Pow(Convert.ToInt32(one.Substring(2 * part, 2), 16) - Convert.ToInt32(two.Substring(2 * part, 2), 16), 2)));
}
