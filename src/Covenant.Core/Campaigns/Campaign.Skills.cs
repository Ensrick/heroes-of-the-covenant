using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What champions learn, and what each of them is best at.</summary>
public sealed partial class Campaign
{
    /// <summary>
    /// Gives every champion of a player the specialization that is their own, if they have none yet. It is drawn among the skills
    /// that the fewest other champions of that player have as theirs, so those of one side differ as long as they can. It only
    /// depends on the world and on who joined before, so loading a game changes nothing.
    /// </summary>
    /// <remarks>It comes after everything that happens, and after loading a game that is older than skills. Otherwise it does nothing.</remarks>
    public void NameSpecializations()
    {
        string[] skills = [.. Content.Skills.Keys.Order(StringComparer.Ordinal)];
        for (int player = 0; player < (skills.Length == 0 ? 0 : State.Players.Count); player++)
        {
            IReadOnlyList<Squad> champions = ChampionsOf(player);
            foreach (Squad champion in champions.Where(champion => champion.Specialization is null).OrderBy(champion => champion.Id))
            {
                IGrouping<int, string> rarest = skills.GroupBy(skill => champions.Count(other => other.Specialization == skill)).MinBy(group => group.Key)!;
                string[] lots = [.. rarest];
                champion.Specialization = lots[Rng.ForPurpose(State.Seed, "specialization", champion.Id).Next(lots.Length)];
            }
        }
    }

    /// <summary>
    /// The armies of whoever moves first get what their champions do for a march. Everybody else gets it when their turn begins.
    /// Only a new campaign needs this.
    /// </summary>
    public void SetOut()
    {
        foreach (Army army in State.Armies.Where(army => army.Owner == State.ActivePlayer))
        {
            int gained = BenefitsOf(army.Squads).Sum(benefit => benefit.March);
            army.Squads.ForEach(squad => squad.Movement += gained);
        }
    }

    private string? Learn(LearnSkill order)
    {
        if (State.ActivePlayer == Player.Nobody || ChampionsOf(State.ActivePlayer).FirstOrDefault(squad => squad.Id == order.Squad) is not { } champion)
        {
            return "refusal.cannot-learn";
        }

        if (ChoicesLeft(champion) == 0 || LearnableBy(champion).All(skill => skill.Id != order.Skill))
        {
            return "refusal.nothing-to-learn";
        }

        champion.Skills.Add(order.Skill);
        _events.Add(new SkillLearned(State.ActivePlayer, champion.Id, order.Skill, RankOf(champion, order.Skill)));
        return null;
    }
}
