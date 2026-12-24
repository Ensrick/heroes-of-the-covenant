using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// Shows that every faith can be played in every culture: each of them once, in a short game that is saved and loaded halfway. The
/// tests ask it of a few, and <c>covenant match every</c> of all in any packs. It says nothing about balance.
/// </summary>
public static class EveryPeople
{
    /// <summary>After this turn the game is saved. From then on it goes on twice, once as it is and once as somebody loads it.</summary>
    public const int SavedAfter = 10;

    public const int LastTurn = 20;

    /// <summary>In so many worlds at most two peoples meet until a game of theirs shows everything that it should.</summary>
    private const int MostWorlds = 5;

    /// <summary>How far the numbers of these worlds are apart, so that nobody else plays there.</summary>
    private const ulong NextWorld = 1000;

    /// <summary>
    /// A computer recruits few squads in these turns, and four of ten times none of a certain race. So a race that fewer peoples than
    /// this have picked can go without a recruit by chance alone.
    /// </summary>
    private const int LeastPicks = 10;

    /// <param name="People">Who they are. Its text is a line that <see cref="Match.Read"/> takes.</param>
    /// <param name="Turns">How many turns they played.</param>
    /// <param name="HasWon">Null if both went on to the last turn.</param>
    /// <param name="Recruits">The squads that they recruited of each race that they picked, in that order.</param>
    /// <param name="Others">Everybody else whom they recruited: creatures, champions, and the people of captured towns.</param>
    /// <param name="Battles">Battles in which they fought, with anybody.</param>
    public sealed record Part(FactionWish People, int Turns, bool? HasWon, IReadOnlyList<(string Race, int Squads)> Recruits, int Others, int Battles);

    /// <param name="Problems">What went wrong, a line for each. Empty if all is well.</param>
    public sealed record Game(ulong World, IReadOnlyList<Part> Parts, IReadOnlyList<string> Problems)
    {
        /// <summary>Whether somebody won before the game was saved, so that it says nothing about how it goes on after that.</summary>
        public bool IsOverEarly => Parts.Any(part => part.HasWon is not null && part.Turns <= SavedAfter);

        /// <summary>Whether somebody recruited nobody at all. Bad luck is enough for that, so a single game like this proves nothing.</summary>
        public bool IsWithoutRecruits => Parts.Any(part => part.Recruits.Sum(race => race.Squads) + part.Others == 0);

        /// <summary>Whether both meet again in another world, because there is nothing wrong here, but something is missing.</summary>
        internal bool IsTooLittle => Problems.Count == 0 && (IsOverEarly || IsWithoutRecruits);
    }

