using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What the champions of a computer player study at schools, and when it builds one for them.</summary>
internal static class StudyLots
{
    /// <summary>
    /// A champion who stands at a school begins to study there, and one who can be there soon goes to it. Never the lord, who leads everything,
    /// and nobody whom their army needs today, or who would sit in a town that an enemy can reach. Of all that is worth its price to the leading
    /// army, and that it does without them for so long, they draw one by lot, as for a new level, so that no two rivals are the same. Until the army is large enough another squad makes more
    /// of it than a lesson, see <see cref="OpponentRules.SchoolsAfter"/>. And one champion after the other, because an army without two of them
    /// at once conquers too little meanwhile.
    /// </summary>
    /// <param name="leading">The leading army of the player.</param>
    /// <param name="learns">See <see cref="CampaignAi.PlayTurn"/>.</param>
    /// <param name="isBusy">Whether an army has better things to do for now than to do without somebody.</param>
    /// <returns>Null when nobody can, or should.</returns>
    public static CampaignCommand? Choose(CampaignView campaign, int player, Army leading, Predicate<SkillDef>? learns, Func<Army, Threats, bool> isBusy)
    {
        Site[] schools = [.. campaign.State.Sites.Where(site => site.Owner == player && !site.IsResting && campaign.HasSchool(site))];
        if (schools.Length == 0 || !HasSquads(campaign, leading, others: 1) || AnybodyStudies(campaign, player) || campaign.State.Players[player].Lord is not { } lord
            || campaign.GoldOf(player) < Math.Min(campaign.Content.Rules.Studies.First, campaign.Content.Rules.Studies.Next))
        {
            return null;
        }

        // What the enemies could do takes the most time by far, so nobody asks for it before somebody is close to a school that has something for them.
        (Army Army, Squad Champion, (Site Site, (StudyOffer Offer, int Worth)[] Offers)[] Schools)[] students =
        [
            .. from army in campaign.State.Armies
               where army.Owner == player
               from champion in army.Squads
               where champion.Id != lord && champion.Study is null && HasSquads(campaign, leading, others: army == leading ? 0 : 1)
               let theirs = schools.Where(site => campaign.Map.Grid.Distance(army.Position, site.Position) <= ReachOf(campaign, champion)
                       && campaign.TaughtAt(site, campaign.Content.Units[champion.Unit].SchoolDistrict).Count > 0)
                   .Select(site => (Site: site, Offers: OffersAt(site, army, champion))).ToArray()
               where Array.Exists(theirs, school => school.Offers.Length > 0)

               // Whoever has left the others for a school goes first, or they would have gone for nothing.
               orderby army.Squads.Count
               select (army, champion, theirs),
        ];
        if (students.Length == 0)
        {
            return null;
        }

        Threats threats = new(campaign, player);
        foreach ((Army army, Squad champion, (Site Site, (StudyOffer Offer, int Worth)[] Offers)[] theirs) in students)
        {
            // Whoever stands at a school of theirs looks no further, unless an enemy could come there.
            (Site Site, (StudyOffer Offer, int Worth)[] Offers)[] safe = Array.FindAll(theirs, school => !threats.CanReach(school.Site.Position));
            int here = Array.FindIndex(safe, school => school.Site.Position == army.Position);
            foreach ((Site site, (StudyOffer Offer, int Worth)[] offers) in here < 0 ? safe : [safe[here]])
            {
                if (offers.Length > 0 && (here >= 0 || IsClose(campaign, army, champion, site, threats)) && !isBusy(army, threats))
                {
                    return here >= 0 ? new StudySkill(site.Id, champion.Id, Draw(campaign, champion, offers).Skill.Id) : new MoveArmy(army.Id, site.Position, [champion.Id]);
                }
            }
        }

        return null;

        (StudyOffer Offer, int Worth)[] OffersAt(Site site, Army army, Squad champion) =>
        [
            .. campaign.StudiesAt(site, champion, onceThere: true)
                .Where(offer => offer.Refusal is null && learns?.Invoke(offer.Skill) != false && CampaignAi.CanAfford(campaign, player, offer.Price, campaign.NetIncomeOf(player)))
                .Select(offer => (Offer: offer, Worth: WorthOf(campaign, leading, champion, offer.Skill, MarchesTo(site, army, champion))))
                .Where(offer => offer.Worth > 0 && offer.Worth >= offer.Offer.Price),
        ];

        // There and back again.
        int MarchesTo(Site site, Army army, Squad champion)
        {
            (int way, int march) = (campaign.Map.Grid.Distance(army.Position, site.Position), campaign.Content.Units[champion.Unit].March);
            return 2 * ((way + march - 1) / march);
        }
    }

