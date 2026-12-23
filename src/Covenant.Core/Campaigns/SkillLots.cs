using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>
/// How a computer player chooses what its champions learn. It draws lots, and a skill has as many of them as its next rank is
/// worth in gold to the army that the champion is in. So it mostly takes what helps, and still no two rivals are the same.
/// </summary>
internal static class SkillLots
{
    /// <summary>The next choice of a champion of the player.</summary>
    /// <param name="learns">What the player is willing to learn, or null for everything. Reports find out with it what a skill is worth.</param>
    /// <returns>Null when nobody has anything to choose.</returns>
    public static LearnSkill? Choose(CampaignView campaign, int player, Predicate<SkillDef>? learns)
    {
        foreach (Squad champion in campaign.ChampionsOf(player).Where(squad => campaign.ChoicesLeft(squad) > 0).OrderBy(squad => squad.Id))
        {
            SkillDef[] skills = [.. campaign.LearnableBy(champion).Where(skill => learns?.Invoke(skill) != false)];
            if (skills.Length > 0)
            {
                return new LearnSkill(champion.Id, Draw(campaign, champion, skills).Id);
            }
        }

        return null;
    }

    private static SkillDef Draw(CampaignView campaign, Squad champion, SkillDef[] skills)
    {
        Army army = campaign.State.Armies.Single(army => army.Squads.Contains(champion));
        int[] lots = [.. skills.Select(skill => WorthOf(campaign, army, champion, skill))];
        if (lots.Sum() == 0)
        {
            Array.Fill(lots, 1);
        }

        int drawn = Rng.ForPurpose(campaign.State.Seed, $"skill-{champion.Id}", champion.Skills.Count).Next(lots.Sum());
        int chosen = 0;
        while (drawn >= lots[chosen])
        {
            drawn -= lots[chosen];
            chosen++;
        }

        return skills[chosen];
    }

    /// <summary>
    /// Gold that the next rank of a skill is worth to an army, more or less: as much as the squads that would make up for it. What
    /// helps the whole army is worth nothing if another champion there would still know the skill as well.
    /// </summary>
    public static int WorthOf(CampaignView campaign, Army army, Squad champion, SkillDef skill)
    {
        GameRules rules = campaign.Content.Rules;
        OpponentRules weights = rules.Opponent;
        int next = campaign.RankOf(champion, skill.Id) + 1;
        bool isNew = army.Squads.TrueForAll(other => other == champion || campaign.RankOf(other, skill.Id) < next);
        IReadOnlyList<IBenefit> known = campaign.BenefitsOf(army.Squads);
        long worth = InBattle(champion, skill.Bearer);
        if (skill.Mana > 0 && campaign.Content.Units[champion.Unit].Mana > 0)
        {
            worth += Half((long)campaign.StrengthOf([champion]) * skill.Mana / campaign.FullMana(army.Owner, champion));
        }

        if (isNew)
        {
            long all = campaign.StrengthOf(army.Squads);
            int slowest = army.Squads.Min(squad => campaign.Content.Units[squad.Unit].March);
            int turnsLeft = Math.Max(0, weights.Patience - campaign.State.Turn);
            worth += army.Squads.Where(squad => skill.Shoots is null || skill.Shoots == campaign.Content.Units[squad.Unit].Ranged is not null).Sum(squad => InBattle(squad, skill.Army))
                + (all * weights.SkillMarch / FixedMath.Whole * skill.March / slowest)
                + (all * weights.SkillHealing / FixedMath.Whole * skill.Healing / Math.Max(1, rules.HealingPerTurn))
                + (all * weights.SkillSight / FixedMath.Whole * skill.Sight / rules.Sight.Army)
                + ((long)skill.Loot * weights.SkillLoot * turnsLeft / FixedMath.Whole);
        }

        return (int)Math.Clamp(worth, 0, 1_000_000);

        // Twice as much damage or twice as much health is worth as much as half of the squad again, and every other share of a
        // number is taken for damage. That is close enough to draw lots by.
        long InBattle(Squad squad, SquadChange? change)
        {
            if (change is null)
            {
                return 0;
            }

            int armour = campaign.Content.Units[squad.Unit].Armour + campaign.ChangesFor(squad, known, army.Owner).Sum(other => other.Armour);
            int added = Math.Clamp(change.Armour, 0, Math.Max(0, Combat.MostArmour - armour));
            long gain = change.Attack - change.Interval + change.Speed + change.Range + ((long)added * FixedMath.Whole / Math.Max(1, 100 + armour));
            return Half(campaign.StrengthOf([squad]) * gain / FixedMath.Whole);
        }

        static long Half(long amount) => amount / 2;
    }
}
