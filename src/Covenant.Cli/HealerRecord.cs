using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>Whose champions fall in one campaign and come back, who has healers, and what they do.</summary>
internal sealed class HealerRecord(GameContent content, int players)
{
    private readonly HashSet<(int Player, int Hero, int Turn)> _known = [];

    /// <summary>The turn on which the first healers of each player began to work, or 0.</summary>
    public int[] Stand { get; } = new int[players];

    /// <summary>How often the healers of each player have healed an army.</summary>
    public int[] Healed { get; } = new int[players];

    /// <summary>The levels of all champions whom each player has lost in battle. Those who fell with the player themselves do not count.</summary>
    public List<int>[] Fallen { get; } = [.. Enumerable.Range(0, players).Select(_ => new List<int>())];

    /// <summary>The levels of those who have come back in a temple.</summary>
    public List<int>[] Returned { get; } = [.. Enumerable.Range(0, players).Select(_ => new List<int>())];

    public void Watch(CampaignState state, IEnumerable<CampaignEvent> events)
    {
        foreach (CampaignEvent happened in events)
        {
            switch (happened)
            {
                // They stand when the turn of their owner begins, which may be the first of the next round.
                case BuildingFinished finished when content.Buildings[finished.Building].Healing > 0 && Stand[finished.Player] == 0:
                    Stand[finished.Player] = state.Turn;
                    break;
                case ArmyHealed healed:
                    Healed[healed.Player]++;
                    break;
                case HeroReturned returned:
                    Returned[returned.Player].Add(returned.Level);
                    break;
                default:
                    break;
            }
        }

        for (int player = 0; player < players; player++)
        {
            Fallen[player].AddRange(state.Players[player].Fallen.Where(fallen => _known.Add((player, fallen.Hero.Id, fallen.Turn))).Select(fallen => fallen.Hero.Level));
        }
    }
}
