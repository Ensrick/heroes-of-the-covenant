using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>What the enemies that a player knows of could attack before the player's next turn.</summary>
internal sealed class Threats
{
    private readonly CampaignView _campaign;
    private readonly List<GridPoint> _places;
    private readonly List<Enemy> _enemies;

    public Threats(CampaignView campaign, int player)
    {
        _campaign = campaign;
        _places = [.. campaign.State.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).Kind != PlaceKind.Lair).Select(site => site.Position)];
        OpponentRules rules = campaign.Content.Rules.Opponent;

        // Those who are out of sight may have marched since.
        _enemies = [.. campaign.State.Armies.Where(army => army.Owner != player).Select(army => Judge(army, turns: 1)),
            .. campaign.OutOfSight.Where(seen => campaign.State.Turn - seen.Turn < rules.Wariness).Select(seen => Judge(seen.Army, 1 + campaign.State.Turn - seen.Turn))];

        Enemy Judge(Army army, int turns)
        {
            int march = campaign.FullMovement(army.Squads);
            int alarm = FixedMath.ApplyBasisPoints(march, rules.Alarm);
            return new Enemy(army.Position, campaign.StrengthOf(army.Squads), turns * march, alarm, campaign.TravelCosts(army, Math.Max(turns * march, alarm)));
        }
    }

    /// <summary>The temples and villages of the player.</summary>
    public IReadOnlyList<GridPoint> Places => _places;

    /// <summary>Whether someone could attack an army here who is much stronger than all who would defend the tile with it.</summary>
    public bool IsDangerous(GridPoint tile, Army army)
    {
        long ours = _campaign.StrengthOf(army.Squads);
        if (_campaign.ArmyAt(tile) is { } friend && friend != army && friend.Owner == army.Owner)
        {
            ours += _campaign.StrengthOf(friend.Squads);
        }

        if (_campaign.SiteAt(tile) is { } site && site.Owner == army.Owner)
        {
            ours += _campaign.StrengthOf(site.Guards);
        }

        int index = _campaign.Map.Grid.IndexOf(tile);
        return _enemies.Exists(enemy => enemy.Strength * (long)FixedMath.Whole >= ours * _campaign.Content.Rules.Opponent.DangerOdds
            && (enemy.Costs[index] <= enemy.Reach || _campaign.Map.Grid.AreAdjacent(enemy.Position, tile)));
    }

    /// <summary>Whether an enemy on this tile is close to a place of the player.</summary>
    public bool IsAlarming(GridPoint tile) =>
        _enemies.Exists(enemy => enemy.Position == tile && _places.Exists(place => enemy.Costs[_campaign.Map.Grid.IndexOf(place)] <= enemy.Alarm));

    /// <param name="Costs">What it costs the enemy to get to every tile, as far as that matters.</param>
    private sealed record Enemy(GridPoint Position, int Strength, int Reach, int Alarm, int[] Costs);
}
