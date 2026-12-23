using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

// How the player decides what a champion learns who has gained a level. Nothing ever waits for that.
public partial class Main
{
    /// <summary>One line in the list at the left as long as somebody can learn something. It stays there from turn to turn.</summary>
    private IEnumerable<TurnRow> Lessons()
    {
        Squad[] learners = [.. Learners()];
        if (learners.Length > 0)
        {
            yield return new TurnRow(
                TurnRowKind.Skill,
                learners.Length == 1 ? $"Choose a skill: {NameOf(learners[0])}" : $"Choose skills: {learners.Length} champions",
                "They have gained a level. It can wait as long as you like.",
                () => AskWhatToLearn(learners[0].Id));
        }
    }

    /// <summary>The champions of the player who can learn something, those in the army on show first.</summary>
    private IEnumerable<Squad> Learners() => _session.View.ChampionsOf(_session.HumanPlayer).Where(squad => _session.View.ChoicesLeft(squad) > 0)
        .OrderBy(squad => Selected?.Squads.Exists(other => other.Id == squad.Id) != true);

    /// <param name="squad">Id of the champion.</param>
    private void AskWhatToLearn(int squad)
    {
        if (_isWatching || _session.IsOver || Learners().FirstOrDefault(learner => learner.Id == squad) is not { } champion)
        {
            return;
        }

        // Behind the window stands the army that it is about.
        Army army = _session.HumanArmies.Single(army => army.Squads.Exists(other => other.Id == squad));
        if (army.Id != Selected?.Id)
        {
            ShowArmy(army);
        }

        PlayerView view = _session.View;
        int left = view.ChoicesLeft(champion);
        IReadOnlyList<Choice>[] columns =
        [
            .. _session.Content.Skills.Values.OrderBy(skill => skill.Name, StringComparer.Ordinal).GroupBy(skill => skill.IsForBattle)
                .OrderByDescending(group => group.Key).Select(group => (Choice[])[.. group.Select(Offer)]),
        ];
        _dialog.Ask(
            $"{NameOf(champion)}, level {champion.Level}: choose a skill",
            (columns.Length == 2 ? "Those on the left help in battle, those on the right on the way. " : string.Empty) + "Of each skill, only the best in an army counts."
                + (left > 1 ? $" You can choose {left} times." : string.Empty),
            Nothing,
            columns,
            ("Later", Nothing));

        Choice Offer(SkillDef skill) => new(
            SkillText.Offer(view, army, champion, skill),
            view.RankOf(champion, skill.Id) < view.HighestRankOf(champion, skill.Id) ? () => Learn(champion, skill) : null,
            SkillText.Explain(view, champion, skill),
            Look: ChoiceState.Done);
    }

    /// <summary>Whoever else can learn something comes next, because the player has just begun to think about that.</summary>
    private void Learn(Squad champion, SkillDef skill)
    {
        CommandResult result = _session.Execute(new LearnSkill(champion.Id, skill.Id));
        RefreshWorld();
        Say(result.Events.OfType<SkillLearned>().FirstOrDefault() is { } learned ? $"Your {NameOf(champion)} knows {skill.Name} {learned.Rank} now." : Text(result.Refusal!));
        if (_session.HasNews || _session.IsOver)
        {
            SeeWhatHappened();
        }
        else if (result.IsDone && (Learners().FirstOrDefault(learner => learner.Id == champion.Id) ?? Learners().FirstOrDefault()) is { } next)
        {
            AskWhatToLearn(next.Id);
        }
    }

    private string NameOf(Squad squad) => _session.Content.Units[squad.Unit].Name;

    /// <summary>What a champion of the player who has just joined is best at, to go on after their name. Empty for everybody else.</summary>
    /// <param name="squad">Id of the squad.</param>
    private string OwnSkillOf(int squad) => _session.View.ChampionsOf(_session.HumanPlayer).FirstOrDefault(champion => champion.Id == squad)?.Specialization is { } skill
        ? $" Specialization: {_session.Content.Skills[skill].Name}." : string.Empty;

    /// <summary>Which of the champions who have fought in the last battle can learn something since then. Empty if nobody can.</summary>
    private string DescribeLearners()
    {
        string[] names =
        [
            .. Learners().Where(learner => _fighters[0].Squads.Any(fighter => fighter.Before.Squad == learner.Id && fighter.Before.Level < learner.Level)).Select(NameOf),
        ];
        return names.Length == 0 ? string.Empty : $"Your {EffectText.Listed(names)} can learn a skill.";
    }
}
