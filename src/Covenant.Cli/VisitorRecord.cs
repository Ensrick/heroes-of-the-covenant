using Covenant.Core.Campaigns;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>What the visits of mercenaries and merchants bring to the first player of a game: whom they hire, and when they first know where their rival lives.</summary>
/// <param name="campaign">As it begins. The record does not keep it, see <see cref="BuildRecord"/>.</param>
internal sealed class VisitorRecord(Campaign campaign)
{
    private static readonly int[] Turns = [10, 20, 60];

    private readonly Site _capital = campaign.State.Sites.First(site => site.Owner == 1);

    private readonly List<int> _arrivals = [];

    private readonly List<int> _looks = [];

    private readonly List<(int Turn, int Price)> _hired = [];

    private (int Turn, bool IsHearsay)? _found;

    private int _tavern;

    /// <summary>Call it before every step of a game.</summary>
    /// <param name="campaign">The one that this record is about.</param>
    /// <param name="memory">How many turns ago the last sight can be of which travellers still tell. Null for all of them.</param>
    public void Watch(Campaign campaign, int? memory)
    {
        CampaignState state = campaign.State;
        foreach (Traveller traveller in memory is null ? [] : state.Travellers)
        {
            traveller.SeenPlaces.RemoveAll(seen => seen.Turn < state.Turn - memory);
            traveller.SeenArmies.RemoveAll(seen => seen.Turn < state.Turn - memory);
        }

        if (_found is null && state.Players[0].Knowledge.Sites.Find(seen => seen.Site.Id == _capital.Id) is { } known)
        {
            // Whoever sees a place themselves knows it as it is in the same turn.
            _found = (state.Turn, known.Turn < state.Turn - 1);
        }

        if (_tavern == 0 && state.Sites.Exists(site => site.Owner == 0 && site.Buildings.Exists(building => campaign.Content.Buildings[building].Hosts is not null)))
        {
            _tavern = state.Turn;
        }
    }

    public void Watch(Campaign campaign, IEnumerable<CampaignEvent> events)
    {
        foreach (CampaignEvent happened in events)
        {
            (happened switch { TravellerArrived { Player: 0 } => _arrivals, SpotScried { Player: 0 } => _looks, _ => null })?.Add(campaign.State.Turn);
        }
    }

    /// <summary>Call it when the first player has hired somebody.</summary>
    public void Hire(int turn, int price) => _hired.Add((turn, price));

    public static string Sum(IReadOnlyCollection<VisitorRecord> games)
    {
        double count = games.Count;
        int[] found = [.. games.Select(game => game._found?.Turn).OfType<int>().Order()];
        int[] looks = [.. games.Where(game => game._looks.Count > 0).Select(game => game._looks[0]).Order()];
        int[] taverns = [.. games.Select(game => game._tavern).Where(turn => turn > 0).Order()];
        return string.Join("; ", Turns.Select(turn => $"up to turn {turn}: {games.Sum(game => game._arrivals.Count(arrival => arrival <= turn)) / count:F2} visits, "
                + $"{games.Sum(game => game._hired.Count(hired => hired.Turn <= turn)) / count:F2} hired for {games.Sum(game => game._hired.Where(hired => hired.Turn <= turn).Sum(hired => hired.Price)) / count:F0} gold, "
                + $"knows the capital of the rival in {games.Count(game => game._found?.Turn <= turn)} games"))
            + $"; first on turn {Middle(found)}, in {games.Count(game => game._found is { IsHearsay: true })} games from what somebody told; tavern on turn {Middle(taverns)}, in {taverns.Length} games"
            + (looks.Length == 0 ? string.Empty : $"; first look through magic on turn {Middle(looks)}, in {looks.Length} games, {games.Sum(game => game._looks.Count) / count:F1} looks in a game");
    }

    private static string Middle(int[] sorted) => sorted.Length == 0 ? "-" : $"{sorted[sorted.Length / 10]}, {sorted[sorted.Length / 2]}, {sorted[sorted.Length * 9 / 10]}";
}
