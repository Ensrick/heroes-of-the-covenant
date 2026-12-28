using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

// The squads of the selected army: who comes along, and in which order they stand.
public partial class Main
{
    private void ShowSquads()
    {
        int player = _session.HumanPlayer;
        List<Squad> squads = Selected?.Squads ?? [];
        _squads.Show(Selected?.Id ?? -1, [.. squads.Select((squad, number) =>
        {
            UnitDef unit = _session.Content.Units[squad.Unit];
            bool isMarching = !_staying.Contains(squad.Id);
            bool canLearn = !_session.IsOver && _session.View.ChoicesLeft(squad) > 0;
            string? study = squad.Study is { } under ? StudyText.About(_session.View, squad, under) : null;
            string about = SkillText.About(_session.View, squad) + (canLearn ? "\nCan learn a skill: click on the plus" : string.Empty);
            string now = Describe(unit, SquadLeft.Of(squad), player, IsLord(squad, player));
            string hint = Explain(unit, squad.Level, player, _session.View.NeedsOf(player, squad), now, about, squad.Kit, squad.Faith)
                + AbilityText.Tending(_session.View.TendingOf(squad), squad.Mana, _dialog.IsCrowded) + CasterText.Learned(_session.View, squad, _dialog.IsCrowded)

                // What they study is worth more than what a click does, and there is no room for a line of its own.
                + (squads.Count == 1 ? study is null ? string.Empty : $"\n{study}"
                    : _dialog.IsCrowded ? study is null ? $"\nNumber {number + 1}{(isMarching ? " in the army. A click leaves it behind" : ", and stays here. A click takes it along")}, a drag moves it."
                        : $"\n{study}. A click {(isMarching ? "leaves it here" : "takes it along")}, a drag moves it."
                    : (study is null ? isMarching ? "\nA click leaves this squad behind." : "\nStays here when the army marches. A click takes it along."
                        : $"\n{study}. A click {(isMarching ? "leaves this squad here" : "takes it along, and it learns nothing")}.")
                        + $"\nNumber {number + 1} in the army. Drag it to another place, or take it with a right-click.");
            return new ArmyCard(squad.Id, StateOf(squad, player) with { CanLearn = canLearn }, isMarching, hint);
        })]);
    }

    /// <summary>The player gives a squad of the selected army another place in the order.</summary>
    private void Arrange(int squad, int place)
    {
        if (Selected is { } army)
        {
            CommandResult result = _session.Execute(new ArrangeArmy(army.Id, squad, place));
            if (result.IsDone)
            {
                SayWhatShows();
            }
            else
            {
                Say(Text(result.Refusal!));
            }

            // The captains weigh every battle up again, because those who stand first may be others now.
            _world.QueueRedraw();
            RefreshStatus();
        }
    }

    /// <summary>For those who cannot drag a card.</summary>
    /// <param name="squad">Whom the player has taken up with a right-click, or null once they are back where they were.</param>
    private void TellHowToArrange(int? squad)
    {
        if (Selected?.Squads.Find(other => other.Id == squad) is { } taken)
        {
            Say($"{NameOf(taken)}: click on the place in the army where this squad should stand, or right-click to put it back.");
        }
        else
        {
            SayWhatShows();
        }
    }

    /// <summary>Nothing is said about cards any more. A path on show has its words back.</summary>
    private void SayWhatShows()
    {
        Say(string.Empty);
        if (Selected is { } army && _world.Plan is { } plan)
        {
            ShowPath(army, plan.Path.Destination);
        }
    }
}
