using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>Who takes part in a game when the player does not choose everyone.</summary>
public class FactionsTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    private static readonly IReadOnlyList<FactionDef> ReadyMade = Content.ReadyMadeFactions();

    [Fact]
    public void The_ready_made_ones_come_first_when_nobody_has_chosen()
    {
        Assert.Equal(ReadyMade, Factions.ForGame(Content, 5, seed: 1).Take(2));
        Assert.Equal(ReadyMade.Take(1), Factions.ForGame(Content, 1, seed: 1));
    }

    /// <summary>Every faith with every culture. The first and the last race of each take turns.</summary>
    [Fact]
    public void Every_people_can_be_chosen_and_meet_every_other()
    {
        HashSet<(string, string)> seen = [];
        FactionWish rival = FactionWish.For(Content, ReadyMade[0]);
        foreach (FaithDef faith in Content.Faiths.Values)
        {
            foreach (CultureDef culture in Content.Cultures.Values)
            {
                FactionWish wish = new(faith.Elements[1], faith.Elements[0], culture.Id, [culture.Races[^1], culture.Races[0], culture.Races[^1]]);
                IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, [wish, rival], ReadyMade, seed: 1);
                Assert.True(wish.IsComplete && wish.IsPossible(Content) && wish.IsFulfilledBy(Content, factions[0]));
                Assert.Equal((faith.Id, culture.Id), (factions[0].Faith, factions[0].Culture));
                seen.Add((factions[0].Faith, factions[0].Culture));
                Assert.Equal(wish.Races, factions[0].Races);
                Assert.Equal(ReadyMade[0], factions[1]);
            }
        }

        Assert.Equal(Content.Faiths.Count * Content.Cultures.Count, seen.Count);
    }

    [Fact]
    public void Whatever_a_wish_leaves_open_is_random()
    {
        FactionWish dwarves = FactionWish.Any with { Races = ["base:dwarf", null, null] };
        FactionWish norseFire = FactionWish.Any with { OtherElement = "base:fire", Culture = "base:norse" };
        IReadOnlyList<FactionDef>[] games = [.. Enumerable.Range(0, 20).Select(seed => Factions.ForGame(Content, [dwarves, norseFire, FactionWish.Any], ReadyMade, (ulong)seed))];
        Assert.All(games, factions =>
        {
            Assert.Equal("base:dwarf", factions[0].LeadingRace);
            Assert.True(norseFire.IsFulfilledBy(Content, factions[1]) && Content.Faiths[factions[1].Faith].Elements.Contains("base:fire") && factions[1].Culture == "base:norse");
            Assert.Equal(3, factions.Select(faction => faction.Faith).Distinct().Count());
        });
        Assert.All(Enumerable.Range(0, 3), number => Assert.True(games.Select(factions => factions[number].Faith).Distinct().Count() > 4));
        Assert.Equal(Content.Cultures["base:norse"].Races.Order(), games.Select(factions => factions[1].LeadingRace).Distinct().Order());
    }

    /// <summary>Somebody with a fixed faith and many peoples to choose from still gets it for themselves.</summary>
    [Fact]
    public void Luck_takes_no_faith_that_somebody_else_has_wished_for()
    {
        FactionWish anyFaith = FactionWish.For(Content, Content.Factions["base:order"]) with { Element = null, OtherElement = null };
        FactionWish life = FactionWish.Any with { Element = "base:life", OtherElement = "base:life" };
        for (ulong seed = 0; seed < 200; seed++)
        {
            IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, [anyFaith, life], ReadyMade, seed);
            Assert.NotEqual(factions[0].Faith, factions[1].Faith);
        }
    }

    /// <summary>The second wish could take the only people that the first one can have, and so could any other order.</summary>
    [Fact]
    public void Nobody_meets_their_own_people()
    {
        FactionWish order = FactionWish.For(Content, Content.Factions["base:order"]);
        FactionWish anyCulture = order with { Culture = null };
        FactionWish[] others = [.. Enumerable.Repeat(anyCulture, Content.Cultures.Count - 1)];
        for (ulong seed = 0; seed < 10; seed++)
        {
            IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, [.. others, order], ReadyMade, seed);
            Assert.Equal(Content.Cultures.Count, factions.Select(faction => faction.Culture).Distinct().Count());
            Assert.Equal(Content.Factions["base:order"], factions[^1]);
        }

        Assert.Throws<ContentException>(() => Factions.ForGame(Content, [order, order], ReadyMade, seed: 1));
        Assert.Throws<ContentException>(() => Factions.ForGame(Content, [order, .. others, anyCulture], ReadyMade, seed: 1));
        Assert.False((order with { Culture = "base:nobody" }).IsPossible(Content));
        Assert.False((order with { Races = [null, "base:nobody", null] }).IsPossible(Content));
    }

    /// <summary>There are 36 faiths, so for a while everybody has one of their own.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(36)]
    [InlineData(150)]
    public void Nobody_can_be_mistaken_for_somebody_else(int count)
    {
        IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, count, seed: 7);
        Assert.Equal(count, factions.Count);
        Assert.All(factions, faction => Assert.Matches("^[0-9a-f]{6}$", faction.Color));
        Assert.All(factions, faction => Assert.All(faction.Races, race => Assert.Contains(race, Content.RacesFor(Content.Faiths[faction.Faith], Content.Cultures[faction.Culture]))));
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

    /// <summary>Whoever chooses a faith gets its colour, and not another one because that is taken by nobody's grey.</summary>
    [Fact]
    public void Every_faith_has_a_colour_of_its_own_and_says_what_it_is_about()
    {
        Assert.All(Content.Faiths.Values, faith => Assert.EndsWith(".", faith.Text, StringComparison.Ordinal));
        Assert.Equal(Content.Faiths.Count, Content.Faiths.Values.Select(faith => faith.Text).Distinct().Count());
        Assert.Equal(Content.Faiths.Count, Content.Faiths.Values.Select(faith => faith.Color).Distinct().Count());
        foreach (FaithDef faith in Content.Faiths.Values)
        {
            FactionDef faction = Factions.Distinguish(Content, Factions.Create(Content, "game:0", faith, Content.Cultures["base:norse"], ["base:human", "base:human", "base:human"]), []);
            Assert.Equal(faith.Color, faction.Color);
        }
    }

    /// <summary>They are as strong as ever, so this is only about what one sees.</summary>
    [Fact]
    public void The_captains_of_a_people_look_like_its_leading_race()
    {
        UnitDef captain = Content.Units["base:captain"];
        FactionDef dwarves = Create("base:order", "base:earth", "base:norse", "base:dwarf");
        FactionDef humans = Create("base:order", "base:earth", "base:norse", "base:human");
        Assert.Equal(captain.Look! with { Shield = Content.Cultures[humans.Culture].Shield!.Value }, Content.LookOf(captain, humans));
        Assert.Equal(captain.Look, Content.LookOf(captain, owner: null));
        LookDef dwarf = Content.LookOf(captain, dwarves);
        Assert.True(dwarf.Size < captain.Look!.Size && dwarf.Girth > captain.Look.Girth && dwarf.Mane, "a dwarf is smaller and broader, and has a beard");
        Assert.All(Content.CreaturesOf(dwarves), creature => Assert.Equal(creature.Look, Content.LookOf(creature, dwarves)));
    }

    [Fact]
    public void A_seed_brings_the_same_rivals_again_and_another_one_others()
    {
        string[] rivals = [.. Enumerable.Range(0, 5).Select(seed => Names((ulong)seed))];
        Assert.Equal(rivals, Enumerable.Range(0, 5).Select(seed => Names((ulong)seed)));
        Assert.Equal(5, rivals.Distinct().Count());

        static string Names(ulong seed) => string.Join(", ", Factions.ForGame(Content, 6, seed).Select(faction => faction.Name));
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
        Assert.Equal(2, Factions.ForGame(small, 2, seed: 1).Count);
        Assert.Throws<ContentException>(() => Factions.ForGame(small, 3, seed: 1));
    }

    private static FactionDef Create(string element, string other, string culture, string race = "base:human") =>
        Factions.Create(Content, "own:faction", Content.FaithOf(element, other)!, Content.Cultures[culture], [race, race, race]);

    private static double DistanceOf(string one, string two) =>
        Math.Sqrt(Enumerable.Range(0, 3).Sum(part => Math.Pow(Convert.ToInt32(one.Substring(2 * part, 2), 16) - Convert.ToInt32(two.Substring(2 * part, 2), 16), 2)));
}
