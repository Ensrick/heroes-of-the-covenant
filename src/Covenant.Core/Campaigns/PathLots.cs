using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>Which paths the champions of a computer player take, and when it builds an academy for them.</summary>
internal static class PathLots
{
    /// <summary>
    /// What a computer player gets out of each deed that one of its champions can do, in tenths of gold for a turn. With both a rogue brings 2.8,
    /// because the army seldom does without them, says the report on deeds.
    /// </summary>
    private const int TenthsOfDeed = 14;

    /// <summary>
    /// A champion with the level for it who stands where paths are taught takes one, under the same conditions as somebody who studies, see
    /// <see cref="StudyLots.Choose"/>. It stays theirs for good and every later step comes by itself, so it comes before a lesson. They draw among
    /// all that are worth their price, and whatever is worth more has more lots.
    /// </summary>
    /// <param name="leading">The leading army of the player.</param>
    /// <param name="takes">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <param name="isBusy">Whether an army has better things to do for now than to do without somebody.</param>
    /// <returns>Null when nobody can, or should.</returns>
    public static TakePath? Choose(CampaignView campaign, int player, Army leading, Predicate<PathDef>? takes, Func<Army, Threats, bool> isBusy)
    {
        return campaign.Content.Paths.Count > 0 && campaign.GoldOf(player) >= campaign.Content.Rules.Paths.Price
            && StudyLots.WhoStays(campaign, player, leading, campaign.HasPaths, OffersAt, isBusy) is { } found
            ? new TakePath(found.Site.Id, found.Champion.Id, StudyLots.Draw(campaign, $"path-{found.Champion.Id}", 0, found.Offers).Path.Id) : null;

        (PathOffer Offer, int Worth)[] OffersAt(Site site, Squad champion) =>
        [
            .. campaign.PathsAt(site, champion)
                .Where(offer => offer.Refusal is null && takes?.Invoke(offer.Path) != false && CampaignAi.CanAfford(campaign, player, offer.Price, campaign.NetIncomeOf(player)))
                .Select(offer => (Offer: offer, Worth: WorthOf(campaign, leading, champion, offer.Path, campaign.StepsTaught(player, offer.Path.Id))))
                .Where(offer => offer.Worth > 0 && offer.Worth >= offer.Offer.Price),
        ];
    }

    /// <summary>
    /// The next step of an academy, if what it teaches is worth its price to those who are on one of its paths, and to those who could take one. Only
    /// as many of those count as can take one after the other in <see cref="OpponentRules.WorkshopTurns"/>. Whatever else has to stand before it
    /// is built for its own reasons, and never for this.
    /// </summary>
    /// <param name="home">The town where the player builds what helps the whole realm.</param>
    /// <param name="builds">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <param name="takes">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <returns>Null for nothing.</returns>
    public static ConstructBuilding? ChooseBuilding(
        CampaignView campaign, int player, Army leading, Site home, Predicate<BuildingDef>? builds, Predicate<PathDef>? takes)
    {
        GameContent content = campaign.Content;
        PathRules rules = content.Rules.Paths;
        if (content.Paths.Count == 0 || !StudyLots.HasSquads(campaign, leading, others: 0) || campaign.GoldOf(player) <= rules.Price || StudyLots.BuildsForChampions(campaign, home))
        {
            return null;
        }

        Squad[] champions = [.. campaign.ChampionsOf(player).Where(squad => squad.Id != campaign.State.Players[player].Lord && (squad.Path is not null || squad.Level >= rules.Level))];
        if (champions.Length == 0)
        {
            return null;
        }

        int perTurn = campaign.NetIncomeOf(player);
        int starts = Math.Max(1, content.Rules.Opponent.WorkshopTurns / Math.Max(1, rules.Turns));
        return campaign.OffersAt(home).Where(building => content.IsAcademy(building) && builds?.Invoke(building) != false && CampaignAi.CanAfford(campaign, player, building.Price, perTurn))
            .Select(building => (Building: building, Gain: building.Paths!.Sum(WorthOfLesson) - building.Price)).Where(plan => plan.Gain >= 0)
            .OrderByDescending(plan => plan.Gain).ThenBy(plan => plan.Building.Id, StringComparer.Ordinal)
            .Select(plan => new ConstructBuilding(home.Id, plan.Building.Id)).FirstOrDefault();

        long WorthOfLesson(PathLesson lesson)
        {
            PathDef path = content.Paths[lesson.Path];
            if (takes?.Invoke(path) == false)
            {
                return 0;
            }

            // For those on the path the step comes by itself. The others have to take the path first, and pay for it.
            long known = champions.Where(squad => squad.Path == path.Id && squad.PathStep < lesson.Step).Sum(squad => (long)GainOf(campaign, leading, squad, path, lesson.Step));
            return known + champions.Where(squad => squad.Path is null && path.Units.Contains(squad.Unit))
                .Select(squad => lesson.Step == 1 ? Math.Max(0L, WorthOf(campaign, leading, squad, path, lesson.Step) - rules.Price)
                    : Math.Max(0L, GainOf(campaign, leading, squad, path, lesson.Step) - GainOf(campaign, leading, squad, path, lesson.Step - 1)))
                .OrderDescending().Take(starts).Sum();
        }
    }