    /// <summary>
    /// Everybody whom there can be, one people for each faith in each culture, in the order of the ids. They pick as many different
    /// races as they can. The one that has led the fewest so far leads, and those are preferred beside it who were picked the least.
    /// So everybody gets their turn, also a race that is only there under a single faith.
    /// </summary>
    public static IReadOnlyList<FactionWish> Of(GameContent content)
    {
        Grip[] grips = Enum.GetValues<Grip>();
        FaithDef[] faiths = [.. content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal)];
        Dictionary<string, int> led = [];
        Dictionary<string, int> picked = [];
        List<FactionWish> peoples = [];
        foreach ((CultureDef culture, FaithDef faith) in content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal).SelectMany(_ => faiths, (culture, faith) => (culture, faith)))
        {
            IReadOnlyList<string> there = content.RacesFor(faith, culture);
            string leading = there.MinBy(race => led.GetValueOrDefault(race))!;
            string[] order = [leading, .. there.Where(race => race != leading).OrderBy(race => picked.GetValueOrDefault(race))];
            string[] races = [.. Enumerable.Range(0, FactionDef.RacePicks).Select(pick => order[pick % order.Length])];
            led[leading] = led.GetValueOrDefault(leading) + 1;
            foreach (string race in races)
            {
                picked[race] = picked.GetValueOrDefault(race) + 1;
            }

            peoples.Add(new FactionWish(faith.Elements[0], faith.Elements[1], culture.Id, races, grips[peoples.Count % grips.Length]));
        }

        return peoples;
    }

    /// <summary>Each of them against the next one. If somebody is left over, they meet the first one, who plays twice then.</summary>
    public static IReadOnlyList<IReadOnlyList<FactionWish>> PairsOf(GameContent content)
    {
        IReadOnlyList<FactionWish> all = Of(content);
        return [.. all.Chunk(2).Select(pair => pair.Length == 2 ? pair : [pair[0], all[0]])];
    }

    /// <summary>
    /// The same pairs and the number of the world where each of them meets, but only those with somebody whose line has one of these
    /// words.
    /// </summary>
    /// <param name="words">Without any it is all of them.</param>
    /// <exception cref="ContentException">Nobody has one of the words. A report would say that nothing is wrong with them.</exception>
    public static IReadOnlyList<(IReadOnlyList<FactionWish> Peoples, ulong World)> PairsWith(GameContent content, IReadOnlyList<string> words)
    {
        (IReadOnlyList<FactionWish> Peoples, ulong World)[] all = [.. PairsOf(content).Select((peoples, number) => (peoples, (ulong)number))];
        string[] unknown = [.. words.Where(word => !Array.Exists(all, pair => Has(pair.Peoples, word)))];
        return unknown.Length == 0 ? [.. all.Where(pair => words.Count == 0 || words.Any(word => Has(pair.Peoples, word)))]
            : throw new ContentException([.. unknown.Select(word => $"There is no people with '{word}' in its line.")]);

        static bool Has(IReadOnlyList<FactionWish> peoples, string word) => peoples.Any(people => people.ToString().Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Lets two peoples play in a random world, and in another one if the game is over before it was saved, or if one of them recruited
    /// nobody. It never throws because of them: whatever goes wrong is one of the problems.
    /// </summary>
    /// <param name="later">The content with which the saved game goes on, or null for the same.</param>
    public static Game Play(GameContent content, IReadOnlyList<FactionWish> peoples, ulong world, GameContent? later = null)
    {
        Game game = PlayIn(content, peoples, world, later);
        for (int worlds = 1; worlds < MostWorlds && game.IsTooLittle; worlds++)
        {
            game = PlayIn(content, peoples, world + ((ulong)worlds * NextWorld), later);
        }

        return !game.IsTooLittle ? game
            : game with { Problems = [$"{TitleOf(game.World, peoples)}: in each of {MostWorlds} worlds somebody won before turn {SavedAfter + 1}, or somebody recruited nobody in {LastTurn} turns."] };
    }

    private static Game PlayIn(GameContent content, IReadOnlyList<FactionWish> peoples, ulong world, GameContent? later)
    {
        List<string> problems = [];
        List<CampaignEvent> events = [];
        Campaign? campaign = null;
        try
        {
            // A save needs a human player. The computer plays for them, too.
            IReadOnlyList<FactionDef> factions = Factions.ForGame(content, peoples, [], world);
            MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(factions.Count), factions), world);
            campaign = map.StartCampaign(content, world, humanStart: 0);
            problems.AddRange(CheckBeginning(campaign, peoples));
            GoOn(campaign, SavedAfter, events);
            Campaign loaded = SaveAndLoad(map, campaign, later ?? content);
            if (loaded.State.Hash() != campaign.State.Hash())
            {
                problems.Add("the saved game is another one as soon as somebody loads it.");
            }

            List<ulong> played = GoOn(campaign, LastTurn, events);
            List<ulong> again = GoOn(loaded, LastTurn, []);
            int same = played.Zip(again).TakeWhile(turn => turn.First == turn.Second).Count();
            if (same < played.Count || same < again.Count)
            {
                problems.Add($"the loaded game goes another way from turn {SavedAfter + same + 1} on.");
            }
        }
        catch (Exception error)
        {
            problems.Add($"it broke off on turn {campaign?.State.Turn ?? 0}: {error}");
        }

        return new Game(world, campaign is null ? [] : PartsOf(campaign, peoples, events), [.. problems.Select(problem => $"{TitleOf(world, peoples)}: {problem}")]);
    }

    private static string TitleOf(ulong world, IReadOnlyList<FactionWish> peoples) => $"World {world}, \"{string.Join("\" against \"", peoples)}\"";

    /// <summary>Races that many have picked, but of whom nobody has ever recruited a squad.</summary>
    public static IReadOnlyList<string> CheckRaces(IEnumerable<Game> games) =>
    [
        .. games.SelectMany(game => game.Parts).SelectMany(part => part.Recruits).GroupBy(race => race.Race, race => race.Squads).Where(race => race.Count() >= LeastPicks && race.Sum() == 0)
            .Select(race => $"Nobody ever recruited a squad of the race '{race.Key}', which {race.Count()} peoples have picked.").Order(StringComparer.Ordinal),
    ];

    /// <summary>
    /// The first army and the garrison are of the leading race, although creatures and captains can be there, too. And whoever begins
    /// can recruit somebody of every race that they have picked.
    /// </summary>
    private static IEnumerable<string> CheckBeginning(Campaign campaign, IReadOnlyList<FactionWish> peoples)
    {
        CampaignState state = campaign.State;
        for (int player = 0; player < peoples.Count; player++)
        {
            FactionDef faction = state.Players[player].Faction;
            if (!faction.Races.SequenceEqual(peoples[player].Races))
            {
                yield return $"\"{peoples[player]}\" play with {string.Join(", ", faction.Races)}.";
            }

            string[] strangers =
            [
                .. state.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads).Concat(state.Sites.Where(site => site.Owner == player).SelectMany(site => site.Defenders()))
                    .Select(squad => campaign.Content.Units[squad.Unit]).Where(unit => unit.Conventional && unit.Race != faction.LeadingRace).Select(unit => unit.Id).Distinct(),
            ];
            if (strangers.Length > 0)
            {
                yield return $"\"{peoples[player]}\" begin with {string.Join(", ", strangers)}, who are not of the leading race.";
            }

            HashSet<string?> ready = [.. state.Sites.Where(site => site.Owner == player).SelectMany(campaign.RecruitableTroops).Where(unit => unit.Conventional).Select(unit => unit.Race)];
            string[] missing = [.. faction.Races.Distinct().Where(race => !ready.Contains(race))];
            if (missing.Length > 0)
            {
                yield return $"\"{peoples[player]}\" begin where nobody of {string.Join(", ", missing)} can be recruited.";
            }
        }
    }

    /// <returns>The hash at the end of every turn that was played.</returns>
    private static List<ulong> GoOn(Campaign campaign, int last, List<CampaignEvent> events)
    {
        CampaignState state = campaign.State;
        List<ulong> hashes = [];
        while (state.Winner is null && state.Turn <= last)
        {
            int turn = state.Turn;
            while (state.Winner is null && state.Turn == turn)
            {
                events.AddRange(campaign.IsHumanAttacked ? campaign.Execute(new FightAutomatically()).Events : CampaignAi.Step(campaign));
            }

            hashes.Add(state.Hash());
        }

        return hashes;
    }

    private static Campaign SaveAndLoad(MapFile map, Campaign campaign, GameContent content)
    {
        string file = Path.GetTempFileName();
        try
        {
            SaveFile.Write(file, map, campaign.State);
            return SaveFile.Load(file, content).Campaign;
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static Part[] PartsOf(Campaign campaign, IReadOnlyList<FactionWish> peoples, List<CampaignEvent> events) =>
        [.. peoples.Select((people, player) => PartOf(campaign, people, player, events))];

    private static Part PartOf(Campaign campaign, FactionWish people, int player, List<CampaignEvent> events)
    {
        CampaignState state = campaign.State;
        UnitDef[] recruits = [.. events.OfType<SquadRecruited>().Where(recruited => recruited.Player == player).Select(recruited => campaign.Content.Units[recruited.Unit])];
        (string Race, int Squads)[] races = [.. people.Races.OfType<string>().Distinct().Select(race => (race, recruits.Count(unit => unit.Conventional && unit.Race == race)))];
        return new Part(
            people, Math.Min(state.Turn, LastTurn), state.Winner is { } winner ? winner == player : null, races, recruits.Length - races.Sum(race => race.Squads),
            events.OfType<BattleResolved>().Count(battle => battle.Attacker == player || battle.Defender == player));
    }
}
