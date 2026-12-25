using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// Two peoples of somebody's choice who play whole games against each other, both led by the computer. They meet twice in every
/// random world, with the same dice and with swapped places, so that each of them has the better place once.
/// </summary>
public sealed class Match
{
    /// <summary>A game without a winner by the end of this turn stays open.</summary>
    public const int LastTurn = 60;

    private static readonly Grip[] Grips = Enum.GetValues<Grip>();

    /// <summary>The last turns of short games, of middling ones and of long ones. A people can be good at one of them alone.</summary>
    private static readonly int[] Ends = [20, 40, LastTurn];

    private readonly GameContent _content;
    private readonly FactionWish[] _wishes;

    /// <param name="one">A people as <see cref="Read"/> wants it, like the other one.</param>
    /// <exception cref="ContentException">There is nobody like that, or both are the same people.</exception>
    public Match(GameContent content, string one, string other)
    {
        _content = content;
        _wishes = [Read(content, one), Read(content, other)];
        Peoples = Factions.ForGame(content, _wishes, content.ReadyMadeFactions(), seed: 0);
    }

    /// <summary>The two of them, with names that nobody can mistake for each other.</summary>
    public IReadOnlyList<FactionDef> Peoples { get; }

    /// <param name="IsWon">Whether the first of the two has won, or null if nobody has.</param>
    /// <param name="End">The turn on which somebody won, or the one after the last.</param>
    public sealed record Game(ulong World, bool IsSwapped, bool? IsWon, int End, Tally? Tally = null)
    {
        /// <summary>Whether the one who won is whoever moves first.</summary>
        public bool IsWonByFirst => IsWon == !IsSwapped;
    }

    /// <summary>How the games went that ended in some turns.</summary>
    /// <param name="From">The first of these turns.</param>
    /// <param name="Won">Games that the first of the two won.</param>
    /// <param name="Share">The share of those games, in percent of all in this row. Null if there are none.</param>
    /// <param name="Margin">By how much the share can be wrong, in percent, in 19 of 20 cases.</param>
    public sealed record Row(int From, int To, int Won, int Lost, double? Share, double? Margin);

    /// <summary>
    /// Reads who somebody is from a line like "base:life base:air base:celtic base:elf base:elf base:human Shield": two elements, a
    /// culture, the races with the leading one first, and how their infantry fights. The last word can be left out.
    /// </summary>
    /// <exception cref="ContentException">
    /// The line is not whole, or names somebody who is not there. In a game whoever has the place of a race would play instead. A
    /// report would then speak of the wrong people.
    /// </exception>
    public static FactionWish Read(GameContent content, string line)
    {
        const int Least = 3 + FactionDef.RacePicks;
        string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        FactionWish wish = FactionWish.Parse(string.Join(' ', words));
        List<string> problems = [];
        if (words.Length is < Least or > Least + 1 || !wish.IsComplete)
        {
            throw new ContentException([$"\"{line}\" is no whole people. It takes two elements, a culture and {FactionDef.RacePicks} races, and then {string.Join(" or ", Grips)} if you like, all of it in quotes."]);
        }

        if (words.Length > Least && wish.Grip is null && words[^1] != "-")
        {
            problems.Add($"\"{line}\": nobody can fight with '{words[^1]}', only with {string.Join(" or ", Grips)}.");
        }

        problems.AddRange(wish.Elements.Distinct().Where(element => !content.Elements.ContainsKey(element)).Select(element => $"\"{line}\": there is no element '{element}', only {Listed(content.Elements.Keys)}."));
        if (!content.Cultures.TryGetValue(wish.Culture!, out CultureDef? culture))
        {
            problems.Add($"\"{line}\": there is no culture '{wish.Culture}', only {Listed(content.Cultures.Keys)}.");
        }

        if (problems.Count == 0 && content.FaithOf(wish.Element!, wish.OtherElement!) is { } faith)
        {
            IReadOnlyList<string> there = content.RacesFor(faith, culture!);
            problems.AddRange(wish.Races.Distinct().Where(race => !there.Contains(race)).Select(race => $"\"{line}\": this faith and culture have no race '{race}', only {string.Join(", ", there)}."));
        }
        else if (problems.Count == 0)
        {
            problems.Add($"\"{line}\": no faith joins '{wish.Element}' and '{wish.OtherElement}'.");
        }

        return problems.Count == 0 ? wish : throw new ContentException(problems);

        static string Listed(IEnumerable<string> ids) => string.Join(", ", ids.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// A world as they meet there. Whoever does not say how their infantry fights has shields in every second world and both hands in
    /// all others. If neither of them says it, they always fight in the same way.
    /// </summary>
    /// <param name="isSwapped">Whether the second of the two begins where the first one does otherwise, and moves first.</param>
    public MapFile WorldOf(ulong world, bool isSwapped)
    {
        Grip usual = Grips[(int)(world % (ulong)Grips.Length)];
        FactionDef[] both = [.. Peoples.Zip(_wishes, (people, wish) => people with { Grip = wish.Grip ?? usual })];
        return MapGenerator.Generate(_content, new MapSettings(MapSettings.SizeFor(both.Length), isSwapped ? [.. both.Reverse()] : both), world);
    }

    public Game Play(ulong world, bool isSwapped)
    {
        Campaign campaign = WorldOf(world, isSwapped).StartCampaign(_content, world, humanStart: null);
        CampaignState state = campaign.State;
        Tally tally = new(state.Players.Count);
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            tally.Watch(campaign);
            tally.Count(state.Turn, CampaignAi.Step(campaign));
        }

        return new Game(world, isSwapped, state.Winner is { } winner and not Player.Nobody ? winner == (isSwapped ? 1 : 0) : null, state.Turn, tally);
    }

    /// <summary>All games that somebody won, by how long they lasted.</summary>
    public static IReadOnlyList<Row> Split(IReadOnlyList<Game> games) => [.. Ends.Select((end, number) => RowOf(games, number == 0 ? 1 : Ends[number - 1] + 1, end))];

    /// <summary>All of them together.</summary>
    public static Row Sum(IReadOnlyList<Game> games) => RowOf(games, 1, LastTurn);

    private static Row RowOf(IReadOnlyList<Game> games, int from, int to)
    {
        Game[] decided = [.. games.Where(game => game.IsWon is not null && game.End >= from && game.End <= to)];
        int won = decided.Count(game => game.IsWon == true);
        if (decided.Length == 0)
        {
            return new Row(from, to, 0, 0, null, null);
        }

        // Two games in the same world are alike, so they can say less than two in different ones. A few games that all end the same
        // way prove little either, so chance never counts for less than it does if two more of them had been won and two lost.
        double share = won / (double)decided.Length;
        double worlds = Math.Sqrt(decided.GroupBy(game => game.World).Sum(world => Math.Pow(world.Count(game => game.IsWon == true) - (share * world.Count()), 2))) / decided.Length;
        double careful = (won + 2.0) / (decided.Length + 4);
        double chance = Math.Sqrt(careful * (1 - careful) / (decided.Length + 4));
        return new Row(from, to, won, decided.Length - won, 100 * share, 200 * Math.Max(worlds, chance));
    }
}