    /// <summary>Only they themselves march. No enemy can reach the place where they stop on the way, and an army that stands at the school has room for them.</summary>
    private static bool IsClose(CampaignView campaign, Army army, Squad champion, Site site, Threats threats)
    {
        int most = ReachOf(campaign, champion);
        if (champion.Movement == 0 || campaign.Map.Grid.Distance(army.Position, site.Position) > most || campaign.ArmyAt(site.Position)?.Squads.Count >= campaign.Content.Rules.Opponent.FullArmy)
        {
            return false;
        }

        Army alone = new() { Id = army.Id, Owner = army.Owner, Position = army.Position, Squads = [champion] };
        return campaign.PlanTravel(alone, site.Position) is { ReachableSteps: > 0 } plan && plan.Path.TotalCost <= most
            && (plan.ReachableSteps == plan.Path.Steps.Count || !threats.CanReach(plan.Path.Steps[plan.ReachableSteps - 1].Point));
    }

    /// <summary>How far a champion goes for a school, with what is left of today and all of the days after it, see <see cref="OpponentRules.StudyMarches"/>.</summary>
    private static int ReachOf(CampaignView campaign, Squad champion) =>
        campaign.Content.Rules.Opponent.StudyMarches is var most and > 0 ? champion.Movement + ((most - 1) * campaign.Content.Units[champion.Unit].March) : 0;

    /// <summary>What the first lesson of somebody costs who joins at a place with a school, and 0 if nothing there is worth it to the leading army.</summary>
    /// <param name="learns">See <see cref="CampaignAi.PlayTurn"/>.</param>
    public static int PriceToBegin(CampaignView campaign, Army leading, Site place, UnitDef unit, Predicate<SkillDef>? learns)
    {
        int price = campaign.Content.Rules.Studies.First;
        IReadOnlyList<SkillDef> taught = unit.Role == UnitRole.Champion && HasSquads(campaign, leading, others: 1) && !AnybodyStudies(campaign, leading.Owner) ? campaign.TaughtAt(place, unit.SchoolDistrict) : [];
        return taught.Count > 0 && Squad.Fresh(campaign.Content, id: 0, unit.Id, level: 1) is var newcomer
            && taught.Any(skill => learns?.Invoke(skill) != false && WorthOf(campaign, leading, newcomer, skill) >= price) ? price : 0;
    }

    /// <summary>
    /// The next building on the way to one of the steps of the school of a guild, if what is new there is worth the price of all that is missing for
    /// it. A later step can be worth more than the first one alone. It counts everybody who is close enough to study there, and one more who could still join:
    /// whoever joins where a school stands can begin there at once. But nobody studies at the same time as somebody else, so only the best lessons
    /// count for which there is time, see <see cref="OpponentRules.WorkshopTurns"/>. One after the other, as for workshops: none begins while another
    /// one is being built, or a larger hall of a guild, so that there is gold left for squads.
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
        if (!HasSquads(campaign, leading, others: 0) || campaign.GoldOf(player) <= content.Rules.Studies.First
            || campaign.UnderWayAt(home).Any(building => building.IsSchool || (WorkshopLots.IsForWorkshops(content, building) && !building.WorksForSquads)))
        {
            return null;
        }

