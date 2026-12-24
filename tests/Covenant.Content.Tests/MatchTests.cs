using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>What the report <c>covenant match</c> counts: two peoples of one's choice against each other, and everybody once.</summary>
public sealed class MatchTests : IDisposable
{
    private const string Human = "base:human";
    private const string Elf = "base:elf";
    private const string Dwarf = "base:dwarf";
    private const string Celts = "base:life base:air base:celtic base:elf base:elf base:human";
    private const string North = "base:order base:earth base:norse base:human base:dwarf base:human";

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The land, its places and their guards are the same, and only who begins where is not.</summary>
    [Theory]
    [InlineData(0UL)]
    [InlineData(1UL)]
    [InlineData(1000UL)]
    public void Two_peoples_meet_twice_in_the_same_world_with_swapped_places(ulong world)
    {
        Match match = new(Base, Celts, North);
        MapFile one = match.WorldOf(world, isSwapped: false);
        MapFile other = match.WorldOf(world, isSwapped: true);
        Assert.Equal(one.Rows, other.Rows);
        Assert.Equal(one.Sites.Select(site => (site.Place, site.X, site.Y, site.Loot, string.Join(' ', site.Guards))), other.Sites.Select(site => (site.Place, site.X, site.Y, site.Loot, string.Join(' ', site.Guards))));
        Assert.Equal(one.Starts.Select(start => (start.X, start.Y)), other.Starts.Select(start => (start.X, start.Y)));
        Assert.Equal(one.Starts.Select(start => start.Faction).Reverse(), other.Starts.Select(start => start.Faction));

        FactionDef celts = one.Starts[0].Faction;
        Assert.Equal("base:celtic", celts.Culture);
        Assert.Equal([Elf, Elf, Human], celts.Races);
        Assert.True(Base.Faiths[celts.Faith].Joins("base:life", "base:air"));
        Assert.Equal([Human, Dwarf, Human], one.Starts[1].Faction.Races);
        Assert.Equal(match.Peoples.Select(people => people.Name), one.Starts.Select(start => start.Faction.Name));
    }

    /// <summary>Otherwise a report about two races would also be one about shields.</summary>
    [Fact]
    public void Whoever_does_not_say_how_they_fight_does_it_like_the_other_one()
    {
        Match open = new(Base, Celts, North);
        Match named = new(Base, $"{Celts} BothHands", North);
        HashSet<Grip> seen = [];
        for (ulong world = 0; world < 4; world++)
        {
            Grip[] both = [.. open.WorldOf(world, isSwapped: false).Starts.Select(start => start.Faction.Grip)];
            Assert.Equal(both[0], both[1]);
            Assert.Equal(both, open.WorldOf(world, isSwapped: true).Starts.Select(start => start.Faction.Grip));
            Assert.Equal([Grip.BothHands, both[1]], named.WorldOf(world, isSwapped: false).Starts.Select(start => start.Faction.Grip));
            seen.Add(both[0]);
        }

        Assert.Equal(Enum.GetValues<Grip>().Length, seen.Count);
    }

    /// <summary>
    /// Somebody who is far stronger never loses. They win from both places, and it counts for them whichever of the two they are. A
    /// game can stay open, because even they do not always find the last town in time.
    /// </summary>
    [Fact]
    public void A_victory_counts_for_whoever_has_won()
    {
        const string Strong = "base:life base:air base:celtic base:elf base:elf base:elf";
        const string Weak = "base:life base:air base:celtic base:dwarf base:dwarf base:dwarf";
        GameContent content = Base with
        {
            Units = Base.Units.Values.Select(unit => unit.Race switch
            {
                Elf => unit with { Health = 5 * unit.Health },
                Dwarf => unit with { Health = Math.Max(1, unit.Health / 5) },
                _ => unit,
            }).ToFrozenDictionary(unit => unit.Id),
        };
        Match match = new(content, Strong, Weak);
        List<Match.Game> games = [];
        for (ulong world = 0; world < 5 && games.Where(game => game.IsWon is not null).DistinctBy(game => game.IsSwapped).Count() < 2; world++)
        {
            games.AddRange([match.Play(world, isSwapped: false), match.Play(world, isSwapped: true)]);
        }

        Assert.DoesNotContain(games, game => game.IsWon == false);
        Match.Game first = games.First(game => game is { IsSwapped: false, IsWon: true });
        Match.Game second = games.First(game => game is { IsSwapped: true, IsWon: true });
        Assert.True(first.IsWonByFirst);
        Assert.False(second.IsWonByFirst);
        Assert.InRange(first.End, 2, Match.LastTurn);
        Assert.Equal(first, match.Play(first.World, isSwapped: false));

        // The same two the other way round, so that the strong one begins where they have just won.
        Match.Game other = new Match(content, Weak, Strong).Play(first.World, isSwapped: true);
        Assert.False(other.IsWon);
        Assert.True(other.IsWonByFirst);
    }

