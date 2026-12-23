using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// An army that only walks from one place of nobody to the next and fights there, as somebody would who wants to learn. It goes
/// for the closest guards whom its captains expect to beat without losing the champion, rests when it finds none and is hurt,
/// and otherwise looks around for more. Its champion learns to fight first. Captains lead all of its battles.
/// </summary>
/// <param name="player">Number of the player, who has no other army.</param>
/// <param name="resolve">Fights the battle that waits.</param>
internal sealed class Wanderer(Campaign campaign, int player, Action resolve)
{
    /// <summary>It gives no more orders than this in a turn.</summary>
    private const int MostOrders = 8;

    /// <summary>It asks its captains about so many of the closest places.</summary>
    private const int MostAsked = 5;

    /// <summary>With less than this share of its full health, in percent, it rests instead of walking into the unknown.</summary>
    private const int Rested = 90;

    /// <summary>What the captains said about the battles of this turn, by the hash of the encounter.</summary>
    private readonly Dictionary<ulong, bool> _answers = [];

    private CampaignState State => campaign.State;

    private Army? Own => State.Armies.Find(army => army.Owner == player);

    public void PlayTurn()
    {
        _answers.Clear();
        Learn();
        for (int order = 0; order < MostOrders && Own is { } army && CampaignView.MovementLeft(army.Squads) > 0; order++)
        {
            GridPoint from = army.Position;
            if (GoalOf(army) is not { } goal || goal == from || !campaign.Execute(new MoveArmy(army.Id, goal)).IsDone)
            {
                break;
            }

            if (State.Pending is not null)
            {
                resolve();
                Learn();
            }
            else if (army.Position == from)
            {
                break;
            }
        }

        if (!State.Players[player].IsDefeated)
        {
            campaign.Execute(new EndTurn());
        }
    }

    private void Learn()
    {
        while (campaign.ChampionsOf(player).FirstOrDefault(squad => campaign.ChoicesLeft(squad) > 0 && campaign.LearnableBy(squad).Any()) is { } champion)
        {
            campaign.Execute(new LearnSkill(champion.Id, campaign.LearnableBy(champion)
                .OrderByDescending(skill => skill.Bearer is not null).ThenByDescending(skill => skill.Healing).ThenBy(skill => skill.Id, StringComparer.Ordinal).First().Id));
        }
    }

    private GridPoint? GoalOf(Army army)
    {
        PlayerView view = campaign.ViewOf(player);
        TravelField costs = view.TravelCosts(army);
        int ours = view.StrengthOf(army.Squads);
        GridPoint? prey = view.State.Sites
            .Where(site => site.Owner == Player.Nobody && site.Guards.Count > 0 && costs.CostOf(site.Position) < Pathfinder.Unreachable && view.StrengthOf(site.Guards) <= ours)
            .OrderBy(site => costs.CostOf(site.Position)).Take(MostAsked).FirstOrDefault(site => IsSure(view, army, site.Position))?.Position;

        // Rest first. With all of its people it may be a match for somebody whom it leaves alone now.
        return prey ?? (ShareLeft(army) < Rested ? null : view.WhereToLook(army.Position));
    }

    /// <summary>Health of an army in percent.</summary>
    private long ShareLeft(Army army) => army.Squads.Sum(squad => 100L * squad.FigureHealth.Sum()) / army.Squads.Sum(squad =>
    {
        UnitDef unit = campaign.Content.Units[squad.Unit];
        return (long)unit.Figures * Combat.AtLevel(campaign.Content.Rules, unit, unit.Health, squad.Level);
    });

    private bool IsSure(PlayerView view, Army army, GridPoint target)
    {
        Encounter encounter = view.EncounterAt(target, army.Squads, player);
        ulong hash = encounter.Hash();
        if (!_answers.TryGetValue(hash, out bool isSure))
        {
            Forecast forecast = encounter.Foresee(Battle.Attacker, State.Players[player].Lord, view.State.Seed, Encounter.UsualForecast);
            _answers[hash] = isSure = forecast is { Outlook: Outlook.Victory, LordFalls: 0 };
        }

        return isSure;
    }
}
