using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content;

/// <summary>
/// What has to be true of those who hold places that belong to nobody, whatever creatures and lairs a pack brings. The tests ask it
/// of the open set, and <c>covenant lairs</c> of any packs. Each check names what is wrong, a line for each. See "Who guards a
/// place" in docs/procedures/make-a-pack.md.
/// </summary>
public static class LairChecks
{
    /// <summary>What another group may be worth, in percent of the usual one.</summary>
    public const int LeastWorth = 70;
    public const int MostWorth = 130;

    /// <summary>Until the end of this turn, the army that everybody begins with is a match for whatever is weak.</summary>
    public const int LastTurn = 40;

    /// <summary>Whatever lies within so many turns of marching counts as close.</summary>
    public const int Turns = 3;

    /// <summary>So many places that cost nearly nothing lie close to every start. Villages are none of them, because many defend them.</summary>
    private const int WeakPlaces = 3;

    /// <summary>In so many random worlds every lair has been chosen at least twice.</summary>
    private const int EnoughWorlds = 30;

    /// <param name="Name">The world and the number of the player there.</param>
    /// <param name="Near">The places of nobody close by that somebody defends, and what those are worth in percent of the army that begins there.</param>
    public sealed record Start(string Name, IReadOnlyList<(Site Site, int Share)> Near);

    /// <summary>All groups who can hold a place, the usual one first.</summary>
    public static IEnumerable<IReadOnlyList<SquadSpec>> GroupsOf(PlaceDef place) => (place.OtherGuards ?? []).Prepend(place.Guards);

    /// <summary>How many squads can come to live there as time goes by: the largest of its groups, and in a lair all who can join them.</summary>
    public static int MostIn(GameContent content, PlaceDef place) =>
        Math.Max(GroupsOf(place).Max(group => group.Count), place.Kind == PlaceKind.Lair ? content.Rules.Wild.RoomIn(place) : 0);

    /// <param name="later">So many levels more than on the first turn.</param>
    public static int WorthOf(GameContent content, IEnumerable<SquadSpec> group, int later = 0) =>
        group.Sum(squad => Combat.WorthOf(content.Rules, content.Units[squad.Unit], Math.Min(squad.Level + later, Combat.MaximumLevel)));

    /// <summary>
    /// What those who usually hold a place are worth after turn <see cref="LastTurn"/> if nobody beats them, with all who have joined
    /// them by then. Chance decides who joins, so it counts them as they are on average.
    /// </summary>
    /// <param name="place">One where somebody lives on the first turn.</param>
    public static int WorthInTheEnd(GameContent content, PlaceDef place)
    {
        int later = LastTurn / content.Rules.Wild.TurnsPerLevel;
        int others = place.Kind == PlaceKind.Lair ? Math.Clamp(content.Rules.Wild.RoomIn(place) - place.Guards.Count, 0, later) : 0;
        int level = place.Guards.Min(squad => squad.Level);
        double each = GroupsOf(place).Average(group => group.Average(squad => WorthOf(content, [new SquadSpec(squad.Unit, level)], later)));
        return WorthOf(content, place.Guards, later) + (int)Math.Round(others * each);
    }

