using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Text;
using Covenant.Cli;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

const string Usage = """
    covenant validate [packs]                    Check every content file and map.
    covenant words [packs]                       Name everybody whom one can meet or recruit and of whom the packs say nothing
                                                 of their own, only what fits anybody. It never fails for that.
    covenant balance [packs]                     Print what each unit and each spell is worth, and which unit beats
                                                 which. Fails when a spell or someone who can be recruited is far from
                                                 the price, when a conventional troop type beats all others or none, or
                                                 when one faith, culture or race, or a shield, is better than another.
    covenant prices [battles] <ids> [packs]      Print only the price of some units, what the rules reckon that they are worth and
                                                 what they are worth in battles, and mark everybody who is more than 10%
                                                 off. The ids can be beginnings, like base:elf- for all troops of a race.
                                                 With weapon=3, armour=3, bow=3 or arrows=3 it says instead how much more they
                                                 are worth with such things, and what that counts for.
    covenant elites [battles] [packs]            Report how elite squads do against ordinary ones for the same gold, among others and
                                                 alone, and squad for squad, and how whole armies of nobody else do. Fails when they are
                                                 too good for their gold.
    covenant offers [packs]                      List whom every faith and culture can recruit of each race: a line for each unit,
                                                 with its role, figures, health, armour, whether it shoots, its speed without
                                                 and with the customs, and its march. Tabs stand between the columns.
    covenant spells [battles] [ids]              Print only what spells are worth, from more battles. The ids are those of
                                                 spells, elements and faiths. Without any it is all of them. Numbers like
                                                 healing=2400,change.armour=20 are tried beside those that the spells have.
    covenant abilities [battles] [ids]           Print what the abilities of champions are worth in a battle, alone and all of
                                                 a champion together, and how often captains use them. The ids are those of
                                                 abilities and units. Numbers like durationMs=9000,sweep.share=8000 are
                                                 tried beside those that the abilities have.
    covenant mapgen <seed> [size]                Write a random map to standard output.
    covenant mapcheck [count] [players] [land]   Generate many maps, and report how it went and how
                                                 far the first two players are from each other.
    covenant play <map file> [seed] [turns]      Let computer players play a whole campaign.
    covenant campaigns [games] [packs]           Let them play many, and report how often they fight and who wins.
                                                 "only=none,villages" plays only the rows that have one of these words,
                                                 for more games in less time. With "with:patience=20,homeTurns=3"
                                                 everybody plays by these numbers. Both work for the next three, too.
                                                 "with:steps.weapon.change.blows=2000" is a number of the equipment.
    covenant handicaps [games] [packs]           The same for two players of whom one has another income, all artifacts,
                                                 or fewer buildings to choose from. It takes long, so "part=1/2" plays
                                                 every second row, and "part=2/2" the others. That works for the report
                                                 before it and the one behind it, too.
    covenant peoples [games] [packs]             The same for two players who differ only in their cultures, their races or
                                                 whether their infantry has shields. "only=faith" plays rows in which each
                                                 faith of a single element meets another one.
    covenant buildings [games] [packs]           Report what computer players build, when they first have new troops, spells
                                                 and more, how much gold they do not use, whether whoever is ahead
                                                 early wins, and how soon a building for raw goods pays back.
                                                 "only=random" plays only that world.
    covenant opponents <games> <change> ...      Let computer players who decide by other numbers play against the usual
                                                 ones. A change is like patience=20 or patience=20,rivalOdds=8000,
                                                 or base:town=10 for smaller towns that ten squads of their people defend.
                                                 Numbers behind "with:" are for both of them.
    covenant beginner [games] [changes] ...      Let somebody who plays by simple rules play against a computer player on every
                                                 level, or against ones like income=7000,rivalOdds=14000. With from=1000 it
                                                 is in other worlds, and with wild=62 they attack guards up to 62% as strong
                                                 as their army. With deeds=off nobody steals or damages anything, with
                                                 never=base:tavern the beginner never builds one, and with scrying=off they
                                                 never look at the land through magic. With until=90 the games go on
                                                 up to turn 90 instead of 60.
    covenant strength [games] [changes] ...      Report how well the strength of two armies tells who wins, as it is and with
                                                 changes like mana=9000.
    covenant wilderness [games] [change] ...     Report how many places of nobody are a match for the armies of players as
                                                 the turns go by. A change is like turnsPerLevel=5, see "wild" in the rules.
    covenant forecasts [games] [battles] ...     Report how often the captains are right who play a battle ahead so many
                                                 times, and how long that takes.
    covenant orders [battles] [squads] ...       Report how far simple ways to lead a battle by hand get against the
                                                 computer, for armies of so many squads.
    covenant crowds [battles]                    Report how far bodies move those who stand and fight, and how close
                                                 everybody stands to each other.
    covenant giants [battles] [parts] [packs]    Report how many squads a large creature is a match for ("squads"), what it does to
                                                 those who surround it ("crowd"), what it is worth ("worth"), how whole armies with it do
                                                 ("armies"), what captains get out of minding it ("captains"), how the first army
                                                 does against its lairs ("lairs"), what a breath would change ("breath", and
                                                 "damage=700,pauseMs=25000" or "price=330" tries other numbers), and how long a tick
                                                 with it takes ("time"). Without any part it is all of them.
    covenant skills [games] [part] ...           Report what the skills of champions are worth in battle and in whole games, and
                                                 how often computer players choose them. The parts are duels, levels, none,
                                                 only, never, own, pace and rush, and studies and schools for what they learn at
                                                 schools and what a school is worth. Without any it is all, which takes hours.
                                                 "only=never,academy" plays only the rows of studies and schools that have one
                                                 of these words, "only=random" those in random worlds, and "part=1/4"
                                                 every fourth one.
    covenant captains [battles] [parts] ...      Report how captains who choose their targets do against those who only go for whoever
                                                 is closest ("against", and "same" for the same army on both sides), what riders are
                                                 worth who ride in circles before them ("riders"), how often they change their
                                                 minds ("habits"), and how long that takes ("time"). Without any part it is all.
    covenant aims [battles] [parts] [plans]      Report what the captains miss: how much more often somebody wins who leaves a battle to
                                                 them and only sends archers without an enemy close by at the closest one
                                                 ("archers"), or only leads a rogue who hides ("rogues"). Without any part it is both. A
                                                 plan like shooters=9000,together=12000 is tried against the usual captains,
                                                 and with "all:" before it both sides have it in every row.
    covenant learning [games] [changes] ...      Report how fast armies learn: a champion alone, with 3, 6 and 12 squads who do nothing but
                                                 look for guards whom they can beat, whoever tries to learn faster than that
                                                 ("only=trick"), and everybody in whole games.
    covenant travellers [games] [changes] ...    Report how mercenaries and merchants spend their time, and how often players
                                                 hire somebody. "players=4" plays only such worlds, "only=computers" or
                                                 "only=beginner" only those rows, "never=base:tavern" is what a beginner does
                                                 not build, and a change is like stay=5,roamMost=6.
    covenant fields [battles] [squads] ...       Report how soon battles begin on the fields that armies of so many squads get,
                                                 and whether the field helps the attacker or one kind of army. "gap=16" lets them
                                                 start 16 tiles apart. "slots=4" looks at places instead where 4 squads of
                                                 each side fight at once: whether strength still tells who wins there, and which
                                                 order of an army is best.
    covenant deeds [games] [parts] ...           Report what champions steal and damage in whole games ("count"), how often a side wins
                                                 that alone does it ("deeds"), or that alone is healed by its mages ("tending"), and
                                                 what a champion brings whom somebody leads by hand only to steal ("led").
                                                 Without any part it is all of them. Changes are like watch=5,stolenTurns=3.
    covenant scale [turns] [players] ...         Report how long turns take in large worlds, and how large their saves are.
    covenant fights [battles] [packs]            Report what the places around a start cost the army that everybody begins
                                                 with, how much one battle differs from the next, and how good shooters
                                                 behind infantry are.
    covenant starts [battles] [games] [worlds] [packs]
                                                 Report what peoples that differ a lot find around their start on every map
                                                 and in random worlds, and how their first turns go.
    covenant home [worlds] [battles] [turns] ... Report who holds the places of random worlds, and how often captains take villages, towns
                                                 and capitals from those who defend them, on the first turn or on others.
    covenant fallen [games] [changes] ...        Report how often champions and whole squads go down in battle, how many of them are dead and
                                                 how many only injured, how long players do without a champion, who is
                                                 brought back, and which levels everybody reaches. A change is like
                                                 injuries=0 or injuries=200, in percent of the usual chance to live, or
                                                 championsMost=0 or squadsFirst=5000.
    covenant castles [games] [turns] ...         What becomes of the castles in random worlds when computers play: 40 games
                                                 up to turn 80 with 2 and with 4 players. More numbers are other numbers of players.
    covenant units [games] [turns] ...           What each kind of unit does for its gold in whole games between computers in random worlds: who
                                                 is recruited, whether winners have more of them than losers, and what they do and lose in
                                                 battle. 100 games up to turn 80 with 2 players. More numbers are other numbers of players.
                                                 "without=lion,ogre+giant" tells instead how often somebody wins who never pays for lions, and who
                                                 pays neither for ogres nor for giants. "culture=base:norse" lets everybody be of that culture,
                                                 with any faith and races. Every other word is the folder of a pack.
    covenant wars [games] [options] ...          Watch the games of "campaigns" turn by turn, and list those that nobody has won by
                                                 turn 60 and how strong the attacks on towns of rivals were. "folder=stories"
                                                 writes down in that folder what both sides of every open game had, wanted and
                                                 did, "tell=3,17" writes down those games instead, "only=random" plays only that
                                                 world, "only=careful", "only=bold" and "only=home" play beginners against a computer
                                                 on the normal level, "only=idle" somebody who only ends the turn, "from=1000" begins
                                                 with other worlds, and "with:rivalOdds=8000" lets computers decide by other numbers.
    covenant armies [squads] ...                 Report how long battles and forecasts take between armies of so many squads. With
                                                 "riders=0" also how long they take with captains who have that number, and with "IA"
                                                 between two armies of the next report for as much gold as so many usual squads cost.
    covenant armytable [battles] [parts]         Let armies that somebody would think of fight each against each for the same gold, and
                                                 report who beats whom, the worst meeting of each, and the mixture that nobody
                                                 can beat. "small", "large" and "crowded" are the sizes, "troops" and
                                                 "champions" are without and with a champion. Without any word it is all of them.
                                                 "answers" looks for the best answer to each of them among 495 armies, and
                                                 "search" for the mixture that none of those beats. Both take an hour.
                                                 "riders=4" tries captains to whom shooters count four times as much for riders who
                                                 fight hand to hand, "mounted=4" for all who ride and "all=4" for everybody, and
                                                 "around=4" those who send riders around the wings. With "free:" in front of it they
                                                 only do it if no enemy can catch those riders, and with "wall:" if besides that there
                                                 is a wall and enough others of the own side.
                                                 "base:archer.price=100" tries another number for a kind of troops.
                                                 "former=riders=0" also says what is different from captains with that number, if one
                                                 side has the captains of the game or both have, and "now=saddle=8" puts others in their
                                                 place. "against=I" does it only for meetings with these armies, and "against=CD:I" only
                                                 for those of the first ones with the others.
    covenant plans [battles] [options]           Report whether the captains or the numbers make an army of that table so good. One side
                                                 follows its captain, but simple rules lead its riders, around the wings for example.
                                                 "ours=EF" and "theirs=A" are letters of the table, the words for sizes and
                                                 champions are the same, and shooters=12000 tries another captain.
    covenant flanks [battles] [options]          Report when it pays to send the riders around the wings at the archers of the enemy, and
                                                 what a rule is worth that decides it at the start of a battle. Words for sizes and
                                                 "champions" as in the table, "wings" for ways around, "weights" for captains to whom
                                                 archers are worth more, and "together" for both. The riders of the game go around
                                                 already, so "captains=riders=0" measures it with captains who do not.
    covenant riders [battles] [options]          Report why riders who are led by captains do not reach the archers of the enemy. IA is
                                                 a pair of letters of the table.
    covenant leaders [battles] [options]         Report what changes in that table when both sides have a champion: their strength, their
                                                 abilities or their spells. AL is a pair of its letters.
    covenant lairs [worlds] [packs]              Print who guards places of nobody, how many squads can come together there, and
                                                 how often each unit stands close to a start of a random world. Fails when a
                                                 group is much stronger or weaker than the usual guards, when weak places become
                                                 too strong with time, when a lair or a group never turns up, or when a start
                                                 has no weak or no dangerous places.
    covenant match <games> "<people>" "<people>" [from=<world>] [packs]
                                                 Let two peoples of your choice play whole games, twice in every world with swapped
                                                 places, and report who wins how much of the short, the middling and the long ones, and
                                                 how sure that is. A people is a line in quotes: two elements, a culture, three races
                                                 with the leading one first, and Shield or BothHands, which you can leave out. Like
                                                 "base:life base:air base:celtic base:elf base:elf base:human Shield". With from=1000
                                                 they play in other worlds.
    covenant match every [only=<words>] [packs]  Let every faith in every culture play once, for 20 turns, and save and load each game on
                                                 the way. Fails when a game breaks off or goes another way after that, when a first army
                                                 is not of the leading race, or when somebody never recruits. "only=base:norse,base:elf"
                                                 plays only the games with somebody whose line has one of these words.

    covenant save <file> [pack] ...              Check that a saved game can be loaded, and let computer players go on with it
                                                 for a turn. The file stays as it is.

    "packs" are the folders of one or more content packs, in the order in which they are loaded. Without any, it is every
    pack in the folder "content", the open set first.
    """;

