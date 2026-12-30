using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// What takes long to work out and mostly stays as it is from one order to the next: the ways over the map, where towns of rivals could be, and what a
/// building would earn. A campaign and all views of it share this, because there is a new view after every order. It decides nothing and is part of no
/// save: whoever asks gets what working it out again would give, since everything that it depends on has to be the same. It goes with the campaign, so
/// whoever plays many games one after the other should let go of those that are over.
/// </summary>
internal sealed class Findings
{
    /// <summary>For so many tiles in all it keeps ways. That is about 70 MB, or 60 armies in a world for four players.</summary>
    private const int MostTiles = 4_000_000;

    /// <summary>So many answers about incomes it keeps, before it begins again.</summary>
    private const int MostIncomes = 20_000;

    /// <summary>The ones that somebody has asked for last are at the end.</summary>
    private readonly List<Ways> _ways = [];

    private readonly Dictionary<IncomeQuestion, int> _incomes = [];

    private Hopes? _hopes;

    private sealed record Ways(WorldMap Map, GridPoint From, HashSet<GridPoint> Obstacles, int Limit, TravelField Field);

    private sealed record Hopes(WorldMap Map, GridPoint[] Rivals, HashSet<int> Towns, int[] Worths);

    /// <summary>The same as a new <see cref="TravelField"/>.</summary>
    /// <param name="obstacles">See <see cref="TravelField"/>. Nobody may change them afterwards.</param>
    /// <param name="limit">See <see cref="TravelField"/>.</param>
    public TravelField WaysFrom(WorldMap map, GridPoint from, HashSet<GridPoint> obstacles, int limit = Pathfinder.Unreachable)
    {
        // Whoever stands too far away to be met on such a march makes no difference, wherever they go.
        if (limit != Pathfinder.Unreachable)
        {
            obstacles = [.. obstacles.Where(tile => (long)map.Grid.StepsBetween(from, tile) * map.CheapestStep <= limit)];
        }

        int found = _ways.FindLastIndex(known => known.Map == map && known.From == from && known.Limit == limit && known.Obstacles.SetEquals(obstacles));
        Ways ways = found >= 0 ? _ways[found] : new Ways(map, from, obstacles, limit, new TravelField(map, from, obstacles, limit));
        if (found >= 0)
        {
            _ways.RemoveAt(found);
        }
        else if (_ways.Count * (long)map.Grid.Count >= MostTiles)
        {
            _ways.RemoveAt(0);
        }

        _ways.Add(ways);
        return ways.Field;
    }

    /// <summary>What it is worth to stand on each tile for somebody who looks for towns of rivals, see <see cref="Scout.FindTowns"/>.</summary>
    /// <param name="map">The world as the player knows it, which is another one as soon as they discover something.</param>
    /// <param name="rivals">All places and armies of rivals that the player knows.</param>
    /// <param name="towns">The tiles with towns that could belong to somebody by now.</param>
    public int[] HopesFor(WorldMap map, GridPoint[] rivals, HashSet<int> towns, Func<int[]> workOut)
    {
        if (_hopes is null || _hopes.Map != map || !_hopes.Rivals.AsSpan().SequenceEqual(rivals) || !_hopes.Towns.SetEquals(towns))
        {
            _hopes = new Hopes(map, rivals, towns, workOut());
        }

        return _hopes.Worths;
    }

    public int IncomeFor(IncomeQuestion question, Func<int> workOut)
    {
        if (!_incomes.TryGetValue(question, out int income))
        {
            if (_incomes.Count >= MostIncomes)
            {
                _incomes.Clear();
            }

            _incomes[question] = income = workOut();
        }

        return income;
    }
}

/// <summary>What a player would have more or less every turn once everything stands that is under way, and one more building.</summary>
/// <param name="Places">See <see cref="CampaignState.HashOfPlaces"/>.</param>
/// <param name="Needs">What everybody needs without that building.</param>
/// <param name="Town">Where it would stand. Null for no other building.</param>
internal readonly record struct IncomeQuestion(int Player, ulong Places, Goods Needs, string? Town, string? Building);
