using System.Collections.Frozen;
using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>Plays many whole campaigns without a human and sums up how the computer does in them.</summary>
/// <param name="words">Only rows with one of these words are played. Without any it is all of them.</param>
/// <param name="numbers">Other numbers for all computer players, like "patience=20,rivalOdds=8000", or null for the usual ones.</param>
/// <param name="part">Which part of the rows is played, from 1 on, and how many parts there are. A long report can run in several places at once.</param>
internal sealed partial class CampaignReport(IReadOnlyList<string> packs, int games, IReadOnlyList<string> words, string? numbers = null, (int Number, int Of)? part = null)
{
    private const int LastTurn = 60;

    /// <summary>Up to this turn whatever somebody finds counts as found early.</summary>
    private const int Early = 20;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>The names of all rows so far that this report has one part of.</summary>
    private readonly List<string> _rows = [];

    private readonly GameContent _content = numbers is null ? ContentLoader.Load(packs) : Changes.Apply(ContentLoader.Load(packs), numbers);

    /// <summary>Nobody waits in any lair for a player with it.</summary>
    private Handicap WithoutCaptives => Finding(_content with { Rules = _content.Rules with { Captives = [] } });

    /// <summary>No weapons and armour lie in any lair for a player with it.</summary>
    private Handicap WithoutSets => Finding(_content with { Rules = _content.Rules with { Equipment = _content.Rules.Equipment with { Sets = [] } } });

    /// <summary>No workshop makes anything for a player with it. Without them nobody has any use for the larger halls of the guilds either.</summary>
    private Handicap WithoutWorkshops => new(Content: _content with { Buildings = _content.Buildings.ToFrozenDictionary(building => building.Key, building => building.Value with { Crafts = null, Enchants = 0, Fame = 0 }) });

    /// <summary>
    /// Whoever has it builds an Enchanter as soon as there is a workshop, and has everything enchanted for which there is gold, whatever it is
    /// worth. Otherwise only those would have one to whom it is worth something, and that says nothing about its price.
    /// </summary>
    private Handicap AlwaysEnchanting => new(Content: _content with { Rules = _content.Rules with { Opponent = _content.Rules.Opponent with { EnchantingWorth = 100 * FixedMath.Whole } } });

    private static bool IsEnchanter(BuildingDef building) => building.Enchants > 0;

    /// <summary>What lies in lairs is settled at the end of a battle, so the player's battles go by this content as well.</summary>
    private static Handicap Finding(GameContent content) => new(Content: content, Battles: content);

    /// <summary>What is different for one of the players.</summary>
    /// <param name="IsIdle">The player only ends the turn.</param>
    /// <param name="HasPoorVillages">The player's villages pay nothing.</param>
    /// <param name="Income">What the player's places pay, in basis points.</param>
    /// <param name="RivalOdds">How strong the player wants to be against others, or null for the usual.</param>
    /// <param name="Builds">What the player is willing to build, or null for everything.</param>
    /// <param name="HasArtifacts">The player's lord carries all artifacts from the start.</param>
    /// <param name="Content">The player acts by this content, or by the usual one if it is null. Where nobody has a handicap, everybody does.</param>
    /// <param name="Opening">What stands in the player's capital from the start, or null for the same as in all others.</param>
    /// <param name="HasNoVillages">The villages as close to the player's start as to any other, or closer, are not on the map.</param>
    /// <param name="Learns">What the player's champions are willing to learn, or null for everything.</param>
    /// <param name="Specialization">The skill that is the first lord's own, or null for any.</param>
    /// <param name="World">The content of the whole game, or null for the usual one.</param>
    /// <param name="Home">The share of the home defence that the player's places have, or null for all of it.</param>
    /// <param name="Battles">The content of the battles in the player's own turns, or null for the usual one: they are the same for both, whatever one of them thinks about them.</param>
    /// <param name="Joins">Whom the player is willing to pay for, or null for everybody.</param>
    /// <param name="First">What the player builds before anything else, as soon as it is offered and there is gold for it, or null for nothing.</param>
    /// <param name="SharesLibraries">See <see cref="PrintLibraries"/>.</param>
    /// <param name="Against">What stands in the capital of the other player from the start, or null for the same as always. See <see cref="PrintSchools"/>.</param>
    /// <param name="Compensation">Squads worth about this much gold join the army of the other player before the first turn.</param>
    /// <param name="Takes">Which paths the player's champions are willing to take, or null for all.</param>
    /// <param name="Hero">One more champion of the player from the start, or null for none.</param>
    /// <param name="OtherHero">The same for the other player.</param>
    private sealed record Handicap(
        bool IsIdle = false, bool HasPoorVillages = false, int Income = FixedMath.Whole, int? RivalOdds = null, Predicate<BuildingDef>? Builds = null, bool HasArtifacts = false,
        GameContent? Content = null, IReadOnlyList<string>? Opening = null, bool HasNoVillages = false,
        Predicate<SkillDef>? Learns = null, string? Specialization = null, GameContent? World = null, int? Home = null, GameContent? Battles = null, Predicate<UnitDef>? Joins = null,
        Predicate<BuildingDef>? First = null, bool SharesLibraries = false, IReadOnlyList<string>? Against = null, int Compensation = 0,
        Predicate<PathDef>? Takes = null, HeroAtStart? Hero = null, HeroAtStart? OtherHero = null);

