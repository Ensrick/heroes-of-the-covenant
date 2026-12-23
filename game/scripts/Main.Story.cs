using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// What is left of a game: its journal, its last window, and a look back at the world.
public partial class Main
{
    /// <summary>The widest page that is still easy to read.</summary>
    private const float WidestPage = 680;

    /// <summary>Whether the player has seen the end of this game. The second time it makes no sound.</summary>
    private bool _knowsTheEnd;

    /// <param name="back">What comes after reading it, unless the player goes to a place in it.</param>
    private void ShowJournal(Action back)
    {
        JournalPage page = new(_session, _session.Journal.Where(entry => entry.Text.Length > 0), GoThere, Math.Min(WidestPage, GetViewport().GetVisibleRect().Size.X - 80));
        _dialog.Ask("Journal", string.Empty, back, Widgets.Scroll(page), ("Back", back));

        void GoThere(GridPoint place)
        {
            _dialog.Hide();
            if (_session.IsOver)
            {
                SeeTheWorld();
            }
            else if (_townScreen.Town is not null)
            {
                LeaveTown();
            }

            _world.Show(place);
        }
    }

    private void ShowEnd()
    {
        CampaignState state = _session.View.State;
        Player human = state.Players[_session.HumanPlayer];
        bool isWon = state.Winner == _session.HumanPlayer;
        bool isByPlan = state.Events.Exists(planned => planned.Then.Ending != EventEnding.None && human.Journal.Exists(entry => entry.Event == planned.Id));
        string fate = isByPlan ? "You have missed the goal of this map." : "You have neither an army nor a town whose people join you.";
        (string title, string text) = state.Winner switch
        {
            null => ("You have lost", $"{fate} Your rivals fight on."),
            Player.Nobody => ("Nobody has won", "The last armies destroyed each other."),
            { } when isWon => ("You have won", isByPlan ? "You have reached the goal of this map." : "None of your rivals is left. The world is yours."),
            { } winner when human.IsDefeated => ("You have lost", $"{fate} {_session.NameOf(winner)} rules."),
            { } winner => ("You have lost", $"{_session.NameOf(winner)} has reached the goal of this map first."),
        };

        // Whoever missed a goal, or was not the first to reach it, could still have had everything else.
        ChronicleEntry? decided = isByPlan || !human.IsDefeated ? null : human.Chronicle.WhatDecidedTheLoss();
        if (!_knowsTheEnd)
        {
            _knowsTheEnd = true;

            // Nobody moves any more.
            Say(string.Empty);
            PlayResult(isWon ? SoundCue.Victory : SoundCue.Defeat);
            _session.DeleteAutoSave();
        }

        int? ruler = state.Winner switch
        {
            Player.Nobody => null,
            { } winner => winner,
            _ => state.Players.FindIndex(player => !player.IsDefeated) is >= 0 and int standing ? standing : null,
        };
        EndPicture picture = new(_session.Content, state.Players, ruler, isBright: isWon);
        _dialog.Ask(
            title,
            decided is null ? text : $"{text}\nIt was decided on turn {decided.Turn}: {ChronicleText.Sum(_session, decided)}",
            null,
            Widgets.Scroll(new EndPage(_session, picture, decided, GetViewport().GetVisibleRect().Size)),
            [
                .. BackToTheEditor,
                ("New game", () => NewGame(GoOn)),
                ("Load (F9)", Load),
                ("Journal", () => ShowJournal(ShowEnd)),
                ("See the world", SeeTheWorld),
                (Dialog.Quit, Quit),
            ]);
        _dialog.AnswerSideBySide();
    }

    /// <summary>
    /// The player looks at the world once more, now without anything hidden. Nothing can be done there but going back to the end,
    /// with the button that ended the turns before.
    /// </summary>
    private void SeeTheWorld()
    {
        // A goal can be reached in a town.
        if (_townScreen.Town is not null)
        {
            LeaveTown();
        }

        _session.Reveal();
        Say("This is the whole world, as it was at the end.");
        RefreshWorld();
    }
}
