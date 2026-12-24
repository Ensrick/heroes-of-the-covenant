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
        Places = [.. campaign.State.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).IsSettled).Select(site => site.Position)];
        _enemies = [.. campaign.State.Armies.Where(army => army.Owner != player).Concat(campaign.OutOfSight).Select(army => new Enemy(campaign, army))];
    }

    /// <summary>All settlements and temples of the player. A hamlet is not worth an army that waits there.</summary>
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
            ours += _campaign.StrengthOf(site.Defenders());
        }

        return _enemies.Exists(enemy => enemy.Strength * (long)FixedMath.Whole >= ours * _campaign.Content.Rules.Opponent.DangerOdds && enemy.CanReach(tile));
    }

    /// <summary>Whether the enemy on this tile could be at a place of the player next.</summary>
    public bool IsAlarming(GridPoint tile) => _enemies.Exists(enemy => enemy.Position == tile && Places.Any(enemy.CanReach));

    private sealed class Enemy(CampaignView campaign, Army army)
    {
        /// <summary>What it costs to get anywhere. All that lies further away than a whole march is unreachable. Few enemies need it.</summary>
        private readonly Lazy<TravelField> _costs = new(() => campaign.TravelCosts(army, campaign.FullMovement(army.Squads)));

        public GridPoint Position => army.Position;

        /// <summary>It attacks in its next turn, and then its mana is back.</summary>
        public int Strength { get; } = campaign.StrengthWhenRested(army);

        /// <summary>Nobody needs more than a step for a neighbour, however much it costs.</summary>
        public bool CanReach(GridPoint tile) =>
            campaign.Map.Grid.AreAdjacent(Position, tile) || _costs.Value.CostOf(tile) < Pathfinder.Unreachable;
    }
}