    [Fact]
    public void Games_are_split_by_the_turn_on_which_they_end()
    {
        Match.Game[] games =
        [
            new(0, false, true, 2), new(0, true, false, 20), new(1, false, true, 21), new(1, true, true, 40), new(2, false, false, 41), new(2, true, true, 60), new(3, false, null, 61), new(3, true, null, 61),
        ];
        Assert.Equal([(1, 20, 1, 1), (21, 40, 2, 0), (41, 60, 1, 1)], Match.Split(games).Select(row => (row.From, row.To, row.Won, row.Lost)));
        Match.Row all = Match.Sum(games);
        Assert.Equal((1, 60, 4, 2), (all.From, all.To, all.Won, all.Lost));
        Assert.Equal(100 * 4 / 6.0, all.Share!.Value, 6);

        // Two games that go the same way prove little.
        Match.Row middle = Match.Split(games)[1];
        Assert.Equal(100, middle.Share);
        Assert.InRange(middle.Margin!.Value, 30, 50);
        Match.Row none = Match.Sum([new(3, false, null, 61)]);
        Assert.Equal((0, 0, (double?)null, (double?)null), (none.Won, none.Lost, none.Share, none.Margin));
    }

    /// <summary>Four hundred games tell 50 from 55 of 100, and fewer worlds say less than as many games in more of them.</summary>
    [Fact]
    public void The_margin_grows_smaller_with_more_worlds()
    {
        Match.Game[] even = [.. Enumerable.Range(0, 400).Select(game => new Match.Game((ulong)(game / 2), game % 2 == 1, game % 2 == 0, 30))];
        Assert.InRange(Match.Sum(even).Margin!.Value, 4.9, 5.1);
        Assert.InRange(Match.Sum(even[..100]).Margin!.Value, 9, 11);

        // Each world is good for one of the two, whoever begins where. So there are only half as many coins.
        Match.Game[] alike = [.. Enumerable.Range(0, 400).Select(game => new Match.Game((ulong)(game / 2), game % 2 == 1, game / 2 % 2 == 0, 30))];
        Assert.InRange(Match.Sum(alike).Margin!.Value, 7, 7.2);
    }