    /// <param name="FirstBattle">Turn of the first battle between two players, or 0.</param>
    /// <param name="Odds">Strength of the attacker on that turn, in percent of the defender's.</param>
    /// <param name="Winner">Number of the player, in the order in which they move. Null while nobody has won by the last turn.</param>
    /// <param name="Faction">Faction of the winner, if there is one.</param>
    /// <param name="Raids">Attacks of roaming creatures on a player.</param>
    /// <param name="Recruits">Squads that all players recruited.</param>
    /// <param name="End">The turn on which the game ended, or the last one that was played.</param>
    /// <param name="Hired">Squads of mercenaries that all players hired.</param>
    /// <param name="Deals">How often all players bought better trade.</param>
    /// <param name="Bought">Artifacts that all players bought.</param>
    /// <param name="Hungry">Turns on which one of the players had neither food nor gold for it.</param>
    /// <param name="Visits">How often travellers came to each player, in the order in which they move.</param>
    /// <param name="Called">Squads that each player called by magic.</param>
    /// <param name="Own">Recruits of each player who need a building that nobody has from the beginning.</param>
    /// <param name="Homeless">The first turn on which one of the players had no town, or 0.</param>
    /// <param name="Freed">Captives whom each player freed from lairs.</param>
    /// <param name="Strong">Lairs in which somebody can be held captive whose creatures the players have beaten.</param>
    /// <param name="Sets">Weapons and armour for a whole squad that each player has found.</param>
    /// <param name="EarlySets">How many of those up to turn <see cref="Early"/>.</param>
    /// <param name="Clashes">All battles between two players.</param>
    /// <param name="Defeats">See <see cref="WarRecord.Defeats"/>.</param>
    /// <param name="Gear">Better weapons and armour from workshops and temples, and who wears any.</param>
    /// <param name="Buildings">What the players have built, and when.</param>
    /// <param name="Healers">Whose champions have fallen, and what healers have done.</param>
    /// <param name="Chosen">The first building of the branch that each player has chosen for the whole game, or null for whoever buys in all of them.</param>
    /// <param name="FromChosen">Squads that each player has recruited from there.</param>
    /// <param name="Focus">All branches in which each player wants to buy, see <see cref="CampaignAi.FocusOf(CampaignView, int)"/>.</param>
    /// <param name="Begun">For each player, the turn on which the first building stood that brings followers as troops, for each branch in which they have built any.</param>
    /// <param name="Strengths">How strong each player is when turn <see cref="GearRecord.Late"/> begins, or null if the game is over by then.</param>
    private readonly record struct Result(
        int FirstBattle, int Odds, int? Winner, string? Faction, int Battles, int Raids, int Recruits, int End, int Hired, int Deals, int Bought, int Hungry, int[] Visits, int[] Called, int[] Own, int Homeless, int[] Freed, int Strong, int[] Sets, int[] EarlySets,
        IReadOnlyList<WarRecord.Clash> Clashes, WarRecord.Defeat[] Defeats, GearRecord Gear, BuildRecord Buildings, HealerRecord Healers, string?[] Chosen, int[] FromChosen, IReadOnlyList<string>?[] Focus, Dictionary<string, int>[] Begun, int[]? Strengths);

    public void Print()
    {
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} games on every world, up to turn {LastTurn}. One of the players may have a handicap. Who moves first changes with every game.");
        Console.WriteLine("Three numbers are the lowest tenth, the middle and the highest tenth of the games. \"Recruits\" and \"hired\" mercenaries are squads.");
        Console.WriteLine("\"Deals\" are better trade and \"bought\" artifacts, both from merchants. \"Hungry\" are turns that somebody began without enough food and gold. \"Visits\" of mercenaries and merchants are for each player, in the order in which they move.");
        Console.WriteLine("The \"chase\" are the turns from the first time that somebody has no town until the end. \"Strong\" are the lairs that all players together have cleared where somebody can be held captive, and \"freed\" the captives.");
        Console.WriteLine($"\"Sets\" are weapons and armour for a whole squad that one player has found, up to turn {Early} and in the whole game. \"Shops\" are the squads that workshops have equipped for one player, \"magic\" those for whom an Enchanter has worked, \"wares\" the sets that one player has bought from merchants, and \"better\" is the share of all squads that could wear something better and do on turn {GearRecord.Late}.");
        Console.WriteLine(
            $"{"world",-14}{"handicap",-25}{"players meet",12}{"on turn",13}{"attacker is",17}{"battles",9}{"raids",7}{"recruits",10}{"hired",7}{"strong",8}{"freed",7}{"sets",12}{"shops",8}{"magic",8}{"wares",7}{"better",8}{"deals",7}{"bought",8}{"hungry",8}{"visits",12}{"ends on turn",14}{"chase",12}   won by");
        foreach (MapFile map in MapFile.LoadAll(_content, packs))
        {
            PrintWorld(map.Name, [.. map.Starts.Select(start => start.Faction)], Mirrored(map));
        }

