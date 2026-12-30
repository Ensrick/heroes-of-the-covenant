using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <content>What the player does with castles and their lords: they improve their own, and fetch what a lord owes them.</content>
public partial class Main
{
    private Button _improve = null!;

    /// <summary>Whether an army has come as close as it gets to a castle that it cannot enter.</summary>
    private bool IsAtGate(Army army, GridPoint tile) => StandsAtGate(army, tile)
        || (_session.View.SiteAt(tile) is { } castle && _session.View.IsAtPeace(castle) && _session.View.Map.Grid.AreAdjacent(army.Position, castle.Position));

    /// <summary>The button below the panel of a castle of the player. Nobody enters it like a town, so it says itself how far the work is.</summary>
    private void DressImprove(Site site, bool isOurs)
    {
        PlayerView view = _session.View;
        _improve.Visible = isOurs && view.PlaceOf(site).Kind == PlaceKind.Castle && view.GrowthOf(site) is not null;
        if (_improve.Visible)
        {
            _improve.Text = CampaignView.GrowingAt(site) is { } work ? $"Improving: {ConstructionText.Left(view.TurnsLeft(work))}" : "Improve";
            _improve.TooltipText = CampaignView.GrowingAt(site) is null ? CastleText.Improvement(view, site) : "A click asks whether to call it off.";
        }
    }

    private void AskToImprove()
    {
        PlayerView view = _session.View;
        if (Place is not { } castle || view.GrowthOf(castle) is not { } growth)
        {
            return;
        }

        if (CampaignView.GrowingAt(castle) is { } work)
        {
            AskToCallOff(castle, work);
            return;
        }

        int gold = view.State.Players[_session.HumanPlayer].Gold;
        if (gold < growth.Price)
        {
            Say($"That costs {EffectText.Gold(growth.Price)} gold, and you have {EffectText.Gold(gold)}.");
            return;
        }

        Action improve = () => Improve(castle);
        _dialog.Ask($"Improve {castle.Name}?", CastleText.Improvement(view, castle), Nothing, ($"Improve: {EffectText.Gold(growth.Price)} gold", improve), ("Not now", Nothing));
        _dialog.AnswerByEnter(improve);
    }

    private void Improve(Site castle)
    {
        CommandResult result = _session.Execute(new GrowSettlement(castle.Id));
        Say(result.IsDone ? $"{castle.Name} is being improved, {ConstructionText.Left(_session.View.GrowthOf(castle)!.Turns)}." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    /// <summary>The window in which a lord thanks an army that has come to their castle. What the player has got is theirs already.</summary>
    /// <param name="then">What comes afterwards, or at once if nobody thanks them.</param>
    private void HearThanks(CommandResult result, Action then)
    {
        LordRewarded[] rewards = [.. RewardsIn(result)];
        if (rewards.Length == 0)
        {
            then();
            return;
        }

        string castle = _session.View.State.Sites.Single(site => site.Id == rewards[0].Castle).Name;
        WhenArrived(() =>
        {
            _dialog.Ask($"A reward: {castle}", string.Join('\n', rewards.Select(reward => CastleText.Thanks(_session.View, reward))), then, Above([.. PickersOf(result)]), ("Continue", then));
            _dialog.AnswerByEnter(then);
        });
    }

    private IEnumerable<LordRewarded> RewardsIn(CommandResult result) => result.Events.OfType<LordRewarded>().Where(reward => reward.Player == _session.HumanPlayer);

    /// <summary>One line for every castle whose lord owes the player something.</summary>
    private IEnumerable<TurnRow> RewardsWaiting() => _session.View.RewardsFor(_session.HumanPlayer).Select(reward => reward.Castle).DistinctBy(castle => castle.Id)
        .Select(castle => new TurnRow(TurnRowKind.Goal, $"A reward waits: {castle.Name}", $"{CastleText.Rewards(_session.View, castle)}\nA click shows the castle.", () => ShowPlace(castle)));
}
