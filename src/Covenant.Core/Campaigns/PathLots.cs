using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>Which paths the champions of a computer player take, and when it builds an academy for them.</summary>
public static class PathLots
{
    /// <summary>A deed that somebody learns finds as much gold as a skill that brings half as much again, see <see cref="OpponentRules.SkillLoot"/>.</summary>
    private const int LootOfDeed = 5000;

    /// <summary>
    /// A champion with the level for it who stands where paths are taught takes one, under the same conditions as somebody who studies, see
    /// <see cref="StudyLots.Choose"/>. It stays theirs for good and every later step comes by itself, so it comes before a lesson. They draw among
    /// all that are worth their price, and whatever is worth more has more lots.
    /// </summary>
    /// <param name="leading">The leading army of the player.</param>
    /// <param name="takes">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <param name="isBusy">Whether an army has better things to do for now than to do without somebody.</param>
    /// <returns>Null when nobody can, or should.</returns>
    internal static TakePath? Choose(CampaignView campaign, int player, Army leading, Predicate<PathDef>? takes, Func<Army, Threats, bool> isBusy)
    {
        Tell(campaign, player, leading, isBusy);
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
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, ulong, int, int), byte> Why = new();

    private static void Tell(CampaignView campaign, int player, Army leading, Func<Army, Threats, bool> isBusy)
    {
        GameContent content = campaign.Content;
        Threats? threats = null;
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner == player))
        {
            foreach (Squad squad in army.Squads.Where(squad => content.Units[squad.Unit].Role == UnitRole.Champion && squad.Path is null && squad.Level >= content.Rules.Paths.Level && squad.Id != campaign.State.Players[player].Lord))
            {
                Say(" 1 champion turns");
                Say(leading.Squads.Count >= 10 ? " 2 leading army has ten squads" : " 2 leading army has fewer");
                Say(army == leading ? " 3 in the leading army" : " 3 elsewhere");
                foreach (PathDef path in content.Paths.Values.Where(path => path.Units.Contains(squad.Unit)))
                {
                    int steps = campaign.StepsTaught(player, path.Id);
                    int worth = WorthOf(campaign, leading, squad, path, steps);
                    Say($" 7 {path.Name} {steps} worth {(worth >= 400 ? "400 and more" : worth >= 300 ? "300 to 399" : worth >= 200 ? "200 to 299" : worth >= 100 ? "100 to 199" : worth > 0 ? "  1 to  99" : "  0")}");
                }

                if (campaign.SiteAt(army.Position) is not { } site || site.Owner != player || !campaign.HasPaths(site))
                {
                    int near = campaign.State.Sites.Where(other => other.Owner == player && campaign.HasPaths(other)).Select(other => campaign.Map.Grid.Distance(other.Position, army.Position)).DefaultIfEmpty(999).Min();
                    Say($" 4 not at a town with paths, {(near <= 10 ? "within 10 tiles" : near <= 20 ? "within 20 tiles" : near < 999 ? "farther" : "there is none")}");
                    continue;
                }

                Say(" 4 at a town with paths");
                Say(site.IsResting ? " 5 the town rests" : " 5 the town does not rest");
                Say(campaign.GoldOf(player) >= 200 ? " 5 has 200 gold" : " 5 has no 200 gold");
                Say(CampaignAi.CanAfford(campaign, player, 200, campaign.NetIncomeOf(player)) ? " 5 can afford 200" : " 5 cannot afford 200");
                Say(campaign.State.Armies.Exists(other => other.Owner == player && other.Squads.Exists(one => one.Study is not null)) ? " 5 somebody studies" : " 5 nobody studies");
                threats ??= new Threats(campaign, player);
                Say(threats.CanReach(site.Position) ? " 5 an enemy can come" : " 5 no enemy can come");
                Say(isBusy(army, threats) ? " 5 the army will fight" : " 5 the army has time");

                void Say(string reason) => Why.TryAdd((reason, campaign.State.Seed, (campaign.State.Turn * 10) + player, squad.Id), 0);
            }
        }
    }

    internal static ConstructBuilding? ChooseBuilding(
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

    /// <summary>
    /// Gold that so many steps of a path are worth to the leading army with a champion in it: as much as they add to its strength, as with the
    /// next rank of a skill, and for what helps on the map as much as a skill that does the same, see <see cref="SkillLots.WorthOf"/>.
    /// </summary>
    private static int GainOf(CampaignView campaign, Army leading, Squad champion, PathDef path, int steps)
    {
        GameRules rules = campaign.Content.Rules;
        OpponentRules weights = rules.Opponent;
        (Squad before, Squad after) = (champion.Copy(), champion.Copy());
        (after.Path, after.PathStep) = (path.Id, steps);
        before.Mana = campaign.FullMana(leading.Owner, before);
        after.Mana = campaign.FullMana(leading.Owner, after);
        Squad[] others = [.. leading.Squads.Where(squad => squad.Id != champion.Id)];
        long worth = campaign.StrengthOf([after]) - campaign.StrengthOf([before]);
        long all = campaign.StrengthOf(others);
        long health = others.Sum(squad => (long)Balance.Combat.AtLevel(rules, campaign.Content.Units[squad.Unit], campaign.Content.Units[squad.Unit].Health, squad.Level) * squad.FigureHealth.Count);
        if (health > 0)
        {
            worth += all * weights.SkillHealing / Math.Max(1, rules.HealingPerTurn) * (campaign.TendingOf(after) - campaign.TendingOf(before)) / health;
        }

        // Of several who are quiet only the best counts.
        int usual = campaign.QuietestOf([.. others, before])?.Quiet ?? FixedMath.Whole;
        int quiet = Math.Min(usual, campaign.QuietestOf([after])?.Quiet ?? FixedMath.Whole);
        worth += all * weights.SkillSight / FixedMath.Whole * (usual - quiet) / FixedMath.Whole;
        int deeds = campaign.AbilitiesOf(after).Count(ability => ability.Deed is not null) - campaign.AbilitiesOf(before).Count(ability => ability.Deed is not null);
        worth += (long)deeds * LootOfDeed * weights.SkillLoot * Math.Max(0, weights.Patience - campaign.State.Turn) / FixedMath.Whole;
        return FixedMath.ApplyBasisPoints((int)Math.Clamp(worth, 0, 1_000_000), weights.StudyWorth);
    }
}
