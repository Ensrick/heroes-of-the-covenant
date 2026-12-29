using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Says in words what champions study at the schools of a town, for how long and for how much.</summary>
internal static class StudyText
{
    /// <summary>The button that opens their window: only where champions learn skills or paths, and locked while nobody is there who could.</summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        button.Visible = isOurs && (campaign.HasSchool(site) || campaign.HasPaths(site));
        if (button.Visible)
        {
            button.Disabled = LearnersAt(campaign, site).Count == 0;
            button.TooltipText = $"{(button.Disabled ? "Nobody is here who could study." : "Your champions can study here.")}\n{string.Join('\n', Schools(campaign, site))}";
        }
    }

    /// <summary>Those who could study something at a place or take a path there, in the order of the army.</summary>
    public static IReadOnlyList<Squad> LearnersAt(PlayerView campaign, Site site)
    {
        IReadOnlyList<Squad> students = campaign.StudentsAt(site);
        IReadOnlyList<Squad> choosers = campaign.ChoosersAt(site);
        return choosers.Count == 0 ? students : [.. (campaign.ArmyFor(site)?.Squads ?? []).Where(squad => students.Contains(squad) || choosers.Contains(squad))];
    }

    /// <summary>Above everything else in the window: what the player has, what the champion studies already, and what it means to stay for it.</summary>
    public static string Introduce(PlayerView campaign, Site site, Squad champion) =>
        $"You have {EffectText.Gold(campaign.State.Players[site.Owner].Gold)} gold. "
            + (champion.Study is { } study ? $"They study {Of(campaign, champion, study)}. " : string.Empty)
            + "Whoever studies stays and defends the town. The gold is lost if they march too early, or if the town falls.";

    /// <summary>What a school offers a champion, as it stands on a button: what it is, whom it helps, and the price or why not.</summary>
    /// <param name="helps">Whether anybody in this army would gain something then.</param>
    public static string Offer(PlayerView campaign, Site site, Army army, Squad champion, StudyOffer offer, out bool helps)
    {
        helps = false;
        SkillDef skill = offer.Skill;
        string known = $"{skill.Name} {campaign.RankOf(champion, skill.Id)}";
        return offer.Refusal switch
        {
            "refusal.nothing-more" => $"{known}\nnothing more to learn",
            "refusal.needs-masters" => $"{known}\n{Masters(campaign, site, champion, skill)}",
            "refusal.studying" when champion.Study is { } study && study.Skill == skill.Id => $"{skill.Name} {offer.Rank}\nuntil turn {study.Until}",
            _ => SkillText.Offer(campaign, army, champion, skill, out helps, highest: offer.Rank)
                + (offer.Refusal is null ? $"\n{EffectText.Gold(offer.Price)} gold, {ConstructionText.Turns(offer.Turns)}" : string.Empty),
        };
    }

    /// <summary>What a champion studies and until when, for their card. It stands where the line says otherwise that they come along.</summary>
    public static string About(PlayerView campaign, Squad champion, Study study) => $"Studies {Of(campaign, champion, study)}";

    /// <summary>What is lost if these squads march now, one sentence for each of them who studies.</summary>
    public static string Lost(PlayerView campaign, IEnumerable<Squad> marching) => string.Join(' ', marching.Where(squad => squad.Study is not null).Select(squad =>
        $"Your {campaign.TitleOf(squad, campaign.Viewer)} studies {Of(campaign, squad, squad.Study!)}. Whoever marches learns nothing, and {EffectText.Gold(squad.Study!.Paid)} gold is lost."));

    /// <summary>The short line about a building where champions study.</summary>
    public static string Teaches(GameContent content, BuildingDef building)
    {
        string[] lines =
        [
            building.Studies is { Count: > 0 } ? $"Teaches champions {Names(content, building.Studies)}" : string.Empty,
            building.Masters ? $"Teaches its skills up to rank {content.Rules.Skills.OwnRanks}" : string.Empty,
        ];
        return string.Join('\n', lines.Where(line => line.Length > 0));
    }

    /// <summary>The same with all details.</summary>
    public static string About(GameContent content, BuildingDef building)
    {
        StudyRules rules = content.Rules.Studies;
        return (building.Studies is { Count: > 0 } ? $"Champions of this guild can study {Names(content, building.Studies)} here" : "Champions of this guild can study here")
            + $", up to rank {(building.Masters ? content.Rules.Skills.OwnRanks : content.Rules.Skills.Ranks)}.\n"
            + $"Each rank takes {ConstructionText.Turns(rules.Turns)} and at least {EffectText.Gold(Math.Min(rules.First, rules.Next))} gold, and more for whoever has studied before";
    }

    /// <summary>What there is to study at a place, one line for each guild with a school there, and which paths begin there.</summary>
    private static IEnumerable<string> Schools(PlayerView campaign, Site site) => [.. Lessons(campaign, site), .. Paths(campaign, site)];

    private static IEnumerable<string> Paths(PlayerView campaign, Site site) =>
        site.Buildings.SelectMany(building => campaign.Content.Buildings[building].Paths ?? []).Where(lesson => lesson.Step == 1)
            .Select(lesson => campaign.Content.Paths[lesson.Path].Name).ToArray() is { Length: > 0 } names ? [$"Paths: {string.Join(", ", names)}"] : [];

    private static IEnumerable<string> Lessons(PlayerView campaign, Site site) => site.Buildings.Select(building => campaign.Content.Buildings[building])
        .Where(building => building.IsSchool).Select(building => building.District).Distinct()
        .Select(guild => $"{campaign.Content.Districts[guild].Name}: {EffectText.Listed([.. campaign.TaughtAt(site, guild).Select(skill => skill.Name)])}");

    /// <summary>What the last rank waits for.</summary>
    private static string Masters(PlayerView campaign, Site site, Squad champion, SkillDef skill)
    {
        string? guild = campaign.SchoolFor(site, champion, skill).FirstOrDefault()?.District;
        return campaign.BuildingsFor(site).Where(building => building.Masters && building.District == guild).MinBy(building => building.Tier) is { } masters
            ? $"needs {masters.Name}" : "nothing more to learn here";
    }

    /// <summary>Like "Fighting 2 until turn 14", or the name of a path.</summary>
    private static string Of(PlayerView campaign, Squad champion, Study study) =>
        $"{(study.Skill is { } skill ? $"{campaign.Content.Skills[skill].Name} {campaign.RankOf(champion, skill) + 1}" : campaign.Content.Paths[study.Path!].Name)} until turn {study.Until}";

    private static string Names(GameContent content, IEnumerable<string> skills) => EffectText.Listed([.. skills.Select(skill => content.Skills[skill].Name)]);
}