    /// <summary>Always the same random worlds, every second one with four players instead of two.</summary>
    public static IReadOnlyList<MapFile> Worlds(GameContent content, int count) => [.. Enumerable.Range(0, count).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(seed =>
    {
        int players = 2 + (2 * (seed % 2));
        return MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players), Factions.ForGame(content, players, (ulong)seed)), (ulong)seed);
    })];

    /// <summary>The loot of a place is the same whoever holds it, so no group may be a trap or a gift.</summary>
    public static IReadOnlyList<string> OfGroups(GameContent content) =>
    [
        .. from place in Ordered(content)
           let usual = WorthOf(content, place.Guards)
           from other in place.OtherGuards ?? []
           let share = usual > 0 ? WorthOf(content, other) * 100 / usual : 0
           where share is < LeastWorth or > MostWorth
           select $"{place.Id}: {NameOf(other)} are worth {share}% of the usual guards, outside of {LeastWorth} to {MostWorth}%.",
    ];

    /// <summary>
    /// Somebody who is slow needs places that the army they began with can still take: those of the first tier, which are worth no more
    /// than two thirds of it. The guards of the temple never become stronger than all of it. Nobody joins the guards of that tier.
    /// Villages and towns are for those who grow.
    /// </summary>
    public static IReadOnlyList<string> OfGrowth(GameContent content)
    {
        int ours = WorthOf(content, content.Rules.StartingArmy);
        int later = LastTurn / content.Rules.Wild.TurnsPerLevel;
        return
        [
            .. from place in Ordered(content)
               where place is { Tier: 1, Kind: not (PlaceKind.Town or PlaceKind.Village) }
               let most = place.Kind == PlaceKind.Temple ? 100 : 66
               from guards in GroupsOf(place)
               let worth = WorthOf(content, guards, later)
               where place.Kind == PlaceKind.Temple ? worth > ours : worth * 3 > ours * 2
               select $"{place.Id}: {NameOf(guards)} are worth {((worth * 100) + ours - 1) / ours}% of the first army after turn {LastTurn}, more than {most}%.",
        ];
    }

    /// <summary>
    /// A lair that no world ever has would be work for nothing, and so would guards whom nobody meets. Other places without a
    /// choice of guards can be there for something else, like the town that a village grows into, so their absence is no mistake.
    /// </summary>
    public static IReadOnlyList<string> OfWorlds(GameContent content, IReadOnlyList<MapFile> worlds)
    {
        // All starts of a world get the same, so that is one choice and not several.
        ILookup<string, string> found = worlds.SelectMany(world => world.Sites.Where(site => site.Guards.Count > 0)
            .GroupBy(site => (site.Place, Guards: KeyOf(site.Guards)))
            .SelectMany(same => Enumerable.Repeat(same.Key, Math.Max(1, same.Count() / world.Starts.Count)))).ToLookup(site => site.Place, site => site.Guards);
        int least = Math.Max(1, 2 * worlds.Count / EnoughWorlds);
        return
        [
            .. from lair in Ordered(content)
               where lair.Kind == PlaceKind.Lair
               let times = found[lair.Id].Count()
               where times < least
               select $"{lair.Id}: chosen {(times == 1 ? "once" : $"{times} times")} in {worlds.Count} worlds, fewer than {least}.",
            .. from place in Ordered(content)
               where place.Kind != PlaceKind.Lair && place.OtherGuards is not null && !found[place.Id].Any()
               select $"{place.Id}: never there with guards in {worlds.Count} worlds.",
            .. from place in Ordered(content)
               where place.OtherGuards is not null && found[place.Id].Any()
               from guards in GroupsOf(place)
               where !found[place.Id].Contains(KeyOf(guards))
               select $"{place.Id}: {NameOf(guards)} never hold it in {worlds.Count} worlds.",
        ];
    }

    public static IReadOnlyList<Start> StartsOf(GameContent content, IReadOnlyList<MapFile> worlds) => [.. worlds.AsParallel().AsOrdered().WithDegreeOfParallelism(4).SelectMany(world =>
    {
        Campaign campaign = world.StartCampaign(content, seed: 1, humanStart: null);
        return campaign.State.Armies.Where(army => army.Owner != Player.Nobody).Select(army =>
        {
            int reach = Turns * campaign.FullMovement(army.Squads);
            TravelField ways = campaign.TravelCosts(army, reach);
            int ours = campaign.StrengthOf(army.Squads);
            return new Start($"{world.Name}, player {army.Owner + 1}", [.. campaign.State.Sites
                .Where(site => site.Owner == Player.Nobody && site.Defenders().Count > 0 && ways.IsWithin(site.Position, reach))
                .Select(site => (site, campaign.StrengthOf(site.Defenders()) * 100 / ours))]);
        }).ToArray();
    })];

    /// <summary>
    /// Close to every start there are several places that cost nearly nothing, some that cost something, and at least one that is
    /// dangerous and worth it. Nobody has to go there first. See "First fights" in docs/design/balance.md.
    /// </summary>
    public static IReadOnlyList<string> OfStarts(IEnumerable<Start> starts) =>
    [
        .. from start in starts
           let weak = start.Near.Count(place => place.Share <= 35)
           from problem in (string?[])
           [
               weak < WeakPlaces ? $"{weak} weak places close by, fewer than {WeakPlaces}." : null,
               start.Near.Any(place => place.Share is >= 40 and <= 60) ? null : "no place close by is worth about half of the army.",
               start.Near.Any(place => place.Share is >= 55 and <= 75 && place.Site.Loot >= 300) ? null : "no dangerous place close by is worth it.",
           ]
           where problem is not null
           select $"{start.Name}: {problem}",
    ];

    private static IEnumerable<PlaceDef> Ordered(GameContent content) => content.Places.Values.OrderBy(place => place.Id, StringComparer.Ordinal);

    private static string NameOf(IEnumerable<SquadSpec> group) => string.Join(", ", group.Select(squad => squad.Level == 1 ? squad.Unit : $"{squad.Unit} of level {squad.Level}"));

    /// <summary>The same for the same units, whatever their order and their levels, because a world raises the levels far from its starts.</summary>
    private static string KeyOf(IEnumerable<SquadSpec> group) => string.Join(", ", group.Select(squad => squad.Unit).Order(StringComparer.Ordinal));
}