        IReadOnlyList<FactionDef> factions = _content.ReadyMadeFactions();
        PrintWorld("Random", factions, RandomWorld);
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    /// <summary>Lets peoples who differ only in their cultures, in their races or in what they carry play against each other in random worlds.</summary>
    public void PrintPeoples()
    {
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} games in random worlds for every row, up to turn {LastTurn}. The two players are the same people but for what the row says. No culture, no mix of races and no way to fight should win or lose most games.");
        Console.WriteLine("Nobody can meet their own people, so in the first row they are the ready-made factions, who take turns in what they carry.");
        PrintDuels("Shields against both hands", WorldWithShields, new Handicap());
        string[] cultures = [.. _content.Cultures.Keys.Order(StringComparer.Ordinal)];
        foreach ((string one, string other) in cultures.SelectMany((one, number) => cultures.Skip(number + 1).Select(other => (one, other))))
        {
            PrintDuels(
                $"{_content.Cultures[one].Name} against {_content.Cultures[other].Name}",
                WorldsFor(people => _content.AsPlayed(people with { Culture = one }), people => _content.AsPlayed(people with { Culture = other })),
                new Handicap());
        }

        // These take as long as all other rows together, so they have to be asked for.
        if (words.Contains("faith", StringComparer.OrdinalIgnoreCase))
        {
            FaithDef[] faiths = [.. _content.Faiths.Values.Where(faith => faith.Elements.Distinct().Count() == 1).OrderBy(faith => faith.Id, StringComparer.Ordinal)];
            foreach ((FaithDef one, FaithDef other) in faiths.Zip(faiths.Skip(1).Append(faiths[0])))
            {
                PrintDuels(
                    $"Faith: {one.Name} against {other.Name}",
                    WorldsFor(people => _content.AsPlayed(people with { Faith = one.Id }), people => _content.AsPlayed(people with { Faith = other.Id })),
                    new Handicap());
            }
        }

