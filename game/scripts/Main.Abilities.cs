using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <content>What the player hears about the abilities of champions outside of battles.</content>
public partial class Main
{
    /// <summary>
    /// Tells the player once about champions who cast spells in the saved game and have abilities instead now. Otherwise their mana would
    /// be gone without a word.
    /// </summary>
    /// <param name="goOn">What comes after that, or at once if there is nothing to tell.</param>
    private void TellWhoStoppedCasting(Action goOn)
    {
        if (_session.StoppedCasting is not { Count: > 0 } champions)
        {
            goOn();
            return;
        }

        _session.StoppedCasting = [];
        _sounds.Play(SoundCue.Message);
        _dialog.Ask("Your champions", string.Empty, goOn, Widgets.LongText(AboutThoseWhoStopped([.. champions.Select(unit => _session.Content.TitleOf(unit, _session.FactionOf(_session.HumanPlayer))).Distinct()])), ("Continue", goOn));
        _dialog.AnswerByEnter(goOn);
    }

    /// <param name="champions">What they are called.</param>
    internal static string AboutThoseWhoStopped(IReadOnlyList<string> champions) =>
        $"No {EffectText.Listed([.. champions.Select((title, place) => place == 0 ? title : $"no {title}")])} of yours casts spells any more. They have abilities instead, and their cards say which.";
}