// Windows would write another letter, or a question mark, for whatever its old alphabet does not have.
Console.OutputEncoding = Encoding.UTF8;
try
{
    return args switch
    {
        ["validate", .. string[] packs] => Validate(OrAll(packs)),
        ["words", .. string[] packs] => ListMissingWords(OrAll(packs)),
        ["balance", .. string[] packs] => Balance(OrAll(packs)),
        ["prices", .. string[] rest] => PriceReport.Print(rest) is { } problem ? Fail(problem) : 0,
        ["elites", .. string[] rest] => CompareElites(rest),
        ["offers", .. string[] packs] => ListOffers(OrAll(packs)),
        ["spells", .. string[] rest] => Spells(rest),
        ["abilities", .. string[] rest] => Abilities(rest),
        ["mapgen", string seed, .. string[] rest] => Generate(ulong.Parse(seed), rest),
        ["mapcheck", .. string[] rest] => CheckMaps(rest),
        ["play", string map, .. string[] rest] => Play(map, rest),
        ["campaigns", .. string[] rest] => PlayMany(rest, report => report.Print()),
        ["handicaps", .. string[] rest] => PlayMany(rest, report => report.PrintHandicaps()),
        ["peoples", .. string[] rest] => PlayMany(rest, report => report.PrintPeoples()),
        ["buildings", .. string[] rest] => PlayMany(rest, report => report.PrintBuildings()),
        ["opponents", string games, .. string[] changes] when changes.Length > 0 => PlayOpponents(int.Parse(games), changes),
        ["beginner", .. string[] rest] => PlayBeginner(rest),
        ["strength", .. string[] rest] => CompareStrengths(rest),
        ["wilderness", .. string[] rest] => LookIntoTheWilderness(rest),
        ["forecasts", .. string[] rest] => Foresee(rest),
        ["orders", .. string[] rest] => LeadByHand(rest),
        ["skills", .. string[] rest] => PlayWithSkills(rest),
        ["captains", .. string[] rest] => TestCaptains(rest),
        ["aims", .. string[] rest] => TestAims(rest),
        ["travellers", .. string[] rest] => FollowTravellers(rest),
        ["deeds", .. string[] rest] => CountDeeds(rest),
        ["scale", .. string[] rest] => Scale(rest),
        ["learning", .. string[] rest] => Learn(rest),
        ["crowds", .. string[] rest] => Crowds(rest),
        ["save", string file, .. string[] packs] => GoOnWith(file, OrAll(packs)),
        ["fights", .. string[] rest] => Fights(rest),
        ["starts", .. string[] rest] => Starts(rest),
        ["home", .. string[] rest] => Home(rest),
        ["fallen", .. string[] rest] => CountTheFallen(rest),
        ["giants", .. string[] rest] => TestGiants(rest),
        ["armies", .. string[] rest] => TimeArmies(rest),
        ["armytable", .. string[] rest] => CompareArmies(rest),
        ["plans", .. string[] rest] => TryPlans(rest),
        ["flanks", .. string[] rest] => CompareFlanks(rest),
        ["leaders", .. string[] rest] => CompareLeaders(rest),
        ["riders", .. string[] rest] => WatchRiders(rest),
        ["lairs", .. string[] rest] => LookIntoLairs(rest),
        ["fields", .. string[] rest] => LookAtFields(rest),
        ["wars", .. string[] rest] => WatchWars(rest),
        ["castles", .. string[] rest] => Castles(rest),
        ["units", .. string[] rest] => WatchUnits(rest),
        ["match", "every", .. string[] rest] => PlayEverybody(rest),
        ["match", string games, string one, string other, .. string[] rest] => PlayMatch(int.Parse(games), one, other, rest),
        _ => Fail(Usage),
    };
}
catch (ContentException error)
{
    return Fail(error.Message);
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

static IReadOnlyList<string> OrAll(params string[] packs) => packs.Length > 0 ? packs : ContentLoader.PacksIn("content");

static int WatchWars(string[] options)
{
    const string From = "from=";
    const string Only = "only=";
    const string With = "with:";
    const string Games = "tell=";
    const string Folder = "folder=";
    IReadOnlyList<string> packs = OrAll();
    GameContent content = ContentLoader.Load(packs);
    foreach (string change in options.Where(option => option.StartsWith(With, StringComparison.Ordinal)))
    {
        content = Changes.Apply(content, change[With.Length..]);
    }

    new WarsReport(content, packs, options.Length > 0 ? int.Parse(options[0]) : 100).Print(
        Find(From) is { } from ? ulong.Parse(from) : 0, Find(Only), Find(Games) is { } told ? [.. told.Split(',').Select(ulong.Parse)] : null, Find(Folder));
    return 0;

    string? Find(string name) => options.FirstOrDefault(option => option.StartsWith(name, StringComparison.Ordinal))?[name.Length..];
}

static int Validate(IReadOnlyList<string> packs)
{
    GameContent content = ContentLoader.Load(packs, out IReadOnlyList<string> kept);
    int maps = MapFile.LoadAll(content, packs).Count;
    foreach (string line in kept)
    {
        Console.WriteLine(line);
    }

    Console.WriteLine($"OK: {content.ReadyMadeFactions().Count} ready-made factions, {content.Units.Count} units, {content.Terrains.Count} terrains, {maps} maps.");
    if (ThemeChecks.Missing(content).Count is > 0 and int missing)
    {
        Console.WriteLine($"Without words of their own: {missing}, see covenant words.");
    }

    return 0;
}

static int ListMissingWords(IReadOnlyList<string> packs)
{
    IReadOnlyList<string> missing = ThemeChecks.Missing(ContentLoader.Load(packs));
    foreach (string line in missing)
    {
        Console.WriteLine(line);
    }

    Console.WriteLine(missing.Count == 0 ? "OK: everybody has words of their own." : $"Without words of their own: {missing.Count}.");
    return 0;
}

static int CompareElites(string[] options)
{
    bool hasNumber = options.Length > 0 && int.TryParse(options[0], out _);
    IReadOnlyList<string> problems = new EliteReport(ContentLoader.Load(OrAll([.. options.Skip(hasNumber ? 1 : 0)]))).Print(hasNumber ? int.Parse(options[0]) : 400);
    return problems.Count == 0 ? 0 : Fail(string.Join(Environment.NewLine, problems));
}

static int ListOffers(IReadOnlyList<string> packs)
{
    foreach (string line in Offers.Lines(ContentLoader.Load(packs)))
    {
        Console.WriteLine(line);
    }

    return 0;
}

static int GoOnWith(string file, IReadOnlyList<string> packs)
{
    (_, Campaign campaign) = SaveFile.Load(file, ContentLoader.Load(packs));
    int turn = campaign.State.Turn;
    int player = campaign.State.ActivePlayer;
    Console.WriteLine($"Loaded: turn {turn}, player {player + 1} of {campaign.State.Players.Count}, {campaign.State.Armies.Count} armies, {campaign.State.Sites.Count} places.");
    while (campaign.State.Winner is null && (campaign.State.Turn == turn || campaign.State.ActivePlayer != player))
    {
        _ = campaign.IsHumanAttacked ? campaign.Execute(new FightAutomatically()).Events : CampaignAi.Step(campaign);
    }

    Console.WriteLine($"OK: it went on to turn {campaign.State.Turn}.");
    return 0;
}

static int Balance(IReadOnlyList<string> packs)
{
    const int MixedBattles = 400;
    const int PairBattles = 40;
    const int SpellBattles = 300;
    const int FaithBattles = 250;
    const int Tolerance = 10;
    GameContent content = ContentLoader.Load(packs);
    List<UnitDef> units = [.. content.Units.Values.Where(unit => unit.Role != UnitRole.Champion && (unit.Race is null || content.Races[unit.Race].Traits is null))
        .OrderByDescending(unit => unit.Conventional).ThenBy(unit => unit.Elite).ThenBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
    List<UnitDef> troops = [.. Troops.Ordinary(content)];
    Stopwatch watch = Stopwatch.StartNew();
    int edge = Appraiser.EdgeOfTenPercent(content.Rules, troops, MixedBattles, seed: 1);
    Console.WriteLine($"Worth: from {MixedBattles} battles between mixed armies of equal price. In those, 10% more army gives a margin of {edge / 100}%.");
    Console.WriteLine($"Pairs: average margin in percent of {PairBattles} battles at equal price, one unit on each side. Positive: the row wins.");
    Console.WriteLine($"{"unit",-26}{"value",7}{"price",7}{"worth",7} |" + string.Concat(units.Select(unit => $"{unit.Glyph,5}")));
    int[] worth = new int[units.Count];
    int[][] margins = new int[units.Count][];
    Parallel.For(0, units.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row =>
    {
        worth[row] = Appraiser.WorthOf(content.Rules, units[row], troops, MixedBattles, edge, seed: 1);
        margins[row] = [.. units.Select(other => Appraiser.MarginAtEqualPrice(content.Rules, units[row], other, PairBattles, seed: 1) / 100)];
    });

    List<string> problems = [];
    for (int row = 0; row < units.Count; row++)
    {
        UnitDef unit = units[row];
        Console.WriteLine($"{unit.Id,-26}{PointValue.Of(content.Rules, unit),7}{unit.Price,7}{worth[row],7} |{string.Concat(margins[row].Select(margin => $"{margin,5}"))}");
        if ((unit.Conventional || unit.Follows is not null) && Math.Abs(worth[row] - unit.Price) * 100 > unit.Price * Tolerance)
        {
            problems.Add($"{unit.Id} costs {unit.Price} but is worth {worth[row]}.");
        }

        // Whoever is dear can be good against all of the ordinary ones, as long as the gold for them would be as good in other squads.
        if (!troops.Contains(unit))
        {
            continue;
        }

        int[] against = [.. margins[row].Where((_, other) => other != row && troops.Contains(units[other]))];
        if (against.All(margin => margin > 0) || against.All(margin => margin < 0))
        {
            problems.Add($"{unit.Id} {(against[0] > 0 ? "beats" : "loses to")} every other troop type.");
        }
    }

    CompareLevels(content, troops);
    CompareRaces(content, troops, edge, problems);
    ComparePeoples(content, troops, edge, problems);
    KitReport.Print(content, troops, edge, problems);
    KitReport.PrintCraft(content, troops, edge, problems);
    KitReport.PrintEnchanting(content, troops, edge, problems);
    new SpellReport(content, troops, edge).Print(SpellBattles, FaithBattles, [], [], problems);
    Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    return problems.Count == 0 ? 0 : Fail(string.Join(Environment.NewLine, problems));
}

static int Spells(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    int battles = options.Length > 0 ? int.Parse(options[0]) : 800;
    string[] others = [.. options.Skip(1).Where(option => option.Contains('='))];
    string[] ids = [.. options.Skip(1).Except(others)];
    string[] unknown = [.. ids.Where(id => !content.Spells.ContainsKey(id) && !content.Elements.ContainsKey(id) && !content.Faiths.ContainsKey(id))];
    if (unknown.Length > 0)
    {
        return Fail($"No spell, element or faith is called {string.Join(" or ", unknown)}.");
    }

    List<UnitDef> troops = [.. Troops.Ordinary(content)];
    List<string> problems = [];
    new SpellReport(content, troops, Appraiser.EdgeOfTenPercent(content.Rules, troops, 400, seed: 1)).Print(battles, battles, ids, others, problems);
    return problems.Count == 0 ? 0 : Fail(string.Join(Environment.NewLine, problems));
}

static int Abilities(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    int battles = options.Length > 0 ? int.Parse(options[0]) : 400;
    string[] others = [.. options.Skip(1).Where(option => option.Contains('='))];
    string[] ids = [.. options.Skip(1).Except(others)];
    string[] unknown = [.. ids.Where(id => !content.Abilities.ContainsKey(id) && !content.Units.ContainsKey(id))];
    if (unknown.Length > 0)
    {
        return Fail($"No ability or unit is called {string.Join(" or ", unknown)}.");
    }

    List<UnitDef> troops = [.. Troops.Ordinary(content)];
    List<string> problems = [];
    new AbilityReport(content, troops, Appraiser.EdgeOfTenPercent(content.Rules, troops, 400, seed: 1)).Print(battles, ids, others, problems);
    return problems.Count == 0 ? 0 : Fail(string.Join(Environment.NewLine, problems));
}

/// <summary>How far levels reach. Champions fight the cheapest infantry, and everyone else basic squads of their own kind.</summary>
static void CompareLevels(GameContent content, IReadOnlyList<UnitDef> troops)
{
    const int Battles = 40;
    const int Most = 12;
    int[] levels = [1, 2, 5, 10, 20, 30];
    UnitDef infantry = troops.First(unit => unit.Role == UnitRole.Infantry);
    UnitDef[] units = [.. content.Units.Values.Where(unit => unit.Role == UnitRole.Champion).OrderBy(unit => unit.Id, StringComparer.Ordinal), .. troops];
    int[][] squads = new int[units.Length][];
    Parallel.For(0, units.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row => squads[row] = [.. levels.Select(level => Appraiser.SquadsMatchedBy(
        content.Rules, units[row], level, units[row].Role == UnitRole.Champion ? infantry : units[row], Most, Battles, seed: 1))]);
    Console.WriteLine($"Levels: how many squads of level 1 a single squad is as strong as, from {Battles} battles each. It looks no further than {Most}.");
    Console.WriteLine($"{"unit",-26}" + string.Concat(levels.Select(level => $"{$"level {level}",10}")));
    for (int row = 0; row < units.Length; row++)
    {
        Console.WriteLine($"{units[row].Id,-26}" + string.Concat(squads[row].Select(hundredths => $"{hundredths / 100m,10:F1}")));
    }
}

/// <summary>At the same price the version of every race has to be about as strong.</summary>
static void CompareRaces(GameContent content, IReadOnlyList<UnitDef> troops, int edge, List<string> problems)
{
    const int Battles = 400;
    const int Tolerance = 10;
    RaceDef[] races = [.. content.Races.Values.Where(race => race.Traits is not null).OrderBy(race => race.Id, StringComparer.Ordinal)];
    UnitDef[] types = [.. troops, .. Troops.Elite(content)];
    UnitDef[] versions = [.. types.SelectMany(type => races.Select(race => content.Units[race.VersionOf(type.Id)]))];
    int[] worth = new int[versions.Length];

    // With the id of the type they fight the same battles as the standard version did.
    Parallel.For(0, versions.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, version =>
        worth[version] = Appraiser.WorthOf(content.Rules, versions[version] with { Id = types[version / races.Length].Id }, troops, Battles, edge, seed: 1));
    Console.WriteLine($"Races: gold that their versions of the same troops are worth, from {Battles} battles.");
    foreach (string line in Branches.About(content))
    {
        Console.WriteLine(line);
    }

    Console.WriteLine($"{"unit",-26}{"price",7}" + string.Concat(races.Select(race => $"{race.Name,10}")));
    for (int row = 0; row < types.Length; row++)
    {
        Console.WriteLine($"{types[row].Id,-26}{types[row].Price,7}" + string.Concat(worth.Skip(row * races.Length).Take(races.Length).Select(gold => $"{gold,10}")));
    }

    // A form that differs only in its name fights the battles of the usual version, which are above. One for nobody needs no price.
    IEnumerable<UnitDef> all = types.SelectMany(type => races.SelectMany(race => race.FormsOf(type.Id).Where(form => form.Follows is { Count: > 0 }).Select(form => content.Units[race.VersionOf(type.Id, form.Form)])));
    UnitDef[] forms = [.. Branches.WithoutEquals([.. versions, .. all], out string[] about).Except(versions)];
    int[] worthOfForms = new int[forms.Length];
    Parallel.For(0, forms.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, form =>
        worthOfForms[form] = Appraiser.WorthOf(content.Rules, forms[form] with { Id = forms[form].Type! }, troops, Battles, edge, seed: 1));
    for (int form = 0; form < forms.Length; form++)
    {
        Console.WriteLine($"{forms[form].Id}: price {forms[form].Price}, worth {worthOfForms[form]}. Only some faiths and cultures have this form.");
    }

    Array.ForEach(about, Console.WriteLine);
    problems.AddRange(versions.Concat(forms).Zip(worth.Concat(worthOfForms)).Where(version => Math.Abs(version.Second - version.First.Price) * 100 > version.First.Price * Tolerance)
        .Select(version => $"{version.First.Id} costs {version.First.Price} but is worth {version.Second}."));
}

/// <summary>All cultures have to be worth about the same, and so do all races that somebody picks three times.</summary>
static void ComparePeoples(GameContent content, IReadOnlyList<UnitDef> troops, int edge, List<string> problems)
{
    const int Battles = 800;
    const int Tolerance = 200;

    // These are the numbers of the unit files, against which everybody is compared.
    FactionDef anyone = content.ReadyMadeFactions()[0] with { Grip = Grip.BothHands };
    RaceDef[] races = [.. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal)];
    string standard = races.Single(race => race.Traits is null).Id;

    // First the cultures without what the races change, and then the races without what the cultures change.
    GameContent cultures = content with { Races = races.Select(race => race with { Deeper = null }).ToFrozenDictionary(race => race.Id) };
    GameContent peoples = content with { Cultures = content.Cultures.Values.Select(culture => culture with { Customs = null }).ToFrozenDictionary(culture => culture.Id) };
    (string Title, GameContent Content, FactionDef People, string? Group)[] rows =
    [
        .. content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal)
            .Select(culture => (culture.Name, cultures, anyone with { Culture = culture.Id, Races = [standard, standard, standard] }, (string?)"cultures")),
        .. races.Select(race => People("three picks", race, race, race)),
        .. races.SelectMany(race => races.Where(other => other != race).Select(other => People(null, race, race, other))),
        People(null, [.. Enumerable.Range(0, FactionDef.RacePicks).Select(pick => content.Races[content.Families()[pick % content.Families().Count]])]),
    ];
    int[] leads = new int[rows.Length];
    Parallel.For(0, rows.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row =>
        leads[row] = Appraiser.LeadOf(rows[row].Content, rows[row].People, troops, Battles, edge, seed: 1));
    Console.WriteLine($"Peoples: how much better an army of theirs is than the same types of troops as they are in the unit files, from {Battles} battles.");
    for (int row = 0; row < rows.Length; row++)
    {
        Console.WriteLine($"{rows[row].Title,-26}{leads[row] / 100m,7:F1}%");
    }

    foreach (IGrouping<string, int> equals in Enumerable.Range(0, rows.Length).Where(row => rows[row].Group is not null).GroupBy(row => rows[row].Group!, row => leads[row]))
    {
        if (equals.Max() - equals.Min() > Tolerance)
        {
            problems.Add($"Not all {equals.Key} are worth the same: one gives {equals.Min() / 100m:F1}%, and another one {equals.Max() / 100m:F1}%.");
        }
    }

    (string, GameContent, FactionDef, string?) People(string? group, params RaceDef[] picks) =>
        (string.Join(", ", picks.Select(race => race.Name)), peoples, anyone with { Races = [.. picks.Select(race => race.Id)] }, group);
}

