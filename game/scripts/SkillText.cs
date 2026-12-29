using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Game;

/// <summary>Says in words what champions know, and what they could learn next.</summary>
internal static class SkillText
{
    /// <summary>What a skill says that only counts for squads of a kind that the army does not have.</summary>
    private const string Nobody = "for nobody in this army";

    /// <summary>Like "Archery 2, Logistics 1". Empty when nobody among them knows anything.</summary>
    public static string Listed(CampaignView campaign, IReadOnlyCollection<Squad> squads) =>
        string.Join(", ", campaign.SkillsOf(squads).Select(known => $"{known.Skill.Name} {known.Rank}"));

    /// <summary>
    /// What a champion knows and what they are best at, and how they learn more, on one line, because their explanation is as high as a small
    /// screen. Empty for everybody else.
    /// </summary>
    /// <param name="canLearn">Whether they can choose something now.</param>
    public static string About(CampaignView campaign, Squad squad, bool canLearn = false)
    {
        string[] known = [.. campaign.SkillsOf([squad]).Select(known => $"{known.Skill.Name} {known.Rank}{(known.Skill.Id == squad.Specialization ? " (specialization)" : string.Empty)}")];
        return known.Length > 0 ? $"Skills: {string.Join(", ", known)}{(canLearn ? ". Can learn one more: click on the plus" : string.Empty)}"
            : canLearn ? "Can learn a skill: click on the plus" : string.Empty;
    }

    /// <summary>What the skills of an army do, one line each. What helps champions alone has a line for each of them who knows it.</summary>
    /// <param name="owner">Whom they follow.</param>
    public static IEnumerable<string> Explain(CampaignView campaign, int owner, IReadOnlyCollection<Squad> squads) =>
        from known in campaign.SkillsOf(squads)
        from champion in squads
        where known.Skill.HelpsAlone ? campaign.RankOf(champion, known.Skill.Id) > 0 : champion.Id == known.Champion
        let rank = campaign.RankOf(champion, known.Skill.Id)
        select $"{known.Skill.Name} {rank} ({campaign.TitleOf(champion, owner)}): {EffectText.EffectOf(known.Skill, rank, " for them alone")}";

    /// <summary>
    /// The next rank of a skill, as it stands on a button: its name, what it adds, and for whom or instead of what. If somebody
    /// else in the army knows as much already, it says that instead, because the army would gain nothing.
    /// </summary>
    /// <param name="helps">Whether anybody in this army would gain something now.</param>
    /// <param name="highest">The last rank that somebody teaches them. Without it, the last that they can choose.</param>
    public static string Offer(CampaignView campaign, Army army, Squad champion, SkillDef skill, out bool helps, int? highest = null)
    {
        helps = false;
        GameContent content = campaign.Content;
        int rank = campaign.RankOf(champion, skill.Id);
        string own = champion.Specialization == skill.Id ? " (specialization)" : string.Empty;
        if (rank >= (highest ?? campaign.HighestRankOf(champion, skill.Id)))
        {
            return $"{skill.Name} {rank}{own}\nnothing more to learn";
        }

        string more = rank > 0 ? "another " : string.Empty;
        string alone = $"for the {campaign.TitleOf(champion, army.Owner)} alone";
        int healing = content.Rules.HealingPerTurn + campaign.BenefitsOf(army.Squads).Sum(benefit => benefit.Healing);
        int march = campaign.FullMovement(army.Squads);
        (bool IsPresent, bool IsForArmy, string Effect, string Compared)[] all =
        [
            (skill.Bearer is not null, false, more + EffectText.Describe(skill.Bearer), alone),
            (skill.Army is not null, true, more + EffectText.Describe(skill.Army), skill.Army is { } forAll ? WhomItHelps(forAll) : string.Empty),
            (skill.March > 0, true, $"{EffectText.Farther(skill.March, rank > 0)} per turn", $"{Tiles(march + skill.March)} instead of {Tiles(march)}, from next turn"),
            (skill.Healing > 0, true, $"{(rank > 0 ? $"another {skill.Healing / 100}%" : $"{skill.Healing / 100}% more")} health per turn", $"{(healing + skill.Healing) / 100}% instead of {healing / 100}%"),
            (skill.Sight > 0, true, $"sees {EffectText.Farther(skill.Sight, rank > 0)}", "than before"),
            (skill.Loot > 0, true, $"finds {more}{skill.Loot / 100}% more gold", "in places that you take"),
            (skill.Mana > 0, false, $"{more}+{skill.Mana} mana", alone),
        ];
        Squad? other = army.Squads.Find(squad => squad.Id != champion.Id && campaign.RankOf(squad, skill.Id) > rank);
        (string Effect, string Compared)[] effects = [.. all.Where(effect => effect.IsPresent && !(effect.IsForArmy && other is not null)).Select(effect => (effect.Effect, effect.Compared))];
        helps = effects.Any(effect => effect.Compared != Nobody);
        string[] lines = effects.Length switch
        {
            0 => ["nothing new for this army", $"the {campaign.TitleOf(other!, army.Owner)} here knows it already"],
            1 => [effects[0].Effect, effects[0].Compared],
            _ => [.. effects.Select(effect => effect.Effect)],
        };
        return $"{skill.Name} {rank + 1}{own}\n{string.Join('\n', lines)}";

        string WhomItHelps(SquadChange change)
        {
            // More armour than all of it helps nobody.
            IReadOnlyList<IBenefit> benefits = campaign.BenefitsOf(army.Squads);
            int helped = army.Squads.Count(squad =>
                (skill.Shoots is null || skill.Shoots == content.Units[squad.Unit].Ranged is not null)
                && (change != new SquadChange(Armour: change.Armour)
                    || content.Units[squad.Unit].Armour + campaign.ChangesFor(squad, benefits, army.Owner).Sum(known => known.Armour) < Combat.MostArmour));
            return helped == 0 ? Nobody
                : skill.Shoots is not { } shoots ? "for the whole army"
                : $"for {helped} of {army.Squads.Count} squads, which {(shoots ? "can" : "cannot")} shoot";
        }
    }

    /// <summary>The whole sentence about a skill, for the explanation of its button.</summary>
    /// <param name="highest">As for <see cref="Offer"/>.</param>
    public static string Explain(CampaignView campaign, Squad champion, SkillDef skill, int? highest = null)
    {
        int rank = campaign.RankOf(champion, skill.Id);
        int next = Math.Min(rank + 1, highest ?? campaign.HighestRankOf(champion, skill.Id));
        string about = $"{skill.Name} {next}: {EffectText.EffectOf(skill, next, " for them alone")}";
        return champion.Specialization == skill.Id && highest is null ? $"{about}\nOnly their specialization has a rank {campaign.Content.Rules.Skills.OwnRanks}." : about;
    }

    /// <summary>So many tiles of open ground.</summary>
    private static int Tiles(int movement) => movement / Torus.StraightStep;
}
