using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

// How the player decides what a champion learns who has gained a level. Nothing ever waits for that.
public partial class Main
{
    /// <summary>On a screen lower than this, which it is with the largest text, the panel of an army with two rows of squads needs all the room it can get.</summary>
    private const float RoomForSkills = 500;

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
            .. _session.Content.Skills.Values.Where(skill => !skill.SchoolOnly).OrderBy(skill => skill.Name, NameOrder.Instance).GroupBy(skill => skill.IsForBattle)
                .OrderByDescending(group => group.Key).Select(group => (Choice[])[.. group.Select(Offer)]),
        ];
        _dialog.Ask(
            $"{NameOf(champion)}, level {champion.Level}: choose a skill",
            (columns.Length == 2 ? "On the left for battle, on the right for the way. " : string.Empty) + "Of each, only the best in an army counts. A choice is for good."
                + (left > 1 ? $" You can choose {(left == 2 ? "twice" : $"{left} times")}." : string.Empty),
            Nothing,
            columns,
            ("Later", Nothing));

        // What brings this army nothing is less bright. A click still works, because the champion may join another one later.
        Choice Offer(SkillDef skill)
        {
            string text = SkillText.Offer(view, army, champion, skill, out bool helps);
            bool canLearn = view.RankOf(champion, skill.Id) < view.HighestRankOf(champion, skill.Id);
            return new Choice(
                text,
                canLearn ? () => Learn(champion, skill) : null,
                SkillText.Explain(view, champion, skill),
                Look: canLearn ? ChoiceState.NotNow : ChoiceState.Done,
                KeepsLook: !helps);
        }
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

    /// <summary>What the champions of the army on show know, below its numbers.</summary>
    private void ShowSkills(IReadOnlyCollection<Squad> squads)
    {
        string skills = SkillText.Listed(_session.View, squads);
        _skills.Text = skills.Length > 0 ? $"Skills: {skills}" : string.Empty;
        _skills.TooltipText = string.Join('\n', SkillText.Explain(_session.View, _session.HumanPlayer, squads));
        FitSkills();
    }

    /// <summary>Where that line would leave no room for the list at the left, the name of the army tells it to the mouse instead.</summary>
    private void FitSkills()
    {
        bool isCrowded = _squads.Cards.Count() > ArmyCards.InSight / 2 && GetViewport().GetVisibleRect().Size.Y < RoomForSkills;
        _skills.Visible = _skills.Text.Length > 0 && !isCrowded;
        _details.TooltipText = _skills.Text.Length > 0 && isCrowded ? $"{_skills.Text}\n{_skills.TooltipText}" : string.Empty;
    }

    /// <summary>What a squad of the player is called.</summary>
    private string NameOf(Squad squad) => _session.View.TitleOf(squad, _session.HumanPlayer);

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