static int Generate(ulong seed, string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    Console.Write(MapGenerator.Generate(content, new MapSettings(options.Length > 0 ? int.Parse(options[0]) : MapSettings.SizeFor(players: 2), content.ReadyMadeFactions()), seed).ToJson());
    return 0;
}

static int Castles(string[] options)
{
    int[] numbers = [.. options.Select(int.Parse)];
    new CastleReport(ContentLoader.Load(OrAll()), numbers.ElementAtOrDefault(0) is > 0 and int games ? games : 40, numbers.ElementAtOrDefault(1) is > 0 and int turns ? turns : 80)
        .Print(numbers.Length > 2 ? numbers[2..] : [2, 4]);
    return 0;
}

static int WatchUnits(string[] options)
{
    const string Without = "without=";
    const string Culture = "culture=";
    int[] numbers = [.. options.TakeWhile(option => int.TryParse(option, out _)).Select(int.Parse)];
    string[] words = [.. options.Skip(numbers.Length)];
    GameContent content = ContentLoader.Load(OrAll([.. words.Where(word => !word.StartsWith(Without, StringComparison.Ordinal) && !word.StartsWith(Culture, StringComparison.Ordinal))]));
    string? culture = Array.Find(words, word => word.StartsWith(Culture, StringComparison.Ordinal))?[Culture.Length..];
    if (culture is not null && !content.Cultures.ContainsKey(culture))
    {
        return Fail($"There is no culture called {culture}.");
    }

    UnitReport report = new(content, numbers.ElementAtOrDefault(0) is > 0 and int games ? games : 100, numbers.ElementAtOrDefault(1) is > 0 and int turns ? turns : 80, culture);
    if (Array.Find(words, word => word.StartsWith(Without, StringComparison.Ordinal)) is { } without)
    {
        report.PrintWithout(without[Without.Length..].Split(','));
        return 0;
    }

    report.Print(numbers.Length > 2 ? numbers[2..] : [2]);
    return 0;
}

