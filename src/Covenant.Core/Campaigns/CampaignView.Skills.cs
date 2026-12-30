using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>What champions know, and what that and their artifacts do for an army.</content>
public partial class CampaignView
{
    /// <summary>
    /// Everything that helps an army of these squads: what its champions carry, and every rank of what they know. Of each skill
    /// only the best among them counts.
    /// </summary>
    public IReadOnlyList<IBenefit> BenefitsOf(IReadOnlyCollection<Squad> squads) =>
        [.. ArtifactsOf(squads), .. SkillsOf(squads).SelectMany(known => Enumerable.Repeat<IBenefit>(known.Skill, known.Rank))];

    /// <summary>The skills of the champions among these squads, each once, with the best of those who know it. Sorted by id.</summary>
    public IReadOnlyList<KnownSkill> SkillsOf(IReadOnlyCollection<Squad> squads)
    {
        // Hardly any army has somebody like that, and somebody asks about all of them after every step of anybody.
        if (!squads.Any(IsSkilled))
        {
            return [];
        }

        Squad[] skilled = [.. squads.Where(IsSkilled)];
        return
        [
            .. skilled.SelectMany(squad => (squad.Studied.Count == 0 ? squad.Skills : squad.Skills.Concat(squad.Studied)).Append(squad.Specialization).OfType<string>()).Distinct().Order(StringComparer.Ordinal)
                .Select(id => (Id: id, Best: skilled.MaxBy(squad => RankOf(squad, id))!))
                .Select(known => new KnownSkill(Content.Skills[known.Id], RankOf(known.Best, known.Id), known.Best.Id)),
        ];

        static bool IsSkilled(Squad squad) => squad.Specialization is not null || squad.Skills.Count > 0 || squad.Studied.Count > 0;
    }

    /// <summary>
    /// How well somebody knows a skill, 0 for whoever does not. What they have studied adds to what they have chosen and to what is their own.
    /// </summary>
    public int RankOf(Squad champion, string skill)
    {
        SkillRules rules = Content.Rules.Skills;
        (int chosen, int studied) = (TimesIn(champion.Skills, skill), TimesIn(champion.Studied, skill));
        return Math.Min(rules.OwnRanks, (champion.Specialization == skill ? chosen + 1 : Math.Min(rules.Ranks, chosen)) + studied);

        // Every estimate of a strength asks for this many times over, so it leaves nothing behind that has to be cleared away.
        static int TimesIn(List<string> known, string skill)
        {
            int times = 0;
            foreach (string learned in known)
            {
                times += learned == skill ? 1 : 0;
            }

            return times;
        }
    }

    /// <summary>
    /// How well somebody can know a skill by what they choose at new levels. Only at the best schools does anybody go further with a skill that
    /// is not their own, and whoever has done so knows all of it.
    /// </summary>
    public int HighestRankOf(Squad champion, string skill) =>
        champion.Specialization == skill ? Content.Rules.Skills.OwnRanks : Math.Max(Content.Rules.Skills.Ranks, RankOf(champion, skill));

    /// <summary>
    /// How many skills a champion can choose right now: one for every level after the first, less those that they have chosen
    /// already. There can be more levels than there is to learn. What they study takes no choice away, as long as something is left.
    /// </summary>
    public int ChoicesLeft(Squad squad)
    {
        int gained = squad.Level - 1 - squad.Skills.Count;
        return gained <= 0 || Content.Units[squad.Unit].Role != UnitRole.Champion ? 0
            : Math.Min(gained, Content.Skills.Values.Sum(skill => RanksLeft(squad, skill)));
    }

    /// <summary>
    /// What there is to choose from for a champion: every skill of which they do not know all ranks yet, but for those that only schools teach.
    /// Sorted by id.
    /// </summary>
    public IReadOnlyList<SkillDef> LearnableBy(Squad champion) =>
        [.. Content.Skills.Values.Where(skill => RanksLeft(champion, skill) > 0).OrderBy(skill => skill.Id, StringComparer.Ordinal)];

    /// <summary>How many ranks of a skill a champion can still choose. One that they are studying is as good as learned, or they would have paid for nothing.</summary>
    private int RanksLeft(Squad champion, SkillDef skill) => skill.SchoolOnly ? 0
        : Math.Max(0, HighestRankOf(champion, skill.Id) - RankOf(champion, skill.Id) - (champion.Study?.Skill == skill.Id ? 1 : 0));
}

/// <param name="Champion">Id of the squad that knows it best, the first one of those who know it equally well.</param>
public sealed record KnownSkill(SkillDef Skill, int Rank, int Champion);
