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
        Squad[] skilled = [.. squads.Where(squad => squad.Specialization is not null || squad.Skills.Count > 0)];
        return skilled.Length == 0 ? []
            : [.. skilled.SelectMany(squad => squad.Skills.Append(squad.Specialization).OfType<string>()).Distinct().Order(StringComparer.Ordinal)
                .Select(id => (Id: id, Best: skilled.MaxBy(squad => RankOf(squad, id))!))
                .Select(known => new KnownSkill(Content.Skills[known.Id], RankOf(known.Best, known.Id), known.Best.Id))];
    }

    /// <summary>How well somebody knows a skill. 0 for whoever does not.</summary>
    public int RankOf(Squad champion, string skill) =>
        Math.Min(HighestRankOf(champion, skill), champion.Skills.Count(learned => learned == skill) + (champion.Specialization == skill ? 1 : 0));

    /// <summary>How well somebody can know a skill one day.</summary>
    public int HighestRankOf(Squad champion, string skill) => champion.Specialization == skill ? Content.Rules.Skills.OwnRanks : Content.Rules.Skills.Ranks;

    /// <summary>
    /// How many skills a champion can choose right now: one for every level after the first, less those that they have chosen
    /// already. There can be more levels than there is to learn.
    /// </summary>
    public int ChoicesLeft(Squad squad)
    {
        int gained = squad.Level - 1 - squad.Skills.Count;
        return gained <= 0 || Content.Units[squad.Unit].Role != UnitRole.Champion ? 0
            : Math.Min(gained, Content.Skills.Keys.Sum(skill => HighestRankOf(squad, skill) - RankOf(squad, skill)));
    }

    /// <summary>What there is to choose from for a champion: every skill of which they do not know all ranks yet. Sorted by id.</summary>
    public IReadOnlyList<SkillDef> LearnableBy(Squad champion) =>
        [.. Content.Skills.Values.Where(skill => RankOf(champion, skill.Id) < HighestRankOf(champion, skill.Id)).OrderBy(skill => skill.Id, StringComparer.Ordinal)];
}

/// <param name="Champion">Id of the squad that knows it best, the first one of those who know it equally well.</param>
public sealed record KnownSkill(SkillDef Skill, int Rank, int Champion);