static int CheckMaps(string[] options)
{
    int count = options.Length > 0 ? int.Parse(options[0]) : 1000;
    GameContent content = ContentLoader.Load(OrAll());
    int players = options.Length > 1 ? int.Parse(options[1]) : 2;
    int size = MapSettings.SizeFor(players);
    LandscapeDef? landscape = options.Length > 2 ? content.Landscapes[options[2]] : null;
    int failed = 0;
    ConcurrentBag<MapFile> worlds = [];
    Stopwatch watch = Stopwatch.StartNew();
    Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
    {
        try
        {
            worlds.Add(MapGenerator.Generate(content, new MapSettings(size, Factions.ForGame(content, players, (ulong)seed), landscape), (ulong)seed));
        }
        catch (InvalidOperationException error)
        {
            Console.Error.WriteLine(error.Message);
            Interlocked.Increment(ref failed);
        }
    });
    Console.WriteLine($"{count - failed} of {count} seeds gave a valid map of {size} tiles for {players} players, in {watch.Elapsed.TotalSeconds:F1} s.");
    foreach (IGrouping<string, MapFile> group in worlds.GroupBy(world => world.Name.Split(": ")[^1]).OrderBy(group => group.Key, NameOrder.Instance))
    {
        // The length of a road says more than the distance on paper.
        int[] ways = [.. group.Select(world => Pathfinder.CostsFrom(world.BuildWorld(content), new GridPoint(world.Starts[0].X, world.Starts[0].Y))[(world.Starts[1].Y * size) + world.Starts[1].X]).Order()];
        Console.WriteLine($"{group.Key}: {ways.Length} worlds, from start 1 to start 2 {ways[ways.Length / 10]} / {ways[ways.Length / 2]} / {ways[ways.Length * 9 / 10]} movement points, "
            + $"{group.Average(world => world.Sites.Count(site => content.Places[site.Place].Kind == PlaceKind.Hamlet)) / players:F1} hamlets for each player, "
            + $"{group.Average(world => Castles(world, areAtPeace: true)) / players:F1} castles at peace, and {group.Average(world => Castles(world, areAtPeace: false)):F1} of marauders in all.");
    }

    return failed == 0 ? 0 : 1;

    int Castles(MapFile world, bool areAtPeace) => world.Sites.Count(site => content.Places[site.Place].Kind == PlaceKind.Castle && site.Guards.Count == 0 == areAtPeace);
}

