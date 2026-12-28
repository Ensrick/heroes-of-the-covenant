using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>What the school of a place can do for one champion about one skill.</summary>
/// <param name="Rank">The rank that they would know then.</param>
/// <param name="Price">Gold that it costs, also if there is not enough of it. 0 where nobody can study it.</param>
/// <param name="Turns">How long it takes. 0 where nobody can study it.</param>
/// <param name="Refusal">Why they cannot, as the key of a text. Null if they can. It says nothing about gold.</param>
public sealed record StudyOffer(SkillDef Skill, int Rank, int Price, int Turns, string? Refusal);

/// <content>What a champion can study at a place, for how much, and why not. The rules, the windows, the list, reports and the computer all ask here.</content>
public partial class CampaignView
{
    /// <summary>Whether any school stands at a place, whoever it is for.</summary>
    public bool HasSchool(Site site) => site.Buildings.Exists(building => Content.Buildings[building].IsSchool);

    /// <summary>What the school of a guild teaches at a place, sorted by id. Nothing where it has none.</summary>
    /// <param name="guild">Id of the district.</param>
    public IReadOnlyList<SkillDef> TaughtAt(Site site, string? guild) => Content.TaughtBy(SchoolOf(site, guild));

    /// <summary>The champions of the owner who stand at a place and whose guild has a school there, or the one of their path, in the order of the army.</summary>
    public IReadOnlyList<Squad> StudentsAt(Site site) => !HasSchool(site) ? []
        : [.. (ArmyFor(site)?.Squads ?? []).Where(squad => GuildsOf(squad).Any(guild => SchoolOf(site, guild).Any()))];

    /// <summary>All that the schools of their guild and of their path teach at a place, with whether a champion can study it. Sorted by the id of the skill.</summary>
    public IReadOnlyList<StudyOffer> StudiesAt(Site site, Squad champion) =>
    [
        .. Content.TaughtBy(GuildsOf(champion).SelectMany(guild => SchoolOf(site, guild))).Select(skill => StudyAt(site, champion, skill)),
    ];

    /// <summary>
    /// The one answer to what a champion can study at a place, for how much, and why not. They only study at the school of their own guild, or of
    /// the one that their path opens to them, one thing at a time, and no rank that they have already, or that this school cannot teach.
    /// </summary>
    public StudyOffer StudyAt(Site site, Squad champion, SkillDef skill)
    {
        BuildingDef[] school = SchoolFor(site, champion, skill);
        int rank = RankOf(champion, skill.Id);
        int highest = champion.Specialization == skill.Id || Array.Exists(school, building => building.Masters) ? Content.Rules.Skills.OwnRanks : Content.Rules.Skills.Ranks;
        string? refusal = Content.Units[champion.Unit].Role != UnitRole.Champion ? "refusal.cannot-learn"
            : school.Length == 0 ? "refusal.no-school"
            : !Array.Exists(school, building => building.Studies?.Contains(skill.Id) == true) ? "refusal.not-taught"
            : ArmyFor(site)?.Squads.Exists(squad => squad.Id == champion.Id) != true ? "refusal.not-at-school"
            : site.IsResting ? "refusal.damaged"
            : champion.Study is not null ? "refusal.studying"
            : rank >= Content.Rules.Skills.OwnRanks ? "refusal.nothing-more"
            : rank >= highest ? "refusal.needs-masters"
            : null;
        return refusal is not null ? new StudyOffer(skill, Math.Min(rank + 1, highest), 0, 0, refusal)
            : new StudyOffer(skill, rank + 1, PriceOfStudy(champion, skill), Content.Rules.Studies.Turns, null);
    }

    /// <summary>Gold for the next rank of a skill for a champion, wherever they study it. The more they have studied before, the more it is.</summary>
    public int PriceOfStudy(Squad champion, SkillDef skill) =>
        (RankOf(champion, skill.Id) == 0 ? Content.Rules.Studies.First : Content.Rules.Studies.Next) + (Content.Rules.Studies.More * champion.Studied.Count);

    /// <summary>Whether a champion can begin to study anything at the place where they stand, if there is the gold for it.</summary>
    public bool CanStudyAt(Site site, Squad champion) => StudiesAt(site, champion).Any(offer => offer.Refusal is null);

    /// <summary>Those of an army who go when it marches off, unless somebody says otherwise: everybody who is not studying.</summary>
    public static IReadOnlyList<Squad> FreeToMarch(Army army) => army.Squads.Exists(squad => squad.Study is not null) ? [.. army.Squads.Where(squad => squad.Study is null)] : army.Squads;

    /// <summary>Of the schools at a place that take a champion in, the one that teaches a skill, and of two of those the one with masters. The first one if none does.</summary>
    public BuildingDef[] SchoolFor(Site site, Squad champion, SkillDef skill) =>
        GuildsOf(champion).Select(guild => SchoolOf(site, guild).ToArray()).Where(school => school.Length > 0)
            .OrderByDescending(school => Array.Exists(school, building => building.Studies?.Contains(skill.Id) == true))
            .ThenByDescending(school => Array.Exists(school, building => building.Masters)).FirstOrDefault() ?? [];

    private IEnumerable<BuildingDef> SchoolOf(Site site, string? guild) =>
        guild is null ? [] : site.Buildings.Select(building => Content.Buildings[building]).Where(building => building.IsSchool && building.District == guild);
}
