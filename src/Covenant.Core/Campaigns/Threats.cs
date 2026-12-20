using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>What the enemies that a player has seen this turn could attack before the next one.</summary>
internal sealed class Threats
{
    private readonly CampaignView _campaign;
    private readonly List<Enemy> _enemies;

    public Threats(CampaignView campaign, int player)
    {
        _campaign = campaign;
        Places = [.. campaign.State.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).Kind != PlaceKind.Lair).Select(site => site.Position)];
        _enemies = [.. campaign.State.Armies.Where(army => army.Owner != player).Concat(campaign.OutOfSight)
            .Select(army => new Enemy(army.Position, campaign.StrengthOf(army.Squads), campaign.TravelCosts(army, campaign.FullMovement(army.Squads))))];
    }

    /// <summary>The temples and villages of the player.</summary>
    public IReadOnlyList<GridPoint> Places { get; }

    /// <summary>Whether someone could attack an army here who is too strong for all that would defend the tile with it.</summary>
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

        return _enemies.Exists(enemy => enemy.Strength * (long)FixedMath.Whole >= ours * _campaign.Content.Rules.Opponent.DangerOdds && CanReach(enemy, tile));
    }

    /// <summary>Whether the enemy on this tile could be at a place of the player next.</summary>
    public bool IsAlarming(GridPoint tile) => _enemies.Exists(enemy => enemy.Position == tile && Places.Any(place => CanReach(enemy, place)));

    /// <summary>Nobody needs more than a step for a neighbour, however much it costs.</summary>
    private bool CanReach(Enemy enemy, GridPoint tile) =>
        enemy.Costs[_campaign.Map.Grid.IndexOf(tile)] < Pathfinder.Unreachable || _campaign.Map.Grid.AreAdjacent(enemy.Position, tile);

    /// <param name="Costs">What it costs the enemy to get to every tile. All that lies further away than a whole march is unreachable.</param>
    private readonly record struct Enemy(GridPoint Position, int Strength, int[] Costs);
}