    /// <summary>
    /// Gold that a path is worth to the player: what its steps give that are taught already, and half of what the others would, because nobody knows
    /// whether they are ever built. Less what it costs to do without the champion until then, see <see cref="OpponentRules.StudyAbsence"/>.
    /// </summary>
    private static int WorthOf(CampaignView campaign, Army leading, Squad champion, PathDef path, int steps)
    {
        GameRules rules = campaign.Content.Rules;
        int now = GainOf(campaign, leading, champion, path, steps);
        int worth = now + (Math.Max(0, GainOf(campaign, leading, champion, path, path.Steps.Count) - now) / 2);
        return worth == 0 ? 0 : Math.Max(0, worth - FixedMath.ApplyBasisPoints(campaign.StrengthOf([champion]), rules.Opponent.StudyAbsence * rules.Paths.Turns));
    }

    /// <summary>Gold that so many steps of a path are worth to a player whose leading army has the champion in it, see <see cref="Measure"/>.</summary>
    private static int GainOf(CampaignView campaign, Army leading, Squad champion, PathDef path, int steps)
    {
        (long inBattle, long onTheMap) = Measure(campaign, leading, champion, path, steps);
        return FixedMath.ApplyBasisPoints((int)Math.Clamp(inBattle + onTheMap, 0, 1_000_000), campaign.Content.Rules.Opponent.StudyWorth);
    }

    /// <summary>
    /// Gold that so many steps of a path are worth to the leading army with a champion in it: as much as they add to its strength, as with the
    /// next rank of a skill, and for what helps on the map as much as a skill that does the same, see <see cref="SkillLots.WorthOf"/>. Deeds count
    /// for what they bring in as many turns as a <see cref="OpponentRules.WorkshopTurns">workshop</see> has to pay back.
    /// </summary>
    internal static (long InBattle, long OnTheMap) Measure(CampaignView campaign, Army leading, Squad champion, PathDef path, int steps)
    {
        GameRules rules = campaign.Content.Rules;
        OpponentRules weights = rules.Opponent;
        (Squad before, Squad after) = (champion.Copy(), champion.Copy());
        (after.Path, after.PathStep) = (path.Id, steps);
        before.Mana = campaign.FullMana(leading.Owner, before);
        after.Mana = campaign.FullMana(leading.Owner, after);
        Squad[] others = [.. leading.Squads.Where(squad => squad.Id != champion.Id)];
        long inBattle = campaign.StrengthOf([after]) - campaign.StrengthOf([before]);
        long all = campaign.StrengthOf(others);
        long health = others.Sum(squad => (long)Balance.Combat.AtLevel(rules, campaign.Content.Units[squad.Unit], campaign.Content.Units[squad.Unit].Health, squad.Level) * squad.FigureHealth.Count);
        long onTheMap = health == 0 ? 0
            : all * weights.SkillHealing / Math.Max(1, rules.HealingPerTurn) * (campaign.TendingOf(after) - campaign.TendingOf(before)) / health;

        // Of several who are quiet only the best counts.
        int usual = campaign.QuietestOf([.. others, before])?.Quiet ?? FixedMath.Whole;
        int quiet = Math.Min(usual, campaign.QuietestOf([after])?.Quiet ?? FixedMath.Whole);
        onTheMap += all * weights.SkillSight / FixedMath.Whole * (usual - quiet) / FixedMath.Whole;
        onTheMap += (LootOf(after) - LootOf(before)) * weights.WorkshopTurns / (10L * FixedMath.Whole);
        return (inBattle, onTheMap);

        long LootOf(Squad squad) => campaign.AbilitiesOf(squad).Where(ability => ability.Deed is not null).Sum(ability => (long)TenthsOfDeed * (FixedMath.Whole + ability.Better));
    }
}