static int Play(string file, string[] options)
{
    ulong seed = options.Length > 0 ? ulong.Parse(options[0]) : 1;
    int turns = options.Length > 1 ? int.Parse(options[1]) : 100;
    GameContent content = ContentLoader.Load(OrAll());
    Campaign campaign = MapFile.Load(file, content).StartCampaign(content, seed, humanStart: null);
    while (campaign.State.Winner is null && campaign.State.Turn <= turns)
    {
        int turn = campaign.State.Turn;
        foreach (CampaignEvent happened in CampaignAi.PlayTurn(campaign))
        {
            if (happened is BattleResolved or PlayerDefeated or CampaignEnded or ArmyDestroyed)
            {
                Console.WriteLine($"turn {turn}: {happened}");
            }
        }
    }

    Console.WriteLine($"Ended on turn {campaign.State.Turn}, winner {campaign.State.Winner?.ToString() ?? "none"}, state {campaign.State.Hash():x16}.");
    return 0;
}

static int PlayMany(string[] options, Action<CampaignReport> print)
{
    if (!TakeRows(ref options, out string[] words, out (int Number, int Of)? part))
    {
        return 1;
    }

    string? change = ForEverybody(ref options);
    print(new CampaignReport(OrAll([.. options.Skip(1)]), options.Length > 0 ? int.Parse(options[0]) : 100, words, change, part));
    return 0;
}

