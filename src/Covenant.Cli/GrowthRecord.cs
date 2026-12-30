using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>What the realms of a game have at the beginning of some turns, and when they got their first village.</summary>
/// <param name="campaign">As it begins. The record does not keep it, see <see cref="BuildRecord"/>.</param>
internal sealed class GrowthRecord(Campaign campaign)
{
    public static readonly int[] Turns = [5, 10, 20];

    private readonly Look?[,] _looks = new Look?[campaign.State.Players.Count, Turns.Length];

    private readonly int?[] _villages = new int?[campaign.State.Players.Count];

    /// <param name="Army">The strength of all its armies.</param>
    /// <param name="Income">Gold every turn, with what its people need.</param>
    /// <param name="Followers">All of them, also those who stand on guard or travel.</param>
    private sealed record Look(int Army, int Gold, int Income, int Followers, int Villages);

    /// <summary>Call it before every step of a game. It looks once at every turn that counts.</summary>
    public void Watch(Campaign campaign)
    {
        CampaignState state = campaign.State;
        int column = Array.IndexOf(Turns, state.Turn);
        for (int player = 0; player < _villages.Length; player++)
        {
            Site[] places = [.. state.Sites.Where(site => site.Owner == player)];
            int villages = places.Count(site => campaign.PlaceOf(site).Kind == PlaceKind.Village);
            _villages[player] ??= villages > 0 ? state.Turn : null;
            if (column >= 0 && _looks[player, column] is null)
            {
                _looks[player, column] = new Look(
                    state.Armies.Where(army => army.Owner == player).Sum(army => campaign.StrengthOf(army.Squads)), state.Players[player].Gold, campaign.NetIncomeOf(player),
                    places.Sum(site => site.Followers + site.Guards.Count) + state.Journeys.Where(journey => journey.Owner == player).Sum(journey => journey.Followers), villages);
            }
        }
    }

    /// <summary>For each turn the average of all games that got so far.</summary>
    public static string Sum(IReadOnlyCollection<GrowthRecord> games, int player)
    {
        int[] villages = [.. games.Select(game => game._villages[player]).OfType<int>().Order()];
        return string.Join("; ", Turns.Select((turn, column) => (turn, Looks: games.Select(game => game._looks[player, column]).OfType<Look>().ToArray())).Where(found => found.Looks.Length > 0).Select(found =>
            $"turn {found.turn}: army {found.Looks.Average(look => look.Army):F0}, gold {found.Looks.Average(look => look.Gold):F0} and {found.Looks.Average(look => look.Income):F0} more, "
                + $"followers {found.Looks.Average(look => look.Followers):F1}, villages {found.Looks.Average(look => look.Villages):F1}"))
            + $"; first village on {(villages.Length == 0 ? "no turn" : $"{villages[villages.Length / 10]}, {villages[villages.Length / 2]}, {villages[villages.Length * 9 / 10]}")}, never in {games.Count - villages.Length} games";
    }
}
