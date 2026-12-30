using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.World;

namespace Covenant.Game;

/// <summary>What the captains of the player expect of a battle on every tile. The swords and the plates say nothing else.</summary>
public partial class WorldView
{
    /// <summary>What they have been asked since the world last changed, and those of the selected army who would attack.</summary>
    private readonly Dictionary<GridPoint, (Expectation Answer, int[] Defenders)> _asked = [];

    /// <summary>What they said before that about the same two sides. It holds until they have thought again, so that nothing flickers.</summary>
    private readonly Dictionary<GridPoint, (Forecast Forecast, int[] Defenders)> _before = [];
    private PlayerView? _askedIn;
    private int[] _askedFor = [];

    internal Captains Captains { get; init; } = null!;

    /// <summary>Those of the selected army who march, or else the strongest army of the player. Empty without any.</summary>
    internal IReadOnlyCollection<Squad> Attackers => Marching() is { Count: > 0 } marching ? marching
        : Session.HumanArmies.MaxBy(army => Session.View.StrengthOf(army.Squads))?.Squads ?? [];

    /// <summary>What <see cref="Attackers"/> are worth. Null without any.</summary>
    internal int? StrengthOfAttack => Attackers is { Count: > 0 } squads ? Session.View.StrengthOf(squads) : null;

    /// <summary>How dangerous it is to attack whoever holds a tile against the player, as far as the player can know.</summary>
    internal Danger DangerAt(GridPoint tile) => !IsHeldByOthers(tile) ? Danger.None
        : ForecastAt(tile) is { } forecast ? ForecastText.DangerOf(forecast)
        : Danger.Unknown;

    /// <summary>What an attack on a tile would lead to. Null without an army, and while the captains are still weighing it up.</summary>
    internal Forecast? ForecastAt(GridPoint tile)
    {
        PlayerView view = Session.View;
        IReadOnlyCollection<Squad> attackers = Attackers;
        if (attackers.Count == 0 || !IsHeldByOthers(tile))
        {
            return null;
        }

        int[] marching = [.. attackers.Select(squad => squad.Id)];
        if (view != _askedIn || !marching.SequenceEqual(_askedFor))
        {
            BeginAnew(marching);
            _askedIn = view;
        }

        if (!_asked.TryGetValue(tile, out (Expectation Answer, int[] Defenders) known))
        {
            Expectation answer = Captains.Ask(view.EncounterAt(tile, attackers, view.Viewer), Battle.Attacker, view.State.Players[view.Viewer].Lord, view.State.Seed);
            _asked[tile] = known = (answer, [.. view.DefendersAt(tile).Select(squad => squad.Id)]);
        }

        if (tile == _hovered || tile == _plan?.Path.Destination)
        {
            Captains.Hurry(known.Answer);
        }

        return known.Answer.Forecast
            ?? (_before.TryGetValue(tile, out (Forecast Forecast, int[] Defenders) before) && before.Defenders.SequenceEqual(known.Defenders) ? before.Forecast : null);
    }

    private bool IsHeldByOthers(GridPoint tile) => Session.View.OwnerAt(tile) != Session.View.Viewer && Session.View.DefendersAt(tile).Count > 0
        && !IsAtPeace(tile);

    /// <summary>Whether a lord lives there whom nobody can attack.</summary>
    private bool IsAtPeace(GridPoint tile) => Session.View.SiteAt(tile) is { } site && Session.View.IsAtPeace(site);

    /// <summary>
    /// What the captains said about others than those who attack now is worth nothing. The same squads in another order are still
    /// the same side.
    /// </summary>
    private void BeginAnew(int[] marching)
    {
        if (!marching.ToHashSet().SetEquals(_askedFor))
        {
            _before.Clear();
        }
        else
        {
            foreach ((GridPoint tile, (Expectation answer, int[] defenders)) in _asked)
            {
                if (answer.Forecast is { } forecast)
                {
                    _before[tile] = (forecast, defenders);
                }
            }
        }

        _asked.Clear();
        _askedFor = marching;
        Captains.Reconsider();
    }
}
