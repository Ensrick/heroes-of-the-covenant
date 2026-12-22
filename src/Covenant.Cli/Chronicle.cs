using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>What the players of one campaign do to each other. Whoever plays it shows it every moment before the next command.</summary>
/// <remarks>
/// It counts what squads are worth without mana and artifacts, whatever the players themselves go by, so that its numbers stay
/// the same when that changes.
/// </remarks>
internal sealed class Chronicle(GameContent content, int players)
{
    /// <summary>An army that is worth this much is one of the great ones, and an attack with it is one in force.</summary>
    private const int Great = 1200;

    private const int InForce = 1000;

    /// <summary>A beaten player needs so many turns to come back, so whoever has fewer left in the game does not count.</summary>
    private const int Recovery = 10;

    /// <summary>What the leading army of each player was worth at the beginning of every turn.</summary>
    private readonly List<int>[] _leading = [.. Enumerable.Range(0, players).Select(_ => new List<int>())];
    private readonly List<Clash> _clashes = [];
    private PendingBattle? _last;

    /// <summary>Whether the last battle was one between two players, so that somebody has to look what became of it.</summary>
    private bool _isOpen;

    /// <param name="Attacking">Squads of the attacker.</param>
    /// <param name="Defending">Squads of the defender, guards and army together.</param>
    /// <param name="IsForPlace">Whether only guards defend a place.</param>
    /// <param name="Worth">What the attackers are worth.</param>
    /// <param name="IsLost">Whether nobody is left of the attackers.</param>
    public sealed record Clash(int Turn, int Attacker, int Defender, int Attacking, int Defending, bool IsForPlace, int Worth, bool IsLost = false)
    {
        public bool IsInForce => Worth >= InForce;

        /// <summary>Whether an army of a single squad attacked, or was caught.</summary>
        public bool IsAlone => Attacking == 1 || (Defending == 1 && !IsForPlace);
    }

    /// <param name="Turn">The turn on which it began with no more than half of its leading army.</param>
    /// <param name="Before">What that army was worth one turn earlier.</param>
    /// <param name="Later">What it is worth ten turns later.</param>
    /// <param name="HasReturned">Whether the player attacked anybody in force again.</param>
    public sealed record Defeat(int Player, int Turn, int Before, int Later, bool HasReturned);

    /// <summary>All battles between two players.</summary>
    public IReadOnlyList<Clash> Clashes => _clashes;

    public void Watch(Campaign campaign)
    {
        CampaignState state = campaign.State;
        for (int player = 0; player < players; player++)
        {
            if (_leading[player].Count < state.Turn && !state.Players[player].IsDefeated)
            {
                Army? leading = campaign.ArmyOfLord(player) ?? state.Armies.Where(army => army.Owner == player).MaxBy(army => WorthOf(army.Squads));
                _leading[player].Add(leading is null ? 0 : WorthOf(leading.Squads));
            }
        }

        if (_isOpen && state.Pending != _last)
        {
            _isOpen = false;
            _clashes[^1] = _clashes[^1] with { IsLost = campaign.FindArmy(_last!.AttackingArmy) is null };
        }

        if (state.Pending is { } battle && battle != _last)
        {
            Army attacker = campaign.FindArmy(battle.AttackingArmy)!;
            int defender = campaign.OwnerAt(battle.Target);
            if (attacker.Owner != Player.Nobody && defender != Player.Nobody)
            {
                _clashes.Add(new Clash(
                    state.Turn, attacker.Owner, defender, attacker.Squads.Count, campaign.DefendersAt(battle.Target).Count, campaign.ArmyAt(battle.Target) is null, WorthOf(attacker.Squads)));
                _isOpen = true;
            }
        }

        _last = state.Pending;
    }

    /// <summary>The first time that each player lost at least half of a great leading army within a turn, if there was enough time left after that.</summary>
    public IEnumerable<Defeat> Defeats()
    {
        for (int player = 0; player < players; player++)
        {
            List<int> worth = _leading[player];
            int beaten = Enumerable.Range(1, Math.Max(0, worth.Count - 1)).FirstOrDefault(turn => worth[turn - 1] >= Great && worth[turn] * 2 <= worth[turn - 1]);
            if (beaten > 0 && beaten + Recovery < worth.Count)
            {
                int since = beaten + 1;
                yield return new Defeat(
                    player, since, worth[beaten - 1], worth[beaten + Recovery], _clashes.Exists(clash => clash.Attacker == player && clash.Turn >= since && clash.IsInForce));
            }
        }
    }

    private int WorthOf(IEnumerable<Squad> squads) => squads.Sum(squad => Combat.StrengthOf(content.Rules, content.Units[squad.Unit], squad.Level, squad.FigureHealth.Sum()));
}
