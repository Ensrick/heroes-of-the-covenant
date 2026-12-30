using Covenant.Core.Balance;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>What the enemies that a player has seen this turn could attack before the next one.</summary>
internal sealed class Threats
{
    private readonly CampaignView _campaign;
    private readonly List<Enemy> _enemies;
    private readonly Lazy<IReadOnlyList<CampaignAi.Target>> _targets;

    public Threats(CampaignView campaign, int player)
    {
        _campaign = campaign;
        Places = [.. campaign.State.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).IsStronghold).Select(site => site.Position)];
        _targets = new Lazy<IReadOnlyList<CampaignAi.Target>>(() => [.. CampaignAi.Targets(campaign, player)]);
        _enemies = [.. campaign.State.Armies.Where(army => army.Owner != player).Concat(campaign.OutOfSight).Select(army => new Enemy(campaign, army))];
    }

    /// <summary>All settlements, temples and castles of the player. A hamlet is not worth an army that waits there.</summary>
    public IReadOnlyList<GridPoint> Places { get; }

    /// <summary>Everything that the player could attack. All armies of the player choose from the same.</summary>
    public IReadOnlyList<CampaignAi.Target> Targets => _targets.Value;

    /// <summary>Whether someone could attack an army here who is too strong for all that would defend the tile with it.</summary>
    public bool IsDangerous(GridPoint tile, Army army)
    {
        int? slots = _campaign.SlotsAt(tile);
        Army? friend = _campaign.ArmyAt(tile);

        // Where an army stands it has everybody with it, also those who would stay there if it marched off.
        List<Squad> together = friend?.Id == army.Id ? friend.Squads : army.Squads;
        (int ours, int squads) = (_campaign.StrengthOf(together), together.Count);
        if (friend is not null && friend.Id != army.Id && friend.Owner == army.Owner)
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

    /// <summary>Whether anybody at all who is an enemy could attack somebody here, however weak they are.</summary>
    public bool CanReach(GridPoint tile) => _enemies.Exists(enemy => enemy.CanReach(tile));

    /// <summary>Whether the enemy on this tile could be at a place of the player next.</summary>
    public bool IsAlarming(GridPoint tile) => _enemies.Exists(enemy => enemy.Position == tile && Places.Any(enemy.CanReach));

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
