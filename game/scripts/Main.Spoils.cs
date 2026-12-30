using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <content>What the player can do with a place that they have just taken: keep it as it is, pillage it or raze it.</content>
public sealed partial class Main
{
    /// <summary>What it is called to leave a place as it is. That is also what Enter and Esc do.</summary>
    private const string Keep = "Keep";

    /// <summary>The window for a place that was taken without a battle. After one, the window about the battle has the same buttons.</summary>
    /// <param name="then">What comes afterwards, or at once if there is nothing to choose.</param>
    private void AskAboutSpoils(CommandResult result, Action then)
    {
        if (TakenIn(result) is not { } site)
        {
            then();
            return;
        }

        string words = string.Join('\n', BattleNews.Taken(_session, result.Events));
        WhenArrived(() =>
        {
            _dialog.Ask(site.Name, words, then, [(Keep, then), .. WaysToSack(result)]);
            _dialog.AnswerByEnter(then);
        });
    }

    /// <summary>A button for each of the ways to get gold out of a place that the player has just taken, with what it costs. None if they have not taken any.</summary>
    private (string Text, Action Pressed)[] WaysToSack(CommandResult result)
    {
        if (TakenIn(result) is not { } site || _session.Content.Rules.Raids is not { } rules)
        {
            return [];
        }

        int gold = _session.View.SpoilsAt(site);
        return
        [
            .. gold > 0 ? [(DeedText.Way("Pillage", gold, rules.PillagedTurns), () => Sack(site, isRazed: false))] : ((string, Action)[])[],
            (DeedText.Way("Raze", gold, rules.RazedTurns), () => Sack(site, isRazed: true)),
        ];
    }

    /// <summary>The place that the player has just taken and can pillage or raze. Null if there is none.</summary>
    private Site? TakenIn(CommandResult result) => result.Events.OfType<SiteTaken>().Where(taken => taken.To == _session.HumanPlayer)
        .Select(taken => _session.View.State.Sites.Single(site => site.Id == taken.Site)).FirstOrDefault(_session.View.CanSack);

    private void Sack(Site site, bool isRazed)
    {
        CommandResult result = _session.Execute(new SackPlace(site.Id, isRazed));
        string says = result.Events.OfType<PlaceSacked>().SingleOrDefault() is { } sacked ? DeedText.Report(sacked, site.Name) : Text(result.Refusal!);
        GoOn();
        Say(says);
    }
}