// Takes the options out that say which rows of a report are played: "only=" with words, and "part=1/2".
static bool TakeRows(ref string[] options, out string[] words, out (int Number, int Of)? part)
{
    const string Only = "only=";
    const string Part = "part=";
    words = [.. options.Where(option => option.StartsWith(Only, StringComparison.Ordinal)).SelectMany(option => option[Only.Length..].Split(','))];
    part = null;
    if (options.FirstOrDefault(option => option.StartsWith(Part, StringComparison.Ordinal))?[Part.Length..] is { } wanted)
    {
        if (wanted.Split('/') is not [string first, string last] || !int.TryParse(first, out int number) || !int.TryParse(last, out int of) || number < 1 || number > of)
        {
            Console.Error.WriteLine($"\"part={wanted}\" is no part of a report. The first of two is \"part=1/2\".");
            return false;
        }

        part = (number, of);
    }

    options = [.. options.Where(option => !option.StartsWith(Only, StringComparison.Ordinal) && !option.StartsWith(Part, StringComparison.Ordinal))];
    return true;
}

static int PlayOpponents(int games, string[] changes)
{
    string? change = ForEverybody(ref changes);
    new CampaignReport(OrAll(), games, [], change).PrintOpponents(changes);
    return 0;
}

// Other numbers for all players of a report, like "with:patience=20,rivalOdds=8000". Null for the usual ones.
static string? ForEverybody(ref string[] options)
{
    const string With = "with:";
    string? change = options.FirstOrDefault(option => option.StartsWith(With, StringComparison.Ordinal))?[With.Length..];
    options = [.. options.Where(option => !option.StartsWith(With, StringComparison.Ordinal))];
    return change;
}

