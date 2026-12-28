using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>
/// How champions study at schools. What they can study there says <see cref="CampaignView.StudyAt"/>. They stay with the army at the place
/// and fight with it, and what they have learned stays theirs, whatever becomes of the school.
/// </summary>
public sealed partial class Campaign
{
    private string? Begin(StudySkill order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (ArmyFor(site) is not { } army || army.Squads.Find(squad => squad.Id == order.Squad) is not { } champion)
        {
            return "refusal.not-at-school";
        }

        if (!Content.Skills.TryGetValue(order.Skill, out SkillDef? skill))
        {
            return "refusal.not-taught";
        }

        StudyOffer offer = StudyAt(site, champion, skill);
        if (offer.Refusal is not null)
        {
            return offer.Refusal;
        }

        if (!Pay(site.Owner, offer.Price, at: site, by: army))
        {
            return "refusal.no-gold";
        }

        champion.Study = new Study(site.Id, skill.Id, State.Turn + offer.Turns, offer.Price);
        _events.Add(new StudyBegan(site.Owner, site.Id, champion.Id, skill.Id, champion.Study.Until));
        return null;
    }

    /// <summary>
    /// When a player's turn begins, those know what they were studying whose time is over, and those are on a path who have learned its first
    /// step, before they march and have their mana back.
    /// </summary>
    private void FinishStudies(int player)
    {
        foreach (Squad champion in State.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads))
        {
            if (champion.Study is { } study && study.Until <= State.Turn)
            {
                champion.Study = null;
                if (study.Path is { } path)
                {
                    SetOut(player, champion, study, path);
                }
                else if (study.Skill is { } skill)
                {
                    champion.Studied.Add(skill);
                    _events.Add(new StudyFinished(player, study.Site, champion.Id, skill, RankOf(champion, skill)));
                }
            }
        }
    }

    /// <summary>After everything that happens: nobody goes on studying who is somewhere else now, or whose school belongs to somebody else.</summary>
    private void EndStudies()
    {
        foreach (Army army in State.Armies)
        {
            foreach (Squad champion in army.Squads)
            {
                if (champion.Study is { } study && State.Sites.Find(site => site.Id == study.Site) is var site && (site?.Owner != army.Owner || site.Position != army.Position))
                {
                    EndStudy(army.Owner, champion);
                }
            }
        }
    }

    private void EndStudy(int player, Squad champion)
    {
        if (champion.Study is { } study)
        {
            champion.Study = null;
            _events.Add(study.Path is { } path ? new PathEnded(player, study.Site, champion.Id, path, study.Paid)
                : new StudyEnded(player, study.Site, champion.Id, study.Skill ?? string.Empty, study.Paid));
        }
    }

    /// <summary>At a damaged place nobody teaches either, so it takes as many turns longer as what is being built there.</summary>
    private void LetStudiesStandStill(Site site, int turns)
    {
        foreach (Squad champion in ArmyFor(site)?.Squads ?? [])
        {
            champion.Study = champion.Study is { } study ? study with { Until = study.Until + turns } : null;
        }
    }
}