    /// <summary>In a game whoever has their place would play instead, and a report about them would be about the wrong people.</summary>
    [Theory]
    [InlineData("base:earth base:earth marsh:delta marsh:stiltfolk base:elf base:human", null)]
    [InlineData("  base:earth  base:earth marsh:delta marsh:stiltfolk base:elf base:human   Shield ", null)]
    [InlineData("base:earth base:earth marsh:delta marsh:stiltfolk base:elf base:human -", null)]
    [InlineData("base:earth base:earth marsh:delta base:dwarf base:elf base:human", "this faith and culture have no race 'base:dwarf', only base:human, base:elf, marsh:stiltfolk.")]
    [InlineData("base:earth base:fire marsh:delta marsh:stiltfolk base:elf base:human", "no race 'marsh:stiltfolk', only base:human, base:elf, base:dwarf.")]
    [InlineData("base:earth base:earth marsh:delta marsh:mudfolk base:elf base:human", "no race 'marsh:mudfolk'")]
    [InlineData("base:earth base:mud marsh:delta base:elf base:elf base:human", "there is no element 'base:mud', only base:air, ")]
    [InlineData("base:earth base:earth marsh:lagoon base:elf base:elf base:human", "there is no culture 'marsh:lagoon', only base:celtic, ")]
    [InlineData("base:earth base:earth marsh:delta base:elf base:elf base:human shield", "nobody can fight with 'shield', only with Shield or BothHands.")]
    [InlineData("base:earth base:earth marsh:delta base:elf base:elf", "is no whole people")]
    [InlineData("base:earth base:earth marsh:delta base:elf - base:human", "is no whole people")]
    [InlineData("base:earth base:earth marsh:delta base:elf base:elf base:human Shield content/base", "is no whole people")]
    [InlineData("base:earth", "is no whole people")]
    [InlineData("", "is no whole people")]
    public void Only_a_whole_people_that_is_there_can_play(string line, string? problem)
    {
        GameContent content = Marsh();
        if (problem is null)
        {
            Assert.Equal(["marsh:stiltfolk", Elf, Human], new Match(content, line, North).Peoples[0].Races);
            return;
        }

        Assert.Contains(problem, Assert.Throws<ContentException>(() => new Match(content, line, North)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Nobody_plays_against_their_own_people()
    {
        Assert.Contains("Nobody can meet their own people", Assert.Throws<ContentException>(() => new Match(Base, Celts, $"{Celts} Shield")).Message, StringComparison.Ordinal);
        Assert.Contains("Nobody can meet their own people", Assert.Throws<ContentException>(() => new Match(Base, Celts, Celts.Replace("base:life base:air", "base:air base:life", StringComparison.Ordinal))).Message, StringComparison.Ordinal);
    }

    /// <summary>Whatever stands in the list of everybody can be copied into a match.</summary>
    [Fact]
    public void Everybody_is_there_once_and_every_race_leads()
    {
        foreach (GameContent content in (GameContent[])[Base, Marsh()])
        {
            IReadOnlyList<FactionWish> all = EveryPeople.Of(content);
            Assert.Equal(
                content.Cultures.Keys.Order(StringComparer.Ordinal).SelectMany(culture => content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal).Select(faith => (culture, faith.Id))),
                all.Select(people => (people.Culture!, content.FaithOf(people.Element!, people.OtherElement!)!.Id)));
            Assert.All(all, people =>
            {
                Assert.Equal(people.ToString(), Match.Read(content, people.ToString()).ToString());
                int there = content.RacesFor(content.FaithOf(people.Element!, people.OtherElement!)!, content.Cultures[people.Culture!]).Count;
                Assert.Equal(Math.Min(there, FactionDef.RacePicks), people.Races.Distinct().Count());
            });
            Assert.Equal(content.Races.Keys.Order(StringComparer.Ordinal), all.Select(people => people.Races[0]).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(all.Select(people => people.ToString()), EveryPeople.PairsOf(content).SelectMany(pair => pair).Take(all.Count).Select(people => people.ToString()));
        }

        // Where everybody has the same races, they lead equally often.
        int[] led = [.. EveryPeople.Of(Base).CountBy(people => people.Races[0]!).Select(race => race.Value)];
        Assert.InRange(led.Max() - led.Min(), 0, 1);

        // Nobody is left over, however many there are.
        GameContent odd = Base with { Faiths = Base.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal).Take(3).ToFrozenDictionary(faith => faith.Id), Cultures = Base.Cultures.Values.Where(culture => culture.Id == "base:norse").ToFrozenDictionary(culture => culture.Id) };
        FactionWish[] played = [.. EveryPeople.PairsOf(odd).SelectMany(pair => pair)];
        Assert.Equal(4, played.Length);
        Assert.Equal(played[0], played[3]);
        Assert.Equal(3, played.Distinct().Count());
    }

    /// <summary>Somebody whose people live in a single culture, with and without creatures in the first army.</summary>
    [Theory]
    [InlineData("marsh:stiltfolk")]
    [InlineData("base:chaos base:chaos")]
    public void A_game_of_everybody_is_saved_and_goes_on_as_it_would_have(string word)
    {
        GameContent content = Marsh();
        IReadOnlyList<FactionWish> pair = EveryPeople.PairsOf(content).First(pair => pair.Any(people => people.ToString().Contains(word, StringComparison.Ordinal)));
        EveryPeople.Game game = EveryPeople.Play(content, pair, world: 5);
        Assert.Empty(game.Problems);
        Assert.Equal(pair, game.Parts.Select(part => part.People));
        Assert.All(game.Parts, part =>
        {
            Assert.Equal(part.People.Races, part.Recruits.Select(recruits => recruits.Race));
            Assert.InRange(part.Turns, EveryPeople.SavedAfter, EveryPeople.LastTurn);
            Assert.True(part.Battles > 0);
        });
        Assert.Contains(game.Parts, part => part.Recruits.Any(race => race.Squads > 0));
    }

    /// <summary>Such a game was never loaded and played on, so the two meet again in another world.</summary>
    [Theory]
    [InlineData(EveryPeople.SavedAfter, true, true)]
    [InlineData(EveryPeople.SavedAfter + 1, true, false)]
    [InlineData(EveryPeople.LastTurn, null, false)]
    public void A_game_that_ends_before_it_is_saved_is_over_early(int turns, bool? hasWon, bool isEarly)
    {
        FactionWish people = EveryPeople.Of(Base)[0];
        Assert.Equal(isEarly, new EveryPeople.Game(0, [new(people, turns, hasWon, [], 0, 0), new(people, turns, !hasWon, [], 0, 0)], []).IsOverEarly);
    }

    /// <summary>One of them alone is enough to try another world, and one squad of anybody is enough not to.</summary>
    [Theory]
    [InlineData(1, 0, 0, 1, false)]
    [InlineData(3, 2, 0, 0, true)]
    [InlineData(0, 0, 0, 2, true)]
    public void A_game_in_which_somebody_recruited_nobody_proves_nothing(int ofOne, int othersOfOne, int ofOther, int othersOfOther, bool isWithout)
    {
        FactionWish people = EveryPeople.Of(Base)[0];
        Assert.Equal(isWithout, new EveryPeople.Game(0, [new(people, 20, null, [(Elf, 0), (Human, ofOne)], othersOfOne, 3), new(people, 20, null, [(Dwarf, ofOther)], othersOfOther, 3)], []).IsWithoutRecruits);
    }

    /// <summary>Whoever asks for some of them gets the same games as in the whole report. A word that nobody has would make a report about nothing.</summary>
    [Fact]
    public void Only_those_whom_somebody_asks_for_play()
    {
        GameContent content = Marsh();
        IReadOnlyList<(IReadOnlyList<FactionWish> Peoples, ulong World)> all = EveryPeople.PairsWith(content, []);
        Assert.Equal(EveryPeople.PairsOf(content).Select(pair => string.Join(' ', pair)), all.Select(pair => string.Join(' ', pair.Peoples)));
        Assert.Equal(Enumerable.Range(0, all.Count).Select(number => (ulong)number), all.Select(pair => pair.World));

        IReadOnlyList<(IReadOnlyList<FactionWish> Peoples, ulong World)> some = EveryPeople.PairsWith(content, ["marsh:Delta", "marsh:bellfolk"]);
        Assert.InRange(some.Count, 1, all.Count - 1);
        Assert.Equal(all.Where(pair => pair.Peoples.Any(people => people.Culture == "marsh:delta" || people.Races.Contains("marsh:bellfolk"))).Select(pair => pair.World), some.Select(pair => pair.World));
        Assert.All(some, pair => Assert.Equal(string.Join(' ', all[(int)pair.World].Peoples), string.Join(' ', pair.Peoples)));

        string message = Assert.Throws<ContentException>(() => EveryPeople.PairsWith(content, ["marsh:delta", "marsh:detla"])).Message;
        Assert.Contains("There is no people with 'marsh:detla' in its line.", message, StringComparison.Ordinal);
        Assert.DoesNotContain("marsh:delta", message, StringComparison.Ordinal);
    }

    /// <summary>A check that cannot fail would be none.</summary>
    [Fact]
    public void Whatever_goes_wrong_in_a_game_of_everybody_is_named()
    {
        IReadOnlyList<FactionWish> pair = EveryPeople.PairsOf(Base)[0];
        GameContent dear = Base with { Units = Base.Units.Values.Select(unit => unit with { Price = 1000 * unit.Price }).ToFrozenDictionary(unit => unit.Id) };

        // Whoever loads the game cannot pay for anybody, so it goes another way.
        Assert.Contains("the loaded game goes another way from turn 1", Assert.Single(EveryPeople.Play(Base, pair, 0, dear).Problems), StringComparison.Ordinal);

        // They try it in several worlds. The last of them stands in the line.
        EveryPeople.Game poor = EveryPeople.Play(dear, pair, 0);
        Assert.Equal($"World 4000, \"{pair[0]}\" against \"{pair[1]}\": in each of 5 worlds somebody won before turn 11, or somebody recruited nobody in 20 turns.", Assert.Single(poor.Problems));
        Assert.True(poor.IsWithoutRecruits);

        // A few games without a race can be bad luck.
        Assert.Empty(EveryPeople.CheckRaces(Enumerable.Repeat(poor, 4)));
        Assert.Equal(pair[0].Races.Order(StringComparer.Ordinal).Select(race => $"Nobody ever recruited a squad of the race '{race}', which 10 peoples have picked."), EveryPeople.CheckRaces(Enumerable.Repeat(poor, 5)));

        // The save names somebody whom the content does not have any more.
        GameContent gone = Base with { Cultures = Base.Cultures.Values.Where(culture => culture.Id != pair[0].Culture).ToFrozenDictionary(culture => culture.Id) };
        Assert.Contains("it broke off on turn 11: ", Assert.Single(EveryPeople.Play(Base, pair, 0, gone).Problems), StringComparison.Ordinal);

        // The Elves have lost all their troops to Humans, so whoever is led by them begins with those and never finds an Elf.
        IReadOnlyList<FactionWish> elves = EveryPeople.PairsOf(Base).First(pair => pair[0].Races[0] == Elf);
        GameContent mixed = Base with { Units = Base.Units.ToFrozenDictionary(unit => unit.Key, unit => unit.Key.StartsWith("base:elf-", StringComparison.Ordinal) ? Base.Units["base:light-infantry"] : unit.Value) };
        IReadOnlyList<string> problems = EveryPeople.Play(mixed, elves, 0).Problems;
        Assert.Contains(problems, problem => problem.EndsWith($"\"{elves[0]}\" begin with base:light-infantry, who are not of the leading race.", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.EndsWith($"\"{elves[0]}\" begin where nobody of {Elf} can be recruited.", StringComparison.Ordinal));
    }

    private GameContent Marsh() => MarshPack.Load(_folder, $"{MarshPack.Reedlings}, {MarshPack.Mudlings}, {MarshPack.Stilters}, {MarshPack.Bellfounders}", cultures: MarshPack.Cultures);
}