static int PlayWithSkills(string[] options)
{
    if (!TakeRows(ref options, out string[] words, out (int Number, int Of)? part))
    {
        return 1;
    }

    string? change = ForEverybody(ref options);
    new CampaignReport(OrAll(), options.Length > 0 ? int.Parse(options[0]) : 100, words, change, part).PrintSkills([.. options.Skip(1)]);
    return 0;
}

static int LookIntoTheWilderness(string[] options)
{
    new WildernessReport(OrAll(), options.Length > 0 ? int.Parse(options[0]) : 100).Print([.. options.Skip(1)]);
    return 0;
}

static int PlayBeginner(string[] options)
{
    new BeginnerReport(ContentLoader.Load(OrAll()), options.Length > 0 ? int.Parse(options[0]) : 100).Print([.. options.Skip(1)]);
    return 0;
}

static int CompareStrengths(string[] options)
{
    new StrengthReport(ContentLoader.Load(OrAll())).Print(options.Length > 0 ? int.Parse(options[0]) : 40, [.. options.Skip(1)]);
    return 0;
}

static int Foresee(string[] options)
{
    IReadOnlyList<string> packs = OrAll();
    GameContent content = ContentLoader.Load(packs);
    new ForecastReport(content, MapFile.LoadAll(content, packs))
        .Print(options.Length > 0 ? int.Parse(options[0]) : 40, options.Length > 1 ? [.. options.Skip(1).Select(int.Parse)] : [Encounter.UsualForecast]);
    return 0;
}

static int LeadByHand(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    new OrdersReport(content, [.. Troops.Ordinary(content)])
        .Print(options.Length > 0 ? int.Parse(options[0]) : 200, options.Length > 1 ? [.. options.Skip(1).Select(int.Parse)] : [3, 5, 8]);
    return 0;
}

static int Crowds(string[] options)
{
    new CrowdReport(ContentLoader.Load(OrAll())).Print(options.Length > 0 ? int.Parse(options[0]) : 100);
    return 0;
}

static int TestGiants(string[] options)
{
    string[] packs = [.. options.Where(option => File.Exists(Path.Combine(option, "pack.json")))];
    string[] others = [.. options.Except(packs)];
    GameContent content = ContentLoader.Load(OrAll(packs));
    new GiantReport(content, [.. Troops.Ordinary(content)]).Print(others.Length > 0 ? int.Parse(others[0]) : 100, [.. others.Skip(1)]);
    return 0;
}

static int TestCaptains(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    new CaptainReport(content, [.. Troops.Ordinary(content)]).Print(options.Length > 0 ? int.Parse(options[0]) : 800, [.. options.Skip(1)]);
    return 0;
}

static int TestAims(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    new AimReport(content, [.. Troops.Ordinary(content)]).Print(options.Length > 0 ? int.Parse(options[0]) : 400, [.. options.Skip(1)]);
    return 0;
}

static int Learn(string[] options)
{
    new LearningReport(ContentLoader.Load(OrAll()), options.Length > 0 ? int.Parse(options[0]) : 100).Print([.. options.Skip(1)]);
    return 0;
}

static int CountTheFallen(string[] options)
{
    new FallenReport(ContentLoader.Load(OrAll()), options.Length > 0 ? int.Parse(options[0]) : 100).Print([.. options.Skip(1)]);
    return 0;
}

