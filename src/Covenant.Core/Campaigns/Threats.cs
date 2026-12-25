using Covenant.Core.Balance;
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
        int? slots = _campaign.SlotsAt(tile);
        (int ours, int squads) = (_campaign.StrengthOf(army.Squads), army.Squads.Count);
        if (_campaign.ArmyAt(tile) is { } friend && friend != army && friend.Owner == army.Owner)
        {
            (ours, squads) = (ours + _campaign.StrengthOf(friend.Squads), squads + friend.Squads.Count);
        }

        if (_campaign.SiteAt(tile) is { } site && site.Owner == army.Owner)
        {
            List<Squad> defenders = site.Defenders();
            (ours, squads) = (ours + _campaign.StrengthOf(defenders), squads + defenders.Count);
        }

        long needed = (long)Combat.StrengthWithSlots(ours, squads, slots) * _campaign.Content.Rules.Opponent.DangerOdds;
        return _enemies.Exists(enemy => enemy.StrengthWith(slots) * (long)FixedMath.Whole >= needed && enemy.CanReach(tile));
    }

    /// <summary>Whether the enemy on this tile could be at a place of the player next.</summary>
    public bool IsAlarming(GridPoint tile) => _enemies.Exists(enemy => enemy.Position == tile && Places.Any(place => CouldTake(enemy, place) && enemy.CanReach(place)));

    /// <summary>Whether someone could take a place in their next turn when only these squads are there.</summary>
    public bool CouldFall(GridPoint place, IReadOnlyCollection<Squad> squads)
    {
        int strength = _campaign.StrengthAt(place, squads);
        return _enemies.Exists(enemy => enemy.StrengthWith(_campaign.SlotsAt(place)) >= strength && enemy.CanReach(place));
    }

    /// <summary>Whether an enemy is strong enough to be feared by all who are at a place.</summary>
    private bool CouldTake(Enemy enemy, GridPoint place)
    {
        int odds = _campaign.Content.Rules.Opponent.AlarmOdds;
        return odds == 0 || enemy.StrengthWith(_campaign.SlotsAt(place)) * (long)FixedMath.Whole
            >= _campaign.StrengthAt(place, _campaign.DefendersAt(place)) * (long)odds;
    }

    private sealed class Enemy(CampaignView campaign, Army army)
    {
        /// <summary>What it costs to get anywhere. All that lies further away than a whole march is unreachable. Few enemies need it.</summary>
        private readonly Lazy<TravelField> _costs = new(() => campaign.TravelCosts(army, campaign.FullMovement(army.Squads)));

        /// <summary>It attacks in its next turn, and then its mana is back.</summary>
        private readonly int _strength = campaign.StrengthWhenRested(army);

        public GridPoint Position => army.Position;

        public int StrengthWith(int? slots) => Combat.StrengthWithSlots(_strength, army.Squads.Count, slots);

        /// <summary>Nobody needs more than a step for a neighbour, however much it costs.</summary>
        public bool CanReach(GridPoint tile) =>
            campaign.Map.Grid.AreAdjacent(Position, tile) || _costs.Value.CostOf(tile) < Pathfinder.Unreachable;
    }
}