        RaceDef[] races = [.. _content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal)];
        RaceDef standard = races.Single(race => race.Traits is null);
        IReadOnlyList<string> families = _content.Families();
        RaceDef[] mix = [.. Enumerable.Range(0, FactionDef.RacePicks).Select(pick => _content.Races[families[pick % families.Count]])];
        foreach (string line in Branches.About(_content))
        {
            Console.WriteLine($"{line} Both players have a faith{(_content.HasRacesOfCultures() ? " and a culture" : string.Empty)} with as many of the races of a row as there can be. For one that is not there, whoever has its place plays.");
        }

        foreach ((RaceDef[] picks, RaceDef[] rivals) in ((RaceDef[], RaceDef[])[])
            [.. races.Where(race => race != standard).Select(race => (Thrice(race), Thrice(standard))), .. races.Select(race => (Thrice(race), mix))])
        {
            string[] all = [.. picks.Concat(rivals).Select(race => race.Id).Distinct()];
            PrintDuels($"{NamesOf(picks)} against {NamesOf(rivals)}", WorldsFor(people => With(people, picks), people => With(people, rivals)), new Handicap());

            FactionDef With(FactionDef people, RaceDef[] picked) => Offers.Under(_content, people, all) with { Races = [.. picked.Select(race => race.Id)] };
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        static RaceDef[] Thrice(RaceDef race) => [race, race, race];

        static string NamesOf(RaceDef[] picks) => string.Join(", ", picks.Select(race => race.Name));
    }

    /// <summary>Lets computer players who decide by other numbers play against the usual ones.</summary>
    /// <param name="changes">For every row of the report the numbers that differ, like "patience=20,rivalOdds=8000".</param>
    public void PrintOpponents(IReadOnlyList<string> changes)
    {
        Console.WriteLine($"{games} games for every row, in which one of two computer players decides by other numbers. They take turns in that.");
        foreach (string change in changes)
        {
            GameContent numbers = Changes.Apply(_content, change);
            if (numbers.Buildings.Count < _content.Buildings.Count)
            {
                throw new ContentException([$"Both sides play in the same world, so \"{change}\" can only go behind \"with:\". Whoever never builds something is a row of the report about handicaps."]);
            }

            Handicap other = new(Content: numbers);
            foreach (MapFile map in MapFile.LoadAll(_content, packs))
            {
                PrintDuels($"{change}, {map.Name}", Mirrored(map), other);
            }

            PrintDuels($"{change}, random", RandomWorld, other);
        }
    }

    /// <summary>The same map with another player first in every second game.</summary>
    private static Func<int, MapFile> Mirrored(MapFile map) => game => game % 2 == 0 ? map : map with { Starts = [.. map.Starts.Reverse()] };

    private MapFile RandomWorld(int game)
    {
        IReadOnlyList<FactionDef> factions = _content.ReadyMadeFactions();
        return MapGenerator.Generate(_content, new MapSettings(MapSettings.SizeFor(players: 2), game % 2 == 0 ? factions : [.. factions.Reverse()]), (ulong)game);
    }

    /// <summary>
    /// Random worlds for two peoples who are the same ready-made one but for these changes. They meet twice in every world and
    /// swap places, so that each of them has the better place once.
    /// </summary>
    private Func<int, MapFile> WorldsFor(Func<FactionDef, FactionDef> one, Func<FactionDef, FactionDef> other)
    {
        IReadOnlyList<FactionDef> factions = _content.ReadyMadeFactions();
        return game =>
        {
            bool areSwapped = game / 2 % 2 == 1;
            int world = areSwapped ? game - 2 : game;
            FactionDef people = factions[world % factions.Count];
            FactionDef[] both = [one(people), other(people)];
            return MapGenerator.Generate(_content, new MapSettings(MapSettings.SizeFor(players: 2), areSwapped ? [.. both.Reverse()] : both), (ulong)world);
        };
    }

    /// <summary>
    /// The first two ready-made factions, one with shields and one with both hands. They meet four times in every world, so that
    /// each of them has shields twice, once in every place.
    /// </summary>
    private MapFile WorldWithShields(int game)
    {
        FactionDef[] factions = [.. _content.ReadyMadeFactions().Take(2)];
        FactionDef[] both = game % 2 == 0 ? factions : [.. factions.Reverse()];
        both = [.. both.Select((faction, player) => faction with { Grip = player == game / 2 % 2 ? Grip.Shield : Grip.BothHands })];
        return MapGenerator.Generate(_content, new MapSettings(MapSettings.SizeFor(players: 2), both), (ulong)(game / 4));
    }

    /// <summary>What it is worth to have or to lack something, in games between two who are equal but for that.</summary>
    public void PrintHandicaps()
    {
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} random worlds for every row, in which something is different for one player. They take turns in that.");
        Console.WriteLine("Every row plays the same worlds, so all of them share the same luck. Where nothing is different, that is all there is.");
        PrintDuels("nothing different", RandomWorld, new Handicap());
        Console.WriteLine("The next rows show how much a level of difficulty changes. It should decide most games, but not all.");
        foreach (DifficultyDef level in _content.Rules.Difficulties.Where(level => !level.IsFair))
        {
            PrintDuels($"level {level.Name}", RandomWorld, new Handicap(Income: level.Income, RivalOdds: level.RivalOdds, Home: level.Home));
        }

        PrintDuels("all artifacts", RandomWorld, new Handicap(HasArtifacts: true));
        PrintLibraries();
        PrintDuels("frees no captives", RandomWorld, WithoutCaptives);
        PrintDuels("finds no sets", RandomWorld, WithoutSets);
        PrintDuels("has no workshops", RandomWorld, WithoutWorkshops);
        foreach (BuildingDef first in _content.Buildings.Values.Where(building => building is { WorksForSquads: true, After: null }).OrderBy(building => building.Id, StringComparer.Ordinal))
        {
            PrintDuels($"without {first.Name}", RandomWorld, new Handicap(Builds: building => !building.WorksForSquads || !_content.WayTo(building).Contains(first)));
        }

        PrintDuels("always wants an Enchanter", RandomWorld, AlwaysEnchanting);
        PrintSameGames("always wants an Enchanter", IsEnchanter, AlwaysEnchanting);
        PrintDuels("builds no healers", RandomWorld, new Handicap(Builds: building => building.Healing == 0));
        foreach (BuildingDef first in _content.Buildings.Values.Where(building => building.After is null && IsForNews(building)).OrderBy(building => building.Id, StringComparer.Ordinal))
        {
            PrintDuels($"without {first.Name}", RandomWorld, new Handicap(Builds: building => !_content.WayTo(building).Contains(first)));
            PrintSameGames($"without {first.Name}", building => _content.WayTo(building).Contains(first), new Handicap());
            PrintDuels($"builds {first.Name} first", RandomWorld, new Handicap(First: building => _content.WayTo(building).Contains(first)));
        }

        Console.WriteLine("Nothing new in a district: if they win about half of the games, it is worth its price, but nobody has to have it.");
        PrintDuels("no new building", RandomWorld, new Handicap(Builds: _ => false));
        foreach (DistrictDef district in _content.Districts.Values.OrderBy(district => district.Id, StringComparer.Ordinal))
        {
            PrintDuels($"not for {district.Name}", RandomWorld, new Handicap(Builds: building => building.District != district.Id));
        }

        Console.WriteLine("The capital begins with two buildings that belong together, after the hall of their guild if it has one, and its troops only ever come from there. "
            + "If such players win about half of the games, there is more than one good way to begin. A district of two guilds begins with all that it asks of both, "
            + "which is far more than the others get, so that row only says that its troops are enough to win with.");
        foreach (IGrouping<BuildingDef, BuildingDef> branch in _content.Buildings.Values.GroupBy(_content.BranchOf).OrderBy(branch => branch.Key.Id, StringComparer.Ordinal))
        {
            // Everything that has to stand before the first new troops of the branch stands from the beginning as well. A hall of another
            // guild, whose hero would join, is only among it where two guilds build together.
            if (branch.Where(building => building != branch.Key && BringsTroops(building)).Select(building => _content.NeededFor(building, []))
                .OrderBy(way => way.Count).ThenBy(way => way[^1].Price).ThenBy(way => way[^1].Id, StringComparer.Ordinal).FirstOrDefault() is { } opening)
            {
                PrintDuels($"only {branch.Key.Name}", RandomWorld, new Handicap(
                    Builds: building => !BringsTroops(building) || _content.BranchOf(building) == branch.Key, Opening: [.. opening.Select(building => building.Id)]));
            }
        }

        Console.WriteLine("One player only ever pays for heroes of one kind. An army needs more than that, so such players should not win more than half of the games.");
        foreach (UnitDef hero in _content.Units.Values.Where(unit => unit is { Role: UnitRole.Champion, District: not null }).OrderBy(unit => unit.Id, StringComparer.Ordinal))
        {
            PrintDuels($"pays for {hero.Name}", RandomWorld, new Handicap(Joins: unit => unit.Id == hero.Id));
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private bool BringsTroops(BuildingDef building) => _content.Units.Values.Any(unit => unit.Building == building.Id);

    /// <summary>Whether a building draws travellers or has spies.</summary>
    private static bool IsForNews(BuildingDef building) => building.Hosts is not null || building.Spies is not null;

    private bool IsWanted(string row)
    {
        if (words.Count > 0 && !words.Any(word => Array.TrueForAll(word.Split('+'), part => row.Contains(part, StringComparison.OrdinalIgnoreCase))))
        {
            return false;
        }

        // What belongs to one row has the same name, so it stays in the same part. The parts take turns, because long rows stand close together.
        if (!_rows.Contains(row))
        {
            _rows.Add(row);
        }

        return part is not { } mine || _rows.IndexOf(row) % mine.Of == mine.Number - 1;
    }

    private void PrintDuels(string name, Func<int, MapFile> worldOf, Handicap handicap)
    {
        if (!IsWanted(name))
        {
            return;
        }

        Result[] results = Play(worldOf, handicap, (_, game) => game / 2 % 2);
        int won = results.Where((result, game) => result.Winner == game / 2 % 2).Count();
        int open = results.Count(result => result.Winner is null);
        double ours = results.Index().Average(result => result.Item.Called[result.Index / 2 % 2]);
        double theirs = results.Index().Average(result => result.Item.Called[1 - (result.Index / 2 % 2)]);
        double ourOwn = results.Index().Average(result => result.Item.Own[result.Index / 2 % 2]);
        double theirOwn = results.Index().Average(result => result.Item.Own[1 - (result.Index / 2 % 2)]);
        double freed = results.Index().Average(result => result.Item.Freed[result.Index / 2 % 2]);
        double theyFreed = results.Index().Average(result => result.Item.Freed[1 - (result.Index / 2 % 2)]);
        double sets = results.Index().Average(result => result.Item.Sets[result.Index / 2 % 2]);
        double theirSets = results.Index().Average(result => result.Item.Sets[1 - (result.Index / 2 % 2)]);
        Console.WriteLine($"{name,-46}{won,4} won,{games - won - open,4} lost,{open,4} open, ends on turn {Spread(results.Select(result => result.End), "")}, chase of {Chase(results)} turns, creatures called {ours:F1} and {theirs:F1}, "
            + $"troops that nobody has at first {ourOwn:F1} and {theirOwn:F1}, captives freed {freed:F2} and {theyFreed:F2}, sets {sets:F2} and {theirSets:F2}, "
            + $"squads equipped by workshops {Forged(isOurs: true):F1} and {Forged(isOurs: false):F1}, enchanted {Enchanted(isOurs: true):F1} and {Enchanted(isOurs: false):F1}, sets bought {Bought(isOurs: true):F2} and {Bought(isOurs: false):F2}, with better weapons on turn {GearRecord.Late} {Worn(isOurs: true)} and {Worn(isOurs: false)}");

        // Who attacks alone, or loses most of a great army, plays badly, whoever wins in the end.
        double clashes = results.Average(result => result.Clashes.Count);
        double uneven = results.Average(result => result.Clashes.Count(clash => clash.Attacking == 1 || clash.Defending == 1));
        double alone = results.Average(result => result.Clashes.Count(clash => clash.IsAlone));
        (WarRecord.Defeat Defeat, bool IsOurs)[] defeats = [.. results.Index().SelectMany(result => result.Item.Defeats.Select(defeat => (defeat, defeat.Player == result.Index / 2 % 2)))];
        Console.WriteLine($"{"",-46}{clashes:F1} battles between them, {uneven:F1} with a side of one squad, {alone:F1} with an army of one squad, attacks of single squads {AttacksAlone(isOurs: true)} and {AttacksAlone(isOurs: false)}, "
            + $"came back after a great defeat {Returned(isOurs: true)} and {Returned(isOurs: false)}, strength on turn {GearRecord.Late} {Strength()}");

        string Strength()
        {
            (int[] Strengths, int Ours)[] late = [.. results.Index().Where(result => result.Item.Strengths is not null).Select(result => (result.Item.Strengths!, result.Index / 2 % 2))];
            return late.Length == 0 ? "of nobody" : $"{late.Average(game => game.Strengths[game.Ours]):F0} and {late.Average(game => game.Strengths[1 - game.Ours]):F0} in {late.Length} games";
        }

        double Forged(bool isOurs) => results.Index().Average(result => result.Item.Gear.Forged[isOurs ? result.Index / 2 % 2 : 1 - (result.Index / 2 % 2)]);

        double Enchanted(bool isOurs) => results.Index().Average(result => result.Item.Gear.Enchanted[isOurs ? result.Index / 2 % 2 : 1 - (result.Index / 2 % 2)]);

        double Bought(bool isOurs) => results.Index().Average(result => result.Item.Gear.Bought[isOurs ? result.Index / 2 % 2 : 1 - (result.Index / 2 % 2)]);

        string Worn(bool isOurs) => GearRecord.Share(results.Index().Select(result => result.Item.Gear.Worn[isOurs ? result.Index / 2 % 2 : 1 - (result.Index / 2 % 2)]));

        string AttacksAlone(bool isOurs)
        {
            WarRecord.Clash[] attacks = [.. results.Index().SelectMany(result => result.Item.Clashes.Where(clash => clash.Attacking == 1 && (clash.Attacker == result.Index / 2 % 2) == isOurs))];
            return $"{attacks.Length / (double)games:F1} (lost {attacks.Count(clash => clash.IsLost) / (double)games:F2})";
        }

        string Returned(bool isOurs) => $"{defeats.Count(defeat => defeat.IsOurs == isOurs && defeat.Defeat.HasReturned)} of {defeats.Count(defeat => defeat.IsOurs == isOurs)}";
    }

    /// <summary>
    /// Whoever can pay for a building late in the game is winning already. So this looks at the games in which the player with a handicap got
    /// one, and at the same games without any such building for them, where the same gold went into something else.
    /// </summary>
    private void PrintSameGames(string name, Predicate<BuildingDef> isMeant, Handicap handicap)
    {
        if (!IsWanted(name))
        {
            return;
        }

        string[] meant = [.. _content.Buildings.Values.Where(building => isMeant(building)).Select(building => building.Id)];
        Result[] with = Play(RandomWorld, handicap, (_, game) => game / 2 % 2);
        Result[] without = Play(RandomWorld, handicap with { Builds = building => !isMeant(building) }, (_, game) => game / 2 % 2);
        int[] built = [.. Enumerable.Range(0, games).Where(game => Array.Exists(meant, id => with[game].Gear.Stand[id][game / 2 % 2] > 0))];
        Console.WriteLine($"{"",-46}In {built.Length} of these games they got one, and {Outcome(with)} of those. In the same games with the gold for something else they {Outcome(without)}.");

        string Outcome(Result[] results) =>
            $"won {built.Count(game => results[game].Winner == game / 2 % 2)} and lost {built.Count(game => results[game].Winner is { } winner && winner != game / 2 % 2)}";
    }

    private void PrintWorld(string name, IReadOnlyList<FactionDef> factions, Func<int, MapFile> worldOf)
    {
        PrintGames("none", new Handicap(), null);
        PrintGames("nobody frees captives", WithoutCaptives, null);
        PrintGames("nobody finds sets", WithoutSets, null);
        PrintGames("nobody has workshops", WithoutWorkshops, null);
        PrintGames("twelve fight anywhere", new Handicap(World: Changes.Apply(_content, "slots=12")), null);
        foreach (FactionDef faction in factions)
        {
            PrintGames($"{faction.Name} is idle", new Handicap(IsIdle: true), faction);
            PrintGames($"{faction.Name} has poor villages", new Handicap(HasPoorVillages: true), faction);
            PrintGames($"{faction.Name} has no villages", new Handicap(HasNoVillages: true), faction);
        }

        void PrintGames(string title, Handicap handicap, FactionDef? handicapped)
        {
            if (!IsWanted(title))
            {
                return;
            }

            Result[] results = Play(worldOf, handicap, (map, _) => map.Starts.ToList().FindIndex(start => start.Faction == handicapped));
            Result[] met = [.. results.Where(result => result.FirstBattle > 0)];
            string winners = string.Join(", ", factions.Select(faction => $"{faction.Name} {results.Count(result => result.Faction == faction.Name)}"));
            Console.WriteLine(
                $"{name,-14}{title,-25}{$"{met.Length * 100 / games}%",12}{Spread(met.Select(result => result.FirstBattle), ""),13}"
                + $"{Spread(met.Select(result => result.Odds), "%"),17}{results.Average(result => result.Battles),9:F1}{results.Average(result => result.Raids),7:F1}{results.Average(result => result.Recruits),10:F1}"
                + $"{results.Average(result => result.Hired),7:F1}{results.Average(result => result.Strong),8:F2}{results.Average(result => result.Freed.Sum()),7:F2}{Sets(results),12}{results.Average(result => result.Gear.Forged.Average()),8:F1}{results.Average(result => result.Gear.Enchanted.Average()),8:F1}{results.Average(result => result.Gear.Bought.Average()),7:F2}{GearRecord.Share(results.SelectMany(result => result.Gear.Worn)),8}{results.Average(result => result.Deals),7:F1}{results.Average(result => result.Bought),8:F1}{results.Average(result => result.Hungry),8:F1}{Visits(results),12}"
                + $"{Spread(results.Select(result => result.End), ""),14}{Chase(results),12}   {winners}, open {results.Count(result => result.Winner is null)}, whoever moves first {results.Count(result => result.Winner == 0)}");
            if (handicap == new Handicap())
            {
                PrintBranches(results);
            }
        }
    }

    /// <param name="handicapped">Tells the number of the player with the handicap for the world of every game, or -1.</param>
    private Result[] Play(Func<int, MapFile> worldOf, Handicap handicap, Func<MapFile, int, int> handicapped)
    {
        Result[] results = new Result[games];
        Parallel.For(0, games, Threads, game =>
        {
            MapFile map = worldOf(game);
            results[game] = Play(map, (ulong)game, handicap, handicapped(map, game));
        });
        return results;
    }

    private Result Play(MapFile map, ulong seed, Handicap handicap, int handicapped)
    {
        if (handicap.HasNoVillages && handicapped >= 0)
        {
            map = WithoutVillagesNear(map, handicapped);
        }

        Campaign campaign = map.StartCampaign(handicap.World ?? _content, seed, humanStart: null);
        CampaignState state = campaign.State;
        if (handicapped >= 0)
        {
            state.Players[handicapped].Income = handicap.Income;
            state.Players[handicapped].RivalOdds = handicap.RivalOdds;
            state.Players[handicapped].Home = handicap.Home;
            foreach (Site site in state.Sites.Where(site => site.Owner == handicapped))
            {
                int all = campaign.HomeOf(site).Count;
                site.Home.RemoveRange(Math.Min(all, site.Home.Count), Math.Max(0, site.Home.Count - all));
            }

            if (handicap.HasArtifacts)
            {
                foreach (Traveller merchant in state.Travellers.Where(traveller => traveller.Artifact is not null))
                {
                    state.Artifacts.Add(new Artifact { Id = merchant.Artifact! });
                    merchant.Artifact = null;
                }

                state.Artifacts.ForEach(artifact => (artifact.Site, artifact.Bearer) = (null, state.Players[handicapped].Lord));
            }

            if (handicap.Specialization is { } own && campaign.ArmyOfLord(handicapped) is { } led)
            {
                led.Squads.Single(squad => squad.Id == state.Players[handicapped].Lord).Specialization = own;
            }

            if (handicap.Opening is { } opening)
            {
                List<string> capital = state.Sites.Single(site => site.Owner == handicapped).Buildings;
                capital.Clear();
                capital.AddRange(opening);
            }

            if (handicap.Against is not null || handicap.Compensation > 0)
            {
                Reinforce(campaign, 1 - handicapped, handicap.Against ?? [.. state.Sites.Single(site => site.Owner == 1 - handicapped).Buildings], handicap.Compensation);
            }

            foreach ((int player, HeroAtStart? hero) in ((int, HeroAtStart?)[])[(handicapped, handicap.Hero), (1 - handicapped, handicap.OtherHero)])
            {
                if (hero is not null)
                {
                    AddHero(campaign, player, hero);
                }
            }
        }

        // Both see to the same state, but they decide by different numbers.
        Campaign changed = handicap.Content is { } content ? new Campaign(content, campaign.Map, state) : campaign;
        campaign = handicapped < 0 ? changed : campaign;
        Campaign fought = handicapped >= 0 && handicap.Battles is { } battles ? new Campaign(battles, campaign.Map, state) : campaign;
        Result result = new() { Visits = new int[state.Players.Count], Called = new int[state.Players.Count], Own = new int[state.Players.Count], Freed = new int[state.Players.Count], Sets = new int[state.Players.Count], EarlySets = new int[state.Players.Count] };
        result = result with { Focus = [.. state.Players.Select((_, player) => CampaignAi.FocusOf(campaign.ViewOf(player), player))], FromChosen = new int[state.Players.Count] };
        result = result with { Chosen = [.. result.Focus.Select(focus => focus?[0])], Begun = [.. state.Players.Select(_ => new Dictionary<string, int>())] };
        WarRecord war = new(_content, state.Players.Count);
        GearRecord gear = new(_content, state.Players.Count);
        BuildRecord buildings = new(_content, campaign);
        HealerRecord healers = new(_content, state.Players.Count);
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            if (state.ActivePlayer == handicapped && handicap.IsIdle)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            if (state.ActivePlayer == handicapped && handicap.HasPoorVillages && state.Turn > 1)
            {
                Site[] villages = [.. state.Sites.Where(site => site.Owner == handicapped && campaign.PlaceOf(site).Kind == PlaceKind.Village)];
                Goods balance = campaign.YieldsOf(handicapped) - campaign.NeedsOf(handicapped);
                TradeRules rules = campaign.TradeRulesOf(handicapped);
                int traded = Trade.GoldFor(rules, balance) - Trade.GoldFor(rules, balance - Goods.Sum(villages.Select(campaign.YieldsOf)));
                campaign.GiveGold(handicapped, Math.Max(0, campaign.GoldOf(handicapped) - traded - villages.Sum(campaign.IncomeOf)));
            }

            int turn = state.Turn;
            int mover = state.ActivePlayer;
            int[] strengths = [.. state.Players.Select((_, owner) => StrengthOf(campaign, owner))];
            if (turn == GearRecord.Late && result.Strengths is null)
            {
                result = result with { Strengths = strengths };
            }

            List<CampaignEvent> events = [];
            if (mover == handicapped && handicap.First is { } isFirst && state.Pending is null)
            {
                foreach ((Site town, BuildingDef building) in state.Sites.Where(site => site.Owner == mover).SelectMany(site => campaign.OffersAt(site).Where(isFirst.Invoke), (site, building) => (site, building)).ToArray())
                {
                    if (building.Price <= campaign.GoldOf(mover) && !state.Sites.Exists(site => site.Owner == mover && site != town && site.Buildings.Exists(id => isFirst(_content.Buildings[id]))))
                    {
                        events.AddRange(campaign.Execute(new ConstructBuilding(town.Id, building.Id)).Events);
                    }
                }
            }

            while (state.Winner is null && state.ActivePlayer == mover)
            {
                war.Watch(campaign);
                if (handicap.SharesLibraries)
                {
                    ShareLibraries(state, handicapped);
                }

                events.AddRange(mover != handicapped ? CampaignAi.Step(campaign) : state.Pending is null ? CampaignAi.Step(changed, handicap.Builds, handicap.Learns, handicap.Joins, handicap.Takes) : CampaignAi.Step(fought));
            }

            result = result with
            {
                Recruits = result.Recruits + events.OfType<SquadRecruited>().Count(),
                Raids = result.Raids + events.OfType<BattleResolved>().Count(battle => battle.Attacker == Player.Nobody),
                Hired = result.Hired + events.OfType<MercenaryHired>().Count(),
                Deals = result.Deals + events.OfType<TradeImproved>().Count(),
                Bought = result.Bought + events.OfType<ArtifactBought>().Count(),
                Hungry = result.Hungry + events.OfType<HungerStruck>().Count(),
                Strong = result.Strong + events.OfType<BattleResolved>().Count(battle => battle is { Attacker: not Player.Nobody, Defender: Player.Nobody, Outcome: BattleOutcome.AttackerWins }
                    && campaign.SiteAt(battle.Target) is { } lair && campaign.PlaceOf(lair) is { Kind: PlaceKind.Lair } place && _content.Rules.Captives.Any(captives => captives.Tier == place.Tier)),
            };
            if (mover != Player.Nobody)
            {
                result.FromChosen[mover] += events.OfType<SquadRecruited>().Count(recruited => result.Chosen[mover] is { } chosen
                    && _content.Units[recruited.Unit].Building is { } from && _content.BranchOf(_content.Buildings[from]).Id == chosen);
                result.Called[mover] += events.OfType<SquadRecruited>().Count(recruited => !_content.Units[recruited.Unit].TakesFollower);
                result.Own[mover] += events.OfType<SquadRecruited>().Count(recruited => _content.Units[recruited.Unit] is { TakesFollower: true, Building: { } building }
                    && !_content.Places.Values.Any(start => start.Buildings?.Contains(building) == true));
            }

            gear.Watch(state, turn, mover, events);
            buildings.Watch(turn, mover, events);
            healers.Watch(state, events);
            foreach (BuildingFinished finished in events.OfType<BuildingFinished>().Where(finished => _content.Units.Values.Any(unit => unit.TakesFollower && unit.Building == finished.Building)))
            {
                result.Begun[finished.Player].TryAdd(_content.BranchOf(_content.Buildings[finished.Building]).Id, state.Turn);
            }

            foreach (CaptiveFreed captive in events.OfType<CaptiveFreed>())
            {
                result.Freed[captive.Player]++;
            }

            foreach (SetFound set in events.OfType<SetFound>())
            {
                result.Sets[set.Player]++;
                result.EarlySets[set.Player] += turn <= Early ? 1 : 0;
            }

            foreach (TravellerArrived arrival in events.OfType<TravellerArrived>())
            {
                result.Visits[arrival.Player]++;
            }

            if (result.Homeless == 0 && Enumerable.Range(0, state.Players.Count).Any(player => !state.Sites.Exists(site => site.Owner == player && campaign.PlaceOf(site).Kind == PlaceKind.Town)))
            {
                result = result with { Homeless = turn };
            }

            if (result.FirstBattle == 0
                && events.OfType<BattleResolved>().FirstOrDefault(battle => battle.Attacker != Player.Nobody && battle.Defender != Player.Nobody) is { } battle)
            {
                result = result with { FirstBattle = turn, Odds = strengths[battle.Attacker] * 100 / Math.Max(1, strengths[battle.Defender]) };
            }
        }

        string? faction = state.Winner is { } winner and not Player.Nobody ? state.Players[winner].Faction.Name : null;
        return result with { Winner = state.Winner, Faction = faction, Battles = state.BattleCount, End = state.Turn, Clashes = war.Clashes, Defeats = [.. war.Defeats()], Gear = gear, Buildings = buildings, Healers = healers };
    }

    /// <summary>
    /// The strength of the armies of a player. One without any army can only defend with those who defend their places, so then it
    /// is theirs.
    /// </summary>
    private static int StrengthOf(Campaign campaign, int owner)
    {
        int armies = campaign.State.Armies.Where(army => army.Owner == owner).Sum(army => campaign.StrengthOf(army.Squads));
        return armies > 0 ? armies : campaign.State.Sites.Where(site => site.Owner == owner).Sum(site => campaign.StrengthOf(site.Defenders()));
    }

    /// <summary>The same map without the villages that are as close to this start as to any other, or closer.</summary>
    private MapFile WithoutVillagesNear(MapFile map, int start)
    {
        Torus grid = map.BuildWorld(_content).Grid;
        GridPoint[] starts = [.. map.Starts.Select(other => new GridPoint(other.X, other.Y))];
        return map with { Sites = [.. map.Sites.Where(site => _content.Places[site.Place].Kind != PlaceKind.Village || !IsNear(new GridPoint(site.X, site.Y)))] };

        bool IsNear(GridPoint village) => grid.Distance(village, starts[start]) <= starts.Min(other => grid.Distance(village, other));
    }

    /// <summary>How often travellers came to each player on average, like "5.1/4.9" for two players.</summary>
    private static string Visits(Result[] results) =>
        string.Join('/', Enumerable.Range(0, results.Min(result => result.Visits.Length)).Select(player => $"{results.Average(result => result.Visits[player]):F1}"));

    /// <summary>How many sets one player has found early and in the whole game, like "1.2, 2.0".</summary>
    private static string Sets(Result[] results) => $"{results.Average(result => result.EarlySets.Average()):F2}, {results.Average(result => result.Sets.Average()):F2}";

    /// <summary>How many turns it took to beat somebody who had no town any more. Games that did not end count up to the last turn.</summary>
    private static string Chase(Result[] results) => Spread(results.Where(result => result.Homeless > 0).Select(result => result.End - result.Homeless), "");

    private static string Spread(IEnumerable<int> values, string unit)
    {
        int[] sorted = [.. values.Order()];
        return sorted.Length == 0 ? "-" : $"{sorted[sorted.Length / 10]}, {sorted[sorted.Length / 2]}, {sorted[sorted.Length * 9 / 10]}{unit}";
    }
}
