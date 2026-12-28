using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What the champions of a computer player study at schools, and when it builds one for them.</summary>
internal static class StudyLots
{
    /// <summary>A champion goes to a school that is no more marches away than this. They come back alone as well, so more would cost their army too much.</summary>
    private const int MostMarches = 2;

    /// <summary>
    /// A champion who stands at a school begins to study there, and one who can be there soon goes to it. Never the lord, who leads everything,
    /// and nobody whom their army needs today, or who would sit in a town that an enemy can reach. Of all that is worth its price to the leading
    /// army they draw one by lot, as for a new level, so that no two rivals are the same.
    /// </summary>
    /// <param name="leading">The leading army of the player.</param>
    /// <param name="learns">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <param name="isBusy">Whether an army has better things to do for now than to do without somebody.</param>
    /// <returns>Null when nobody can, or should.</returns>
    public static CampaignCommand? Choose(CampaignView campaign, int player, Army leading, Predicate<SkillDef>? learns, Func<Army, Threats, bool> isBusy)
    {
        Site[] schools = [.. campaign.State.Sites.Where(site => site.Owner == player && !site.IsResting && campaign.HasSchool(site))];
        if (schools.Length == 0 || campaign.State.Players[player].Lord is not { } lord)
        {
            return null;
        }

        Threats threats = new(campaign, player);
        schools = Array.FindAll(schools, site => !threats.CanReach(site.Position));
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner == player))
        {
            foreach (Squad champion in army.Squads.Where(squad => squad.Id != lord && squad.Study is null))
            {
                // Whoever stands at a school of theirs looks no further.
                Site[] theirs = Array.FindAll(schools, site => campaign.TaughtAt(site, campaign.Content.Units[champion.Unit].SchoolDistrict).Count > 0);
                foreach (Site site in Array.Find(theirs, site => site.Position == army.Position) is { } here ? [here] : theirs)
                {
                    (StudyOffer Offer, int Worth)[] offers =
                    [
                        .. campaign.StudiesAt(site, champion, onceThere: true)
                            .Where(offer => offer.Refusal is null && learns?.Invoke(offer.Skill) != false && CampaignAi.CanAfford(campaign, player, offer.Price, campaign.NetIncomeOf(player)))
                            .Select(offer => (Offer: offer, Worth: WorthOf(campaign, leading, champion, offer.Skill))).Where(offer => offer.Worth > 0 && offer.Worth >= offer.Offer.Price),
                    ];
                    if (offers.Length == 0 || isBusy(army, threats))
                    {
                        continue;
                    }

                    if (site.Position == army.Position)
                    {
                        return new StudySkill(site.Id, champion.Id, Draw(campaign, champion, offers).Skill.Id);
                    }

                    if (IsClose(campaign, army, champion, site, threats))
                    {
                        return new MoveArmy(army.Id, site.Position, [champion.Id]);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Only they themselves march. No enemy can reach the place where they stop on the way, and an army that stands at the school has room for them.</summary>
    private static bool IsClose(CampaignView campaign, Army army, Squad champion, Site site, Threats threats)
    {
        int most = champion.Movement + ((MostMarches - 1) * campaign.Content.Units[champion.Unit].March);
        if (champion.Movement == 0 || campaign.Map.Grid.Distance(army.Position, site.Position) > most || campaign.ArmyAt(site.Position)?.Squads.Count >= campaign.Content.Rules.Opponent.FullArmy)
        {
            return false;
        }

        Army alone = new() { Id = army.Id, Owner = army.Owner, Position = army.Position, Squads = [champion] };
        return campaign.PlanTravel(alone, site.Position) is { ReachableSteps: > 0 } plan && plan.Path.TotalCost <= most
            && (plan.ReachableSteps == plan.Path.Steps.Count || !threats.CanReach(plan.Path.Steps[plan.ReachableSteps - 1].Point));
    }

    /// <summary>What the first lesson of somebody costs who joins at a place with a school, and 0 if nothing there is worth it to the leading army.</summary>
    /// <param name="learns">See <see cref="CampaignAi.PlayTurn"/>.</param>
    public static int PriceToBegin(CampaignView campaign, Army leading, Site place, UnitDef unit, Predicate<SkillDef>? learns)
    {
        int price = campaign.Content.Rules.Studies.First;
        IReadOnlyList<SkillDef> taught = unit.Role == UnitRole.Champion ? campaign.TaughtAt(place, unit.SchoolDistrict) : [];
        return taught.Count > 0 && Squad.Fresh(campaign.Content, id: 0, unit.Id, level: 1) is var newcomer
            && taught.Any(skill => learns?.Invoke(skill) != false && WorthOf(campaign, leading, newcomer, skill) >= price) ? price : 0;
    }

    /// <summary>
    /// The next building on the way to one of the steps of the school of a guild, if what is new there is worth the price of all that is missing for
    /// it. A later step can be worth more than the first one alone. It counts everybody who could study there, and one more who could still join:
    /// whoever joins where a school stands can begin there at once.
    /// </summary>
    /// <param name="home">The town where the player builds what helps the whole realm.</param>
    /// <param name="builds">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <param name="learns">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <returns>Null for nothing.</returns>
    public static ConstructBuilding? ChooseBuilding(
        CampaignView campaign, int player, Army leading, Site home, Predicate<BuildingDef>? builds, Predicate<SkillDef>? learns)
    {
        GameContent content = campaign.Content;

        // Whoever has no gold for the first lesson needs no school yet. That is most of them, and all the rest takes time to find out.
        if (leading.Squads.Count < content.Rules.Opponent.SchoolsAfter || campaign.GoldOf(player) <= content.Rules.Studies.First)
        {
            return null;
        }

        int perTurn = campaign.NetIncomeOf(player);
        (BuildingDef Step, BuildingDef[] Way)[] plans =
        [
            .. content.Buildings.Values.Where(building => building.IsSchool && builds?.Invoke(building) != false && !home.Buildings.Contains(building.Id))
                .GroupBy(building => building.District).Where(school => home.Buildings.Exists(building => content.Buildings[building].District == school.Key) && !home.UnderWay.Exists(work => IsOf(work, school.Key)))
                .SelectMany(school => school).Select(step => (Step: step, Way: content.NeededFor(step, home.Buildings).ToArray()))
                .Where(plan => plan.Way.All(building => building.District == plan.Step.District && builds?.Invoke(building) != false)
                    && CampaignAi.CanAfford(campaign, player, plan.Way[0].Price + content.Rules.Studies.First, perTurn)),
        ];
        if (plans.Length == 0)
        {
            return null;
        }

        // Whoever comes along with a guild comes to where it stands.
        Squad[] newcomers = [.. campaign.RecruitsAt(home).Where(unit => unit.Role == UnitRole.Champion).Select(unit => Squad.Fresh(content, id: 0, unit.Id, level: 1))];
        Squad[] students = [.. campaign.ChampionsOf(player).Where(squad => squad.Id != campaign.State.Players[player].Lord), .. newcomers];
        Dictionary<(int, string), long> worth = [];
        return plans.Select(plan => (plan.Way, Gain: WorthOfAll(plan.Step, plan.Way) - plan.Way.Sum(building => building.Price))).Where(plan => plan.Gain >= 0)
            .OrderByDescending(plan => plan.Gain).ThenBy(plan => plan.Way[0].Id, StringComparer.Ordinal)
            .Where(plan => campaign.OffersAt(home).Contains(plan.Way[0])).Select(plan => new ConstructBuilding(home.Id, plan.Way[0].Id)).FirstOrDefault();

        bool IsOf(Construction work, string district) => work.Building is { } building && content.Buildings[building].District == district;

        // What everything that is new on the way is worth to the army, less what it costs to study it: the next rank of each skill for each of them.
        long WorthOfAll(BuildingDef step, BuildingDef[] way)
        {
            bool hasMasters = Array.Exists(way, building => building.Masters);
            HashSet<string> isNew = [.. content.TaughtBy(way).Select(skill => skill.Id)];
            IReadOnlyList<SkillDef> taught = content.TaughtBy(hasMasters ? [.. way, .. home.Buildings.Select(id => content.Buildings[id]).Where(other => other.District == step.District)] : way);
            return students.Index().Where(student => content.Units[student.Item.Unit].SchoolDistrict == step.District).SelectMany(student => taught
                .Where(skill => learns?.Invoke(skill) != false && campaign.RankOf(student.Item, skill.Id) is var rank && rank < content.Rules.Skills.OwnRanks
                    && (isNew.Contains(skill.Id) ? rank < content.Rules.Skills.Ranks || hasMasters : rank == content.Rules.Skills.Ranks && student.Item.Specialization != skill.Id))
                .Select(skill => WorthOfNext(student.Index, student.Item, skill))).Sum();
        }

        // Several steps teach the same, and nobody has to find out twice what it is worth.
        long WorthOfNext(int number, Squad squad, SkillDef skill)
        {
            if (!worth.TryGetValue((number, skill.Id), out long known))
            {
                known = worth[(number, skill.Id)] = Math.Max(0L, WorthOf(campaign, leading, squad, skill) - campaign.PriceOfStudy(squad, skill));
            }

            return known;
        }
    }

    /// <summary>Gold that the next rank of a skill is worth to the player, see <see cref="OpponentRules.StudyWorth"/>.</summary>
    private static int WorthOf(CampaignView campaign, Army leading, Squad champion, SkillDef skill) =>
        FixedMath.ApplyBasisPoints(SkillLots.WorthOf(campaign, leading, champion, skill), campaign.Content.Rules.Opponent.StudyWorth);

    private static StudyOffer Draw(CampaignView campaign, Squad champion, (StudyOffer Offer, int Worth)[] offers)
    {
        long drawn = Rng.ForPurpose(campaign.State.Seed, $"study-{champion.Id}", champion.Studied.Count).Next(offers.Sum(offer => offer.Worth));
        int chosen = 0;
        while (drawn >= offers[chosen].Worth)
        {
            drawn -= offers[chosen].Worth;
            chosen++;
        }

        return offers[chosen].Offer;
    }
}