static int FollowTravellers(string[] options)
{
    new TravellerReport(ContentLoader.Load(OrAll()), options.Length > 0 ? int.Parse(options[0]) : 100).Print([.. options.Skip(1)]);
    return 0;
}

static int CountDeeds(string[] options)
{
    new DeedReport(ContentLoader.Load(OrAll()), options.Length > 0 ? int.Parse(options[0]) : 100).Print([.. options.Skip(1)]);
    return 0;
}

static int Scale(string[] options)
{
    new ScaleReport(ContentLoader.Load(OrAll()), options.Length > 0 ? int.Parse(options[0]) : 30)
        .Print(options.Length > 1 ? [.. options.Skip(1).Select(int.Parse)] : [2, 4, 8, 16, 32]);
    return 0;
}

static int Fights(string[] options)
{
    (int battles, IReadOnlyList<string> packs) = NumberAndPacks(options, usual: 200);
    GameContent content = ContentLoader.Load(packs);
    new FightReport(content, MapFile.LoadAll(content, packs)[0]).Print(battles);
    return 0;
}

static int Starts(string[] options)
{
    int[] numbers = [.. options.TakeWhile(option => int.TryParse(option, out _)).Select(int.Parse)];
    IReadOnlyList<string> packs = OrAll([.. options.Skip(numbers.Length)]);
    GameContent content = ContentLoader.Load(packs);
    new StartReport(content, MapFile.LoadAll(content, packs)).Print(numbers.ElementAtOrDefault(0) is > 0 and int battles ? battles : 40, numbers.ElementAtOrDefault(1) is > 0 and int games ? games : 40, numbers.ElementAtOrDefault(2) is > 0 and int worlds ? worlds : 10);
    return 0;
}

static int LookIntoLairs(string[] options)
{
    (int worlds, IReadOnlyList<string> packs) = NumberAndPacks(options, usual: 30);
    return new LairReport(ContentLoader.Load(packs), worlds).Print() ? 0 : 1;
}

static int PlayMatch(int games, string one, string other, string[] options)
{
    const string From = "from=";
    ulong first = options.FirstOrDefault(option => option.StartsWith(From, StringComparison.Ordinal)) is { } from ? ulong.Parse(from[From.Length..]) : 0;
    MatchReport.Print(ContentLoader.Load(OrAll([.. options.Where(option => !option.StartsWith(From, StringComparison.Ordinal))])).WithEveryCulture(), games, one, other, first);
    return 0;
}

static int PlayEverybody(string[] options)
{
    const string Only = "only=";
    string[] words = [.. options.Where(option => option.StartsWith(Only, StringComparison.Ordinal)).SelectMany(option => option[Only.Length..].Split(','))];
    IReadOnlyList<string> problems = MatchReport.PrintEverybody(ContentLoader.Load(OrAll([.. options.Where(option => !option.StartsWith(Only, StringComparison.Ordinal))])).WithEveryCulture(), words);
    return problems.Count == 0 ? 0 : Fail(string.Join(Environment.NewLine, problems));
}

/// <summary>Both can be missing, so whoever names packs does not have to know a good number.</summary>
static (int Number, IReadOnlyList<string> Packs) NumberAndPacks(string[] options, int usual) =>
    options is [string first, .. string[] rest] && int.TryParse(first, out int number) ? (Math.Max(1, number), OrAll(rest)) : (usual, OrAll(options));

static int Home(string[] options)
{
    int[] numbers = [.. options.Select(int.Parse)];
    new HomeReport(ContentLoader.Load(OrAll())).Print(numbers.ElementAtOrDefault(0) is > 0 and int worlds ? worlds : 40, numbers.ElementAtOrDefault(1) is > 0 and int battles ? battles : 5, numbers.Length > 2 ? numbers[2..] : [1]);
    return 0;
}

static int TimeArmies(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    int[] sizes = [.. options.Where(option => int.TryParse(option, out _)).Select(int.Parse)];
    new ArmyReport(content, [.. Troops.Ordinary(content)]).Print(sizes.Length > 0 ? sizes : [12, 30, 60, 100], [.. options.Where(option => !int.TryParse(option, out _))]);
    return 0;
}

static int CompareArmies(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    new ArmyTableReport(content, Troops.WithNumbers(Troops.Ordinary(content), options)).Print(options.Length > 0 ? int.Parse(options[0]) : 400, [.. options.Skip(1)]);
    return 0;
}

static int TryPlans(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    new PlanReport(content, [.. Troops.Ordinary(content)]).Print(options.Length > 0 ? int.Parse(options[0]) : 400, [.. options.Skip(1)]);
    return 0;
}

static int CompareFlanks(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    new FlankReport(content, [.. Troops.Ordinary(content)]).Print(options.Length > 0 ? int.Parse(options[0]) : 400, [.. options.Skip(1)]);
    return 0;
}

static int CompareLeaders(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    new LeaderReport(content, [.. Troops.Ordinary(content)]).Print(options.Length > 0 ? int.Parse(options[0]) : 1000, [.. options.Skip(1)]);
    return 0;
}

static int WatchRiders(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    new RiderReport(content, [.. Troops.Ordinary(content)]).Print(options.Length > 0 ? int.Parse(options[0]) : 200, [.. options.Skip(1)]);
    return 0;
}

static int LookAtFields(string[] options)
{
    GameContent content = ContentLoader.Load(OrAll());
    int[] slots = [.. options.Where(option => option.StartsWith("slots=", StringComparison.Ordinal)).Select(option => int.Parse(option["slots=".Length..]))];
    if (slots.Length > 0)
    {
        Array.ForEach(slots, number => new SlotReport(content, [.. Troops.Ordinary(content)], number).Print(int.TryParse(options[0], out int pairs) ? pairs : 400));
        return 0;
    }

    string[] gaps = [.. options.Where(option => option.StartsWith("gap=", StringComparison.Ordinal))];
    int[] numbers = [.. options.Except(gaps).Select(int.Parse)];
    new FieldReport(content, [.. Troops.Ordinary(content)], gaps.Length > 0 ? int.Parse(gaps[0]["gap=".Length..]) * BattlePoint.Tile : Formation.UsualGap)
        .Print(numbers.Length > 0 ? numbers[0] : 400, numbers.Length > 1 ? numbers[1..] : [1, 2, 3, 5, 8, 12, 20, 40]);
    return 0;
}