        int perTurn = campaign.NetIncomeOf(player);
        (BuildingDef Step, BuildingDef[] Way)[] plans =
        [
            .. content.Buildings.Values.Where(building => building.IsSchool && builds?.Invoke(building) != false && !home.Buildings.Contains(building.Id))
                .GroupBy(building => building.District).Where(school => home.Buildings.Exists(building => content.Buildings[building].District == school.Key))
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
        Squad[] students =
        [
            .. from army in campaign.State.Armies
               where army.Owner == player
               from squad in army.Squads
               where campaign.Content.Units[squad.Unit].Role == UnitRole.Champion && squad.Id != campaign.State.Players[player].Lord
                   && campaign.Map.Grid.Distance(army.Position, home.Position) <= ReachOf(campaign, squad)
               select squad,
            .. newcomers,
        ];
        Dictionary<(int, string), long> worth = [];
        int lessons = Math.Max(1, content.Rules.Opponent.WorkshopTurns / Math.Max(1, content.Rules.Studies.Turns));
        return plans.Select(plan => (plan.Way, Gain: WorthOfAll(plan.Step, plan.Way) - plan.Way.Sum(building => building.Price))).Where(plan => plan.Gain >= 0)
            .OrderByDescending(plan => plan.Gain).ThenBy(plan => plan.Way[0].Id, StringComparer.Ordinal)
            .Where(plan => campaign.OffersAt(home).Contains(plan.Way[0])).Select(plan => new ConstructBuilding(home.Id, plan.Way[0].Id)).FirstOrDefault();

        // What the best lessons of all that is new on the way are worth to the army, less what they cost: the next rank of a skill for one of them.
        long WorthOfAll(BuildingDef step, BuildingDef[] way)
        {
            bool hasMasters = Array.Exists(way, building => building.Masters);
            HashSet<string> isNew = [.. content.TaughtBy(way).Select(skill => skill.Id)];
            IReadOnlyList<SkillDef> taught = content.TaughtBy(hasMasters ? [.. way, .. home.Buildings.Select(id => content.Buildings[id]).Where(other => other.District == step.District)] : way);
            return students.Index().Where(student => content.Units[student.Item.Unit].SchoolDistrict == step.District).SelectMany(student => taught
                .Where(skill => learns?.Invoke(skill) != false && campaign.RankOf(student.Item, skill.Id) is var rank && rank < content.Rules.Skills.OwnRanks
                    && (isNew.Contains(skill.Id) ? rank < content.Rules.Skills.Ranks || hasMasters : rank == content.Rules.Skills.Ranks && student.Item.Specialization != skill.Id))
                .Select(skill => WorthOfNext(student.Index, student.Item, skill))).OrderDescending().Take(lessons).Sum();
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

    private static bool AnybodyStudies(CampaignView campaign, int player) => campaign.State.Armies.Exists(army => army.Owner == player && army.Squads.Exists(squad => squad.Study is not null));

    /// <summary>Whether the leading army has enough squads for the player to think of schools.</summary>
    /// <param name="others">
    /// 1 for a champion who is not with it but comes back to it from the school, or somebody who has left it for one would turn around on the way.
    /// </param>
    private static bool HasSquads(CampaignView campaign, Army leading, int others) => leading.Squads.Count + others >= campaign.Content.Rules.Opponent.SchoolsAfter;

    /// <summary>
    /// Gold that the next rank of a skill is worth to the player, see <see cref="OpponentRules.StudyWorth"/>, less what it costs to do without
    /// the champion until then, see <see cref="OpponentRules.StudyAbsence"/>.
    /// </summary>
    /// <param name="marches">Turns on the way to the school and back.</param>
    private static int WorthOf(CampaignView campaign, Army leading, Squad champion, SkillDef skill, int marches = 0)
    {
        GameRules rules = campaign.Content.Rules;
        int worth = FixedMath.ApplyBasisPoints(SkillLots.WorthOf(campaign, leading, champion, skill), rules.Opponent.StudyWorth);
        return worth == 0 ? 0 : Math.Max(0, worth - FixedMath.ApplyBasisPoints(campaign.StrengthOf([champion]), rules.Opponent.StudyAbsence * (rules.Studies.Turns + marches)));
    }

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
