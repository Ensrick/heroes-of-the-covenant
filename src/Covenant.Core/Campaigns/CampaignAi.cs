using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// A first computer opponent. It spends its gold on troops and buildings and sends the troops to its leading army, which
/// goes for the closest fight it expects to win. It also moves the creatures that roam the world.
/// </summary>
public static class CampaignAi
{
    /// <summary>A leading army that finds no safe way to any of this many goals stays where it is, or withdraws.</summary>
    private const int MostPlans = 8;

    /// <summary>How many tiles an army marches before the computer thinks again, so that whatever it meets can change the plan.</summary>
    internal const int TilesAtATime = 2;

    /// <summary>
    /// Whether it is up to the computer to go on. A human may have something to do first: a turn of their own, an attack to
    /// answer, or the end of the game. Their own defeat counts, as the others could go on for ever.
    /// </summary>
    public static bool IsToMove(Campaign campaign) =>
        campaign.State.Winner is null && !campaign.IsHumanTurn && !campaign.IsHumanAttacked
            && campaign.State.Players.Exists(player => player is { IsHuman: true, IsDefeated: false });

    /// <summary>
    /// Plays the turn of the active player, or of the roaming creatures, and ends it. When it attacks a human player it
    /// stops with that battle pending, because they may want to lead the defence. Call it again afterwards to go on.
    /// </summary>
    /// <param name="builds">What the player is willing to build, or null for everything. Reports find out with it what a building is worth.</param>
    /// <param name="learns">What its champions are willing to learn, or null for everything.</param>
    /// <param name="joins">Whom the player is willing to pay for, or null for everybody. Whoever is there from the start stays.</param>
    public static IReadOnlyList<CampaignEvent> PlayTurn(
        Campaign campaign, Predicate<BuildingDef>? builds = null, Predicate<SkillDef>? learns = null, Predicate<UnitDef>? joins = null)
    {
        List<CampaignEvent> events = [];
        int player = campaign.State.ActivePlayer;
        while (campaign.State.Winner is null && campaign.State.ActivePlayer == player && !campaign.IsHumanAttacked)
        {
            events.AddRange(Step(campaign, builds, learns, joins));
        }

        return events;
    }

    /// <summary>Carries out one command of the active player, or of the roaming creatures.</summary>
    /// <param name="builds">See <see cref="PlayTurn"/>.</param>
    /// <param name="learns">See <see cref="PlayTurn"/>.</param>
    /// <param name="joins">See <see cref="PlayTurn"/>.</param>
    public static IReadOnlyList<CampaignEvent> Step(
        Campaign campaign, Predicate<BuildingDef>? builds = null, Predicate<SkillDef>? learns = null, Predicate<UnitDef>? joins = null)
    {
        int player = campaign.State.ActivePlayer;
        CommandResult result = campaign.Execute(Decide(player == Player.Nobody ? campaign : campaign.ViewOf(player), builds, learns, joins));

        // A command that was refused once would be refused for ever.
        return result.IsDone ? result.Events : campaign.Execute(new EndTurn()).Events;
    }

    /// <summary>
    /// What the active player should do next, or when it is nobody's turn, those who ride out of castles and after them the roaming creatures. The same
    /// view always gives the same answer.
    /// </summary>
    /// <param name="campaign">The view of the active player. Only the creatures may know everything, because they do not use it.</param>
    /// <param name="builds">See <see cref="PlayTurn"/>.</param>
    /// <param name="learns">See <see cref="PlayTurn"/>.</param>
    /// <param name="joins">See <see cref="PlayTurn"/>.</param>
    public static CampaignCommand Decide(
        CampaignView campaign, Predicate<BuildingDef>? builds = null, Predicate<SkillDef>? learns = null, Predicate<UnitDef>? joins = null)
    {
        if (campaign.State.Pending is not null)
        {
            return new FightAutomatically();
        }

        int player = campaign.State.ActivePlayer;
        int? leading = null;
        Threats? threats = null;
        if (player != Player.Nobody)
        {
            if (campaign.State.Players[player].Lord is null && campaign.ChampionsOf(player).MaxBy(campaign.WorthOf) is { } heir)
            {
                return new PromoteLord(heir.Id);
            }

            if (SkillLots.Choose(campaign, player, learns) is { } lesson)
            {
                return lesson;
            }

            if (ArmyOrder.Choose(campaign, player) is { } order)
            {
                return order;
            }

            if (ChoosePurchase(campaign, player, builds, joins, learns) is { } purchase)
            {
                return purchase;
            }

            // The leading army goes first, so that the others know where to follow.
            leading = LeadingArmyOf(campaign, player)?.Id;
            threats = new Threats(campaign, player);
            if (DeedLots.Choose(campaign, player, threats, haveMarched: false) is { } deed)
            {
                return deed;
            }

            if (SiegeLots.Choose(campaign, player, threats) is { } siege)
            {
                return siege;
            }

            if (DeedLots.GoThere(campaign, player, threats, army => WillFight(campaign, army, threats)) is { } way)
            {
                return way;
            }
        }

        else if (campaign is Campaign truth && (Sallies.Choose(truth) ?? Raids.Choose(truth)) is { } sally)
        {
            return sally;
        }

        // Every step costs movement, so a turn always comes to its end.
        return campaign.State.Armies
            .Where(army => army.Obeys(player) && CampaignView.MovementLeft(army.Squads) > 0)
            .OrderByDescending(army => army.Id == leading)
            .Select(army => ChooseStep(campaign, army, threats))
            .FirstOrDefault(step => step is not null)
            ?? (threats is null ? null : DeedLots.Choose(campaign, player, threats, haveMarched: true) ?? (CampaignCommand?)ChooseGuard(campaign, player))
            ?? new EndTurn();
    }

    /// <summary>
    /// A follower who goes to guard a place of the player that has fewer guards than the player wants everywhere, from the
    /// closest town. By themselves followers work first, so without this nobody would guard anything for a long time. Where
    /// people defend their homes, nobody else is needed as long as they do.
    /// </summary>
    /// <returns>Null when all places have enough guards, or nobody can go there. Hamlets only get those who have nothing else to do.</returns>
    private static SendFollowers? ChooseGuard(CampaignView campaign, int player)
    {
        Site[] places = [.. campaign.State.Sites.Where(site => site.Owner == player)];
        Site[] wanting = [.. places.Where(site => campaign.PlaceOf(site).IsSettled && site.Home.Count == 0 && campaign.FreeRoomAt(site) > 0 && site.Guards.Count + campaign.GuardsComingTo(site).Count < campaign.Content.Rules.Opponent.Guards)];
        if (wanting.Length == 0)
        {
            return null;
        }

        Site[] givers = [.. places.Where(site => site.Followers > 0 && campaign.PlaceOf(site).HasGuilds && campaign.AttitudeAt(site, player) != Attitude.Hostile)];
        TravelField[] costs = [.. givers.Select(town => new TravelField(campaign.Map, town.Position))];
        return wanting.SelectMany(place => givers.Select((town, number) => (Town: town, Place: place, Cost: costs[number].CostOf(place.Position))))
            .Where(way => way.Cost != Pathfinder.Unreachable && campaign.GuardsOffered(way.Town, way.Place).Count > 0)
            .OrderBy(way => campaign.PlaceOf(way.Place).HasGuilds ? 0 : 1).ThenBy(way => way.Cost)
            .Select(way => new SendFollowers(way.Town.Id, way.Place.Id, 1, campaign.ChooseGuard(campaign.GuardsOffered(way.Town, way.Place), way.Place).Id))
            .FirstOrDefault();
    }

    /// <summary>
    /// The next thing to buy. What soon pays for itself comes first: a building, or better trade from a merchant. Then an
    /// artifact that a merchant sells, if a champion can carry it, what workshops can do for a large army that stands with them and
    /// for others who set out, and the next workshop or Enchanter if it is worth its price. Healers, temples, taverns and schools have rules of
    /// their own, see <see cref="HealerLots"/>, <see cref="TempleLots"/>, <see cref="TavernLots"/> and <see cref="StudyLots"/>.
    /// Everything else is drawn by lot: a squad, or now and then a building. A draw stays until it has been paid, so expensive
    /// things get their turn too. Whoever has no army left only wants a new one, and whoever can recruit nobody needs a building
    /// for that, unless mercenaries are there. Squads only come where a follower is left to join, unless they come by magic or
    /// are mercenaries, who come first unless it wants creatures. What is only for those who cast waits for one, and stands in the town that they
    /// come from, see <see cref="CasterLots"/>.
    /// </summary>
    /// <returns>Null when there is too little gold, or what is left of it would not last for the planned turns.</returns>
    private static CampaignCommand? ChoosePurchase(
        CampaignView campaign, int player, Predicate<BuildingDef>? builds, Predicate<UnitDef>? joins, Predicate<SkillDef>? learns)
    {
        CampaignState state = campaign.State;
        OpponentRules rules = campaign.Content.Rules.Opponent;
        Army? leading = LeadingArmyOf(campaign, player);
        Site[] places = [.. state.Sites.Where(site => site.Owner == player).OrderBy(site => leading is null ? 0 : campaign.Map.Grid.Distance(leading.Position, site.Position))];
        Site[] towns = [.. places.Where(site => campaign.PlaceOf(site).Ceiling > 0)];
        bool hasTroops = Array.Exists(places, site => TroopsAt(site).Count > 0);
        GameContent content = campaign.Content;
        IReadOnlyList<string>? focus = FocusOf(campaign, player);

        // Services like healers and taverns bring no troops, so they are never a branch, and neither is what an Enchanter needs of the mages.
        // Nobody draws lots for them either, see HealerLots, TavernLots and WorkshopLots. Only what the own branch needs of them is different.
        HashSet<string> branch = [.. content.Buildings.Values.Where(building => !building.IsService && !WorkshopLots.IsForWorkshops(content, building) && focus?.Contains(content.BranchOf(building).Id) == true).Select(building => building.Id)];
        int owned = state.Armies.Where(army => army.Obeys(player)).Sum(army => army.Squads.Count) + places.Sum(site => site.Buildings.Count + site.UnderWay.Count);

        // Much of what does not pay helps the whole realm, but only once. So one town gets all of it: the largest one whose people join.
        Site? home = towns.Where(town => campaign.PlaceOf(town).HasGuilds).OrderBy(town => campaign.AttitudeAt(town, player)).ThenByDescending(town => town.Buildings.Count + town.UnderWay.Count).FirstOrDefault();

        // Whom a people calls shows who they are, so now and then it wants nothing else, once some of its own branch stands.
        bool hasBranch = focus is null || home?.Buildings.Count(branch.Contains) >= rules.CreaturesAfter;
        bool wantsCreatures = hasTroops && hasBranch && Rng.ForPurpose(state.Seed, $"creatures-{player}", owned).Chance(rules.CreatureOdds);

        // Everybody has a few troops from the start. Those of its own branch make its armies different from others.
        bool wantsOwn = focus is not null && Rng.ForPurpose(state.Seed, $"own-{player}", owned).Chance(rules.OwnOdds);

        // Those who cast only learn in the town that they come from, so all of them come from one, and it gets all that is for them.
        Site? school = CasterLots.SchoolOf(campaign, player, home);
        bool hasCaster = CasterLots.TeachesAnybody(campaign, school);

        // Where the people of a town join nobody, its buildings only bring those who come to villages and temples.
        Lazy<UnitDef[]> elsewhere = new(() => [.. places.Where(site => !campaign.PlaceOf(site).HasGuilds).SelectMany(campaign.RecruitsAt).Distinct().Where(Joins)]);

        // Whatever has to stand before a building of its branch counts as part of it, like the hall of a guild. Nobody buys the hall
        // of another one, because it does nothing by itself.
        Ways troopWays = new(content, town => TroopsFor(town).Select(unit => unit.Building).OfType<string>());
        Ways creatureWays = new(content, town => campaign.TroopsOf(town).Where(IsCreature).Select(unit => unit.Building).OfType<string>());
        Ways branchWays = new(content, town => branch.Where(building => campaign.PlaceOf(town).HasRoomFor(content.Buildings[building])));
        Project[] underWay = [.. towns.SelectMany(campaign.UnderWayAt, (town, building) => new Project(town, building))];
        Project[] offers = [.. towns.SelectMany(town => campaign.OffersAt(town), (town, building) => new Project(town, building))
            .Where(project => !project.Building.IsService && builds?.Invoke(project.Building) != false && (hasCaster || !CasterLots.IsForCasters(content, project.Building))
                && (project.Building.Mana > 0 || LeadsToTroops(project)
                    || !campaign.TroopsOf(project.Town).Any(unit => unit.Building == project.Building.Id)))];
        Project[] projects = [.. offers.Where(project => (!WorkshopLots.IsForWorkshops(content, project.Building) || (focus is null ? troopWays : branchWays).Contain(project))
            && (IsOfOwnBranch(project) || (wantsCreatures && LeadsToCreatures(project))
            || (!BringsTroops(project) && content.DoesSomething(project.Building, content.Units.Values, content.Spells.Values))))];
        Project[] guilds = [];
        if (!hasTroops && !Array.Exists(underWay, LeadsToTroops))
        {
            // The own branch comes first, even if it begins with a building that brings nobody yet. If nobody would come of it, any other does.
            Predicate<Project>[] wishes =
            [
                project => BringsTroops(project) && IsOfOwnBranch(project), project => LeadsToTroops(project) && IsOfOwnBranch(project), BringsTroops, LeadsToTroops,
            ];
            guilds = wishes.Select(wish => Array.FindAll(offers, wish)).FirstOrDefault(found => found.Length > 0) ?? [];
        }

        if (HealerLots.ChooseHealing(campaign, player) is { } healing)
        {
            return healing;
        }

        if (leading is null || guilds.Length > 0)
        {
            projects = guilds;
        }
        else if (ChooseInvestment(campaign, player, projects.Where(project => project.Building.Pays), leading.Squads.Count >= rules.SquadsFirst ? rules.LatePayback : rules.Payback) is { } investment)
        {
            return investment;
        }
        else if (ChooseDeal(campaign, player, places) is { } deal)
        {
            return deal;
        }
        else if (ChooseArtifact(campaign, player, places) is { } artifact)
        {
            return artifact;
        }
        else if (CastleLots.ChooseImprovement(campaign, player, leading) is { } improvement)
        {
            return improvement;
        }
        else
        {
            projects = [.. projects.Where(project => project.Town == (CasterLots.IsForCasters(content, project.Building) ? school : home) && !project.Building.Pays && IsWorthIt(project))];
            if (wantsCreatures && !Array.Exists(underWay, LeadsToCreatures) && Array.Exists(projects, LeadsToCreatures))
            {
                projects = Array.FindAll(projects, LeadsToCreatures);
            }
            else if (wantsOwn && !towns.SelectMany(TroopsAt).Any(IsOwn) && !Array.Exists(underWay, BringsTroops) && Array.Exists(projects, BringsTroops))
            {
                projects = Array.FindAll(projects, BringsTroops);
            }
        }

        Rng dice = Rng.ForPurpose(state.Seed, $"purchase-{player}", owned);

        // Whoever fetches an artifact needs room where it lies. New squads would block the way of an army that wants nobody else.
        bool isFull = leading?.Squads.Count >= rules.FullArmy;
        bool KeepsRoom(Site site) => isFull && state.Artifacts.Exists(artifact => artifact.Site == site.Id);

        // Wherever it costs the least, and there as close to the leading army as possible. Only creatures come to a temple, so
        // one of those comes after all other places that cost as much. Otherwise a temple nearby would keep it from any soldiers.
        Site? place = places.Where(site => campaign.RecruitsLeftAt(site) > 0 && !KeepsRoom(site) && ReadyAt(site).Count > 0)
            .MinBy(site => (campaign.AttitudeAt(site, player), campaign.PlaceOf(site).Kind == PlaceKind.Temple));

        // Without followers the troops that a place could have are of no use, so the gold goes into buildings, unless there are mercenaries.
        bool lacksFollowers = place is null && Array.Exists(places, site => campaign.RecruitsLeftAt(site) > 0 && TroopsAt(site).Count > 0);
        (CampaignCommand Order, Squad Squad)[] mercenaries =
        [
            .. places.Where(site => !KeepsRoom(site)).SelectMany(site => campaign.MercenariesAt(site), (site, squad) => (new HireMercenary(site.Id, squad.Id), squad)),
            .. RoadLots.Mercenaries(campaign, player),
        ];
        if (joins is not null)
        {
            mercenaries = Array.FindAll(mercenaries, offer => joins(content.Units[offer.Squad.Unit]));
        }

        bool nobodyJoins = (!hasTroops || lacksFollowers) && mercenaries.Length == 0;
        if (leading is not null && (leading.Squads.Count >= rules.GearAfter || nobodyJoins) && KitLots.Choose(campaign, player, leading) is { } gear)
        {
            return gear;
        }

        if (leading is not null && KitLots.ChooseAtHome(campaign, player, leading) is { } fitting)
        {
            return fitting;
        }

        // Whoever comes back knows more than somebody new, so this comes before a mage for hire.
        if (TempleLots.ChooseReturn(campaign, player, leading) is { } hero)
        {
            return hero;
        }

        if (leading is not null && school is not null && !KeepsRoom(school) && CasterLots.Hire(campaign, player, school, joins) is { } caster)
        {
            return caster;
        }

        // Somebody waits for it, who takes everything along that they have learned.
        if (leading is not null && TempleLots.ChooseBuilding(campaign, player, builds) is { } temple)
        {
            return temple;
        }

        // What a champion learns stays theirs, and costs neither a follower nor goods.
        if (leading is not null && StudyLots.Choose(campaign, player, leading, learns, (army, threats) => WillFight(campaign, army, threats)) is { } study)
        {
            return study;
        }

        // It makes more of everybody whom the army is ever going to have, so it comes before more squads and before luck.
        if (leading is not null && home is not null && guilds.Length == 0 && WorkshopLots.Choose(campaign, player, leading, home, builds) is { } workshop)
        {
            return workshop.Order;
        }

        // Without a lord it wants a hero, who can become one.
        IReadOnlyList<UnitDef> ready = place is null ? [] : ReadyAt(place);
        UnitDef[] heroes = state.Players[player].Lord is null ? [.. ready.Where(unit => unit.Role == UnitRole.Champion)] : [];
        UnitDef[] creatures = wantsCreatures ? [.. ready.Where(IsCreature)] : [];

        // As long as many more squads fit into the leading army, another one makes it stronger than a building, if somebody can join.
        // Whoever wants creatures first builds what calls them, if none can come yet. As long as it is under way, others can join.
        bool lacksCreatures = wantsCreatures && !Array.Exists(underWay, LeadsToCreatures) && !places.SelectMany(TroopsAt).Any(IsCreature);
        bool needsSquads = !lacksCreatures && leading?.Squads.Count < rules.SquadsFirst && (place is not null || mercenaries.Length > 0);

        if (leading is not null && home is not null && HealerLots.ChooseBuilding(campaign, player, home, needsSquads, builds) is { } healers)
        {
            return healers;
        }

        if (leading is not null && home is not null && StudyLots.ChooseBuilding(campaign, player, leading, home, builds, learns) is { } lessons)
        {
            return lessons;
        }

        // Nobody can join at all, and mercenaries need no follower.
        if (leading is not null && home is not null && lacksFollowers && mercenaries.Length == 0 && TavernLots.ChooseBuilding(campaign, player, home, builds) is { } tavern)
        {
            return tavern;
        }

        // Whoever joins marches off in the same turn, so the gold has to last while everybody marches and needs everything.
        int price;
        int perTurn;
        CampaignCommand purchase;
        if (projects.Length > 0 && !needsSquads && (dice.Chance(rules.BuildingOdds) || nobodyJoins))
        {
            Project project = projects[dice.Next(projects.Length)];

            // As long as the army is small, there has to be enough left for whoever can join in the next turn.
            int saved = lacksCreatures || leading?.Squads.Count >= rules.SquadsFirst ? 0
                : places.Where(site => campaign.RecruitsLeftAt(site) == 0).SelectMany(site => ReadyAt(site).Where(unit => unit.Role != UnitRole.Champion).Select(unit => campaign.PriceAt(site, unit))).DefaultIfEmpty().Max();
            price = project.Building.Price + saved;

            // Whatever is under way only pays once it stands, and until then nobody should count on it.
            perTurn = Math.Min(campaign.NetIncomeOf(player), campaign.NetIncomeOnceBuilt(project.Town, project.Building));
            purchase = new ConstructBuilding(project.Town.Id, project.Building.Id);
        }
        else if (mercenaries.Length > 0 && heroes.Length == 0 && creatures.Length == 0)
        {
            // They take neither a follower nor a recruit of the place, so they come before other recruits.
            (purchase, Squad squad) = mercenaries[dice.Next(mercenaries.Length)];
            price = campaign.WorthOf(squad);
            perTurn = campaign.NetIncomeOnTheMarch(player, squad);
        }
        else if (place is not null)
        {
            IReadOnlyList<UnitDef> troops = heroes.Length > 0 ? heroes
                : creatures.Length > 0 ? creatures
                : OfOneRace(ready, campaign.PeopleOf(place));
            if (wantsOwn && troops.Any(IsOwn))
            {
                troops = [.. troops.Where(IsOwn)];
            }

            UnitDef unit = DrawOne(troops);
            if (unit.Mana > 0 && school is not null && place != school)
            {
                // Whoever casts joins where they learn. If nobody can today, somebody else comes here instead.
                if (campaign.RecruitsLeftAt(school) > 0 && !KeepsRoom(school) && ReadyAt(school).Contains(unit))
                {
                    place = school;
                }
                else if (troops.Any(other => other.Mana == 0))
                {
                    unit = DrawOne([.. troops.Where(other => other.Mana == 0)]);
                }
            }

            // A champion who joins where their school stands begins there on the same day, so there has to be enough for both.
            price = campaign.PriceAt(place, unit) + (leading is null ? 0 : StudyLots.PriceToBegin(campaign, leading, place, unit, learns));
            perTurn = campaign.NetIncomeOnTheMarch(place, unit);
            purchase = new RecruitSquad(place.Id, unit.Id);
        }
        else
        {
            return null;
        }

        return CanAfford(campaign, player, price, perTurn) ? purchase : null;

        bool Joins(UnitDef unit) => joins is null || joins(unit);

        IReadOnlyList<UnitDef> TroopsAt(Site site) => Willing(campaign.RecruitableTroops(site));

        IReadOnlyList<UnitDef> ReadyAt(Site site) => Willing(campaign.TroopsReadyAt(site));

        IReadOnlyList<UnitDef> Willing(IReadOnlyList<UnitDef> troops) => joins is null ? troops : [.. troops.Where(Joins)];

        // Draws a race first, as often as its people have picked it. With the versions of all of them at once, those who mix
        // races would hardly ever call a creature or a hero. Whoever belongs to no race can always be drawn.
        IReadOnlyList<UnitDef> OfOneRace(IReadOnlyList<UnitDef> troops, FactionDef people)
        {
            string[] picks = [.. people.Races.Where(race => troops.Any(unit => unit.Race == race))];
            string? drawn = picks.Length == 0 ? null : picks[Rng.ForPurpose(state.Seed, $"race-{player}", owned).Next(picks.Length)];
            return [.. troops.Where(unit => unit.Race is null || unit.Race == drawn)];
        }

        // Outsiders only come instead of troops of the same building. With lots of their own they would cost their people heroes, who
        // win more than they cost.
        UnitDef DrawOne(IReadOnlyList<UnitDef> troops)
        {
            UnitDef[] usual = [.. troops.Where(unit => !IsInstead(unit))];
            UnitDef drawn = usual[dice.Next(usual.Length)];
            UnitDef[] same = [drawn, .. troops.Where(unit => IsInstead(unit) && unit.Building == drawn.Building)];
            return same.Length == 1 ? drawn : same[dice.Next(same.Length)];

            bool IsInstead(UnitDef unit) => unit.Mercenary && troops.Any(other => !other.Mercenary && other.Building == unit.Building);
        }

        bool IsOwn(UnitDef unit) => unit.Role != UnitRole.Champion && unit.Building is { } last && branch.Contains(last)
            && !content.Places.Values.Any(start => start.Buildings?.Contains(last) == true);

        bool IsCreature(UnitDef unit) => Joins(unit) && !content.IsOfThePeople(unit) && unit.Role != UnitRole.Champion;

        bool LeadsToCreatures(Project project) => creatureWays.Contain(project);

        IReadOnlyList<UnitDef> TroopsFor(Site town) => campaign.AttitudeAt(town, player) == Attitude.Hostile ? elsewhere.Value : Willing(campaign.RecruitsAt(town));

        bool BringsTroops(Project project) => TroopsFor(project.Town).Any(unit => unit.Building == project.Building.Id);

        bool LeadsToTroops(Project project) => troopWays.Contain(project);

        bool IsOfOwnBranch(Project project) => focus is null || branch.Contains(project.Building.Id) || branchWays.Contain(project);

        // Nobody needs training for troops that do not come yet, or more room as long as there is some for guards.
        bool IsWorthIt(Project project) => (project.Building.Room == 0 || campaign.FreeRoomAt(project.Town) == 0)
            && (project.Building.Training == 0 || TroopsAt(project.Town)
                .Any(unit => unit.Building is { } own && content.Buildings[own].District == project.Building.District));
    }

    /// <summary>
    /// The first building of the only branch in which a player buys buildings for troops, or null if it buys them in every
    /// branch. Spreading the gold over all of them makes it much weaker, see the balance page. The way to a district of two guilds
    /// leads through both of them and is long. So whoever goes for that also takes a branch of one of them, and has troops of its own until then.
    /// </summary>
    internal static IReadOnlyList<string>? FocusOf(CampaignView campaign, int player) => FocusOf(campaign, player, Rng.ForPurpose(campaign.State.Seed, $"focus-{player}", 0));

    /// <param name="dice">Thrown once for whether there is a branch, once for which, and a third time only when the way there leads through other guilds.</param>
    internal static IReadOnlyList<string>? FocusOf(CampaignView campaign, int player, Rng dice)
    {
        if (!dice.Chance(campaign.Content.Rules.Opponent.FocusOdds))
        {
            return null;
        }

        GameContent content = campaign.Content;
        (UnitDef Unit, string Root)[] recruits = [.. content.RecruitsOf(campaign.State.Players[player].Faction).Where(unit => unit.Building is not null)
            .Select(unit => (unit, content.BranchOf(content.Buildings[unit.Building!]).Id))];
        string[] roots = [.. recruits.Select(recruit => recruit.Root).Distinct().Order(StringComparer.Ordinal)];
        if (Draw(roots) is not { } drawn)
        {
            return null;
        }

        string own = content.Buildings[drawn].District;
        string[] guilds = [.. content.NeededFor(content.Buildings[drawn], []).Select(step => step.District).Where(district => district != own).Distinct()];
        return Draw([.. roots.Where(root => guilds.Contains(content.Buildings[root].District))]) is { } first ? [drawn, first] : [drawn];

        string? Draw(string[] some)
        {
            string[] lots = [.. some.SelectMany(root => Enumerable.Repeat(root, IsFavoured(root) ? content.Rules.Opponent.FavouredLots : 1))];
            return lots.Length == 0 ? null : lots[dice.Next(lots.Length)];
        }

        // Customs for all troops favour no branch, and neither do the few elite squads that come on top of the others.
        bool IsFavoured(string root) => Array.Exists(recruits, recruit => recruit.Unit is { Conventional: true, Elite: false } && recruit.Root == root
            && content.Cultures[campaign.State.Players[player].Faction.Culture].Customs?.Any(custom => custom.Role == recruit.Unit.Role) == true);
    }

    /// <summary>
    /// The project that pays for itself the best, if there is the gold for it and it takes no longer than the rules say. The turns
    /// until it stands count as well, and so does everything that is under way already, because the same followers cannot work in
    /// all of it, wherever they live now. Nobody goes hungry for it: what is left of the gold still has to buy as much food as without it, and it has to
    /// last until the project stands. Followers with nothing to do elsewhere will come to work in it, so it counts them.
    /// </summary>
    /// <param name="payback">Within how many turns from now it has to earn its price.</param>
    private static ConstructBuilding? ChooseInvestment(CampaignView campaign, int player, IEnumerable<Project> projects, int payback)
    {
        Project[] offers = [.. projects.Where(project => campaign.CanPay(player, project.Building.Price, at: project.Town, by: null))];
        if (offers.Length == 0)
        {
            return null;
        }

        int gold = campaign.GoldOf(player);
        int perTurn = Math.Min(0, campaign.NetIncomeOf(player));
        int hungry = campaign.HungerOf(player).Missing;
        int before = campaign.NetIncomeOnceBuilt(player);
        return offers.Where(offer => payback > offer.Building.Turns && gold - offer.Building.Price + (perTurn * offer.Building.Turns) >= 0)
            .Select(offer => (Offer: offer, Earned: ((long)campaign.NetIncomeOnceBuilt(offer.Town, offer.Building) - before) * (payback - offer.Building.Turns)))
            .Where(choice => choice.Earned >= choice.Offer.Building.Price)
            .OrderByDescending(choice => choice.Earned * FixedMath.Whole / choice.Offer.Building.Price)
            .Where(choice => campaign.HungerAfterPaying(player, choice.Offer.Building.Price).Missing <= hungry)
            .Select(choice => new ConstructBuilding(choice.Offer.Town.Id, choice.Offer.Building.Id))
            .FirstOrDefault();
    }

    /// <summary>
    /// Better trade from a merchant who stays at one of its places or stands with one of its armies, if there is the gold for it.
    /// Like any other investment it has to pay for itself in the time that the rules say, and also before it ends.
    /// </summary>
    private static CampaignCommand? ChooseDeal(CampaignView campaign, int player, Site[] places)
    {
        TravellerRules rules = campaign.Content.Rules.Travellers;
        if (campaign.State.Players[player].TradeDeal > 0 || campaign.GoldOf(player) < rules.TradePrice
            || (Array.Find(places, site => campaign.MerchantsAt(site).Count > 0) is { } market ? new BuyTrade(market.Id) : RoadLots.Deal(campaign, player)) is not { } deal)
        {
            return null;
        }

        long gain = (long)campaign.NetIncomeWithDeal(player) - campaign.NetIncomeOf(player);
        return gain * Math.Min(campaign.Content.Rules.Opponent.Payback, rules.TradeTurns) >= rules.TradePrice ? deal : null;
    }

    /// <summary>
    /// The dearest artifact that a merchant sells at one of its places, or to one of its armies on the road, if a champion of the
    /// player can carry it and the gold lasts.
    /// </summary>
    private static CampaignCommand? ChooseArtifact(CampaignView campaign, int player, Site[] places)
    {
        if (campaign.ChampionsOf(player).Count == 0)
        {
            return null;
        }

        int perTurn = campaign.NetIncomeOf(player);
        bool hasCaster = campaign.HasCaster(player);
        return places.SelectMany(
                site => campaign.MerchantsAt(site).Select(merchant => merchant.Artifact).OfType<string>(),
                (site, artifact) => (Order: (CampaignCommand)new BuyArtifact(site.Id, artifact), Artifact: campaign.Content.Artifacts[artifact]))
            .Concat(RoadLots.Artifacts(campaign, player))
            .Where(offer => (hasCaster || !CasterLots.IsForCasters(offer.Artifact)) && CanAfford(campaign, player, offer.Artifact.Price, perTurn))
            .OrderByDescending(offer => offer.Artifact.Price).ThenBy(offer => offer.Artifact.Id, StringComparer.Ordinal)
            .Select(offer => offer.Order)
            .FirstOrDefault();
    }

    /// <summary>Whether the gold of a player covers a price, and what is left lasts for the planned turns.</summary>
    /// <param name="perTurn">What the player would have more or less after every turn then.</param>
    internal static bool CanAfford(CampaignView campaign, int player, int price, int perTurn)
    {
        int left = campaign.GoldOf(player) - price;
        return left >= 0 && left + ((long)perTurn * campaign.Content.Rules.Opponent.PlannedTurns) >= 0;
    }

    /// <param name="threats">Null for creatures, which fear nobody.</param>
    private static MoveArmy? ChooseStep(CampaignView campaign, Army whole, Threats? threats)
    {
        Army army = MarchingOf(whole, threats);
        if (army.Squads.Count == 0)
        {
            return null;
        }

        if (threats is not null && SiegeLots.HoldOf(campaign, army, threats) is { } castle)
        {
            return campaign.IsEquipped(army.Owner, castle) && campaign.PlanTravel(army, castle.Position) is { ReachableSteps: > 0 }
                ? new MoveArmy(army.Id, castle.Position, army == whole ? null : [.. army.Squads.Select(squad => squad.Id)]) : null;
        }

        TravelField costs = campaign.TravelCosts(army);
        TravelPlan? plan = threats is null ? PlansFor(campaign, army, Wild.GoalsOf(campaign, army, costs), costs).FirstOrDefault() : ChoosePlan(campaign, army, threats, costs);
        if (plan is null or { ReachableSteps: 0 })
        {
            return null;
        }

        // Nobody can stop where a friend stands. The last tile in reach is always free, or the goal itself. If that is a friend
        // who wants nobody else, the army waits.
        List<GridPoint> way = [.. plan.Path.Steps.Take(plan.ReachableSteps).Select(step => step.Point)];
        int stop = way.FindIndex(Math.Min(TilesAtATime, way.Count) - 1, tile => campaign.ArmyAt(tile) is null);
        GridPoint to = stop < 0 ? way[^1] : way[stop];
        return CanEnter(campaign, army, to) ? new MoveArmy(army.Id, to, army == whole ? null : [.. army.Squads.Select(squad => squad.Id)]) : null;
    }

    /// <summary>
    /// Those of an army who would march: everybody but the champions who study, as long as the town where they do so can be held. They are
    /// the same army with fewer squads, so whoever asks which army it is asks for its id.
    /// </summary>
    private static Army MarchingOf(Army army, Threats? threats) => CampaignView.FreeToMarch(army) is var free && (free.Count == army.Squads.Count || threats?.IsDangerous(army.Position, army) != false)
        ? army : new Army { Id = army.Id, Owner = army.Owner, Position = army.Position, Squads = [.. free] };

    /// <summary>Whether anybody of an army can go anywhere without giving up what they study.</summary>
    private static bool IsFree(Army army) => army.Squads.Exists(squad => squad.Study is null);

    /// <summary>Whether an army goes to where it can attack somebody in this turn, and so needs everybody.</summary>
    internal static bool WillFight(CampaignView campaign, Army army, Threats threats) => MarchingOf(army, threats) is { Squads.Count: > 1 } marching
        && ChoosePlan(campaign, marching, threats, campaign.TravelCosts(marching)) is { EndsInBattle: true } plan && plan.ReachableSteps == plan.Path.Steps.Count;

    /// <summary>Whether an army may end a move on this tile: nobody is there, somebody else, or a friend who wants all of it.</summary>
    private static bool CanEnter(CampaignView campaign, Army army, GridPoint tile) =>
        campaign.ArmyAt(tile) is not { } other || other.Id == army.Id || other.Owner != army.Owner
            || other.Squads.Count + army.Squads.Count <= campaign.Content.Rules.Opponent.FullArmy;

    /// <summary>Whether a player knows any town of a rival, as it was when they last saw it.</summary>
    private static bool KnowsTownOfRival(CampaignView campaign, int player) =>
        campaign.State.Sites.Exists(site => site.Owner != player && site.Owner != Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Town);

    /// <summary>
    /// The way to the best goal, unless the army would end its turn where a much stronger enemy can attack it. An army that
    /// is in such danger already withdraws to its own places, where the guards help it, and to a safe one if it can. Without
    /// any places it goes on as if nobody was there.
    /// </summary>
    /// <returns>Null when the army should stay where it is.</returns>
    private static TravelPlan? ChoosePlan(CampaignView campaign, Army army, Threats threats, TravelField costs)
    {
        // Whoever follows others waits until the way is safe, and does not look for something else meanwhile.
        IEnumerable<TravelPlan> plans = PlansFor(campaign, army, GoalsOf(campaign, army, threats, costs).Select(goal => goal.Place), costs);
        bool risksEverything = LastGoals(campaign, army, costs).Any();
        TravelPlan? best = plans.Take(LeaderOf(campaign, army) is null ? MostPlans : 1).FirstOrDefault(plan =>
            risksEverything || !threats.IsDangerous(plan.ReachableSteps > 0 ? plan.Path.Steps[plan.ReachableSteps - 1].Point : army.Position, army));
        if (best is not null || !threats.IsDangerous(army.Position, army))
        {
            return best;
        }

        List<GridPoint> refuges = [.. threats.Places.OrderBy(place => threats.IsDangerous(place, army)).ThenBy(costs.CostOf)];
        return refuges.Count == 0 ? plans.FirstOrDefault() : refuges[0] == army.Position ? null : PlansFor(campaign, army, refuges, costs).FirstOrDefault();
    }

    /// <summary>
    /// The ways to some goals. Only a friend in the way can stop a rested army, and then it looks for something else to do.
    /// Whoever has marched already stays until tomorrow, because a step towards another goal would lead away from the best one.
    /// A friend who wants nobody else is no goal at all.
    /// </summary>
    private static IEnumerable<TravelPlan> PlansFor(CampaignView campaign, Army army, IEnumerable<GridPoint> goals, TravelField costs)
    {
        bool isRested = CampaignView.MovementLeft(army.Squads) >= campaign.FullMovement(army.Squads);
        return goals.Where(goal => CanEnter(campaign, army, goal)).Select(goal => campaign.PlanTravel(army, goal, costs: costs)).OfType<TravelPlan>()
            .Where(plan => plan.ReachableSteps > 0 || !isRested);
    }

    /// <summary>The army that everything turns on: that of the lord, or the strongest one of a faction without a lord.</summary>
    private static Army? LeadingArmyOf(CampaignView campaign, int player) => campaign.ArmyOfLord(player)
        ?? campaign.State.Armies.Where(army => army.Obeys(player)).MaxBy(army => campaign.StrengthOf(army.Squads));

    /// <summary>The leading army, if this is another one that could still join it. It keeps room for whoever studies and comes back to it.</summary>
    private static Army? LeaderOf(CampaignView campaign, Army army) => LeadingArmyOf(campaign, army.Owner) is { } lead && lead.Id != army.Id
        && lead.Squads.Count + army.Squads.Count + campaign.State.Armies.Where(other => other.Obeys(army.Owner) && other.Id != lead.Id && other.Id != army.Id).Sum(other => other.Squads.Count(squad => squad.Study is not null))
            <= campaign.Content.Rules.Opponent.FullArmy ? lead : null;

    /// <summary>Whether an army goes for its rivals before anything else. A full one has nothing left to wait for, and in the end everybody does.</summary>
    private static bool IsHunting(CampaignView campaign, Army army) =>
        army.Squads.Count >= campaign.Content.Rules.Opponent.FullArmy || campaign.State.Turn > PatienceOf(campaign, army.Owner);

    /// <summary>
    /// Who looks for the towns of rivals while the player knows none, so that the leading army knows where to go once it hunts: the smallest army besides that one, as
    /// soon as it has some squads.
    /// </summary>
    /// <returns>Null for nobody.</returns>
    private static Army? ScoutOf(CampaignView campaign, int player) => LeadingArmyOf(campaign, player) is { } lead
        && (IsHunting(campaign, lead) || lead.Squads.Count >= campaign.Content.Rules.Opponent.ScoutAfter)
        && !KnowsTownOfRival(campaign, player)
            ? campaign.State.Armies.Where(army => army.Obeys(player) && army != lead && IsFree(army)).OrderBy(army => army.Squads.Count).ThenBy(army => army.Id).FirstOrDefault() : null;

    /// <summary>
    /// For somebody who has lost the town where they began, and every other whose people would join them: all towns that they
    /// could live in again, and after those whatever keeps their rivals in the game. Nobody grows any more without a town, so
    /// they risk everything for it instead of running for ever. But guards of nobody are not worth the last battle of a war, so
    /// a town of theirs only counts for an army that is as strong as they are.
    /// </summary>
    private static IEnumerable<GridPoint> LastGoals(CampaignView campaign, Army army, TravelField costs)
    {
        int player = army.Owner;
        bool CouldLiveIn(Site site) => campaign.PlaceOf(site).Kind == PlaceKind.Town && campaign.AttitudeAt(site, player) != Attitude.Hostile;
        if (campaign.StartOf(player) is not { } start || campaign.SiteAt(start) is not { } first || campaign.PlaceOf(first).Kind != PlaceKind.Town
            || campaign.State.Sites.Exists(site => site.Owner == player && CouldLiveIn(site)))
        {
            return [];
        }

        IEnumerable<GridPoint> homes = campaign.State.Sites.Where(CouldLiveIn)
            .Where(town => town.Owner != Player.Nobody || campaign.StrengthAt(town.Position, army.Squads) >= campaign.StrengthAt(town.Position, campaign.DefendersAt(town.Position)))
            .Select(town => town.Position);
        IEnumerable<GridPoint> rivals = Targets(campaign, player).Where(target => KeepsAlive(campaign, target)).Select(target => target.Position);
        return Closest(homes).Concat(Closest(rivals)).Distinct();

        IEnumerable<GridPoint> Closest(IEnumerable<GridPoint> places) => costs.Closest(places, place => place).Select(place => place.Item);
    }

    /// <summary>Only a town and the army of a lord keep a rival in the game, so its villages and hamlets can wait.</summary>
    private static bool KeepsAlive(CampaignView campaign, Target target) => target.Owner != Player.Nobody
        && ((campaign.SiteAt(target.Position) is { } place && campaign.PlaceOf(place).Kind == PlaceKind.Town) || LeadingArmyOf(campaign, target.Owner)?.Position == target.Position);

    /// <summary>
    /// What an army of a computer player would do next, and why. It decides nothing: reports ask, to say what a player does all the time.
    /// </summary>
    /// <returns>Where it goes, and everything that it would like better but does not dare to go for. Null for whoever stays where they are.</returns>
    public static (Goal? Next, IReadOnlyList<Goal> Feared) Explain(CampaignView campaign, Army army)
    {
        Threats threats = new(campaign, army.Owner);
        army = MarchingOf(army, threats);
        if (army.Squads.Count == 0)
        {
            return (null, []);
        }

        TravelField costs = campaign.TravelCosts(army);
        TravelPlan? plan = ChoosePlan(campaign, army, threats, costs);
        GridPoint? last = plan is { Path.Steps: [.., var step] } ? step.Point : null;
        Goal[] goals = [.. GoalsOf(campaign, army, threats, costs).Take(MostPlans)];
        int next = Array.FindIndex(goals, goal => goal.Place == last);
        return (last is not { } place ? null : next < 0 ? new Goal(place, Aim.Refuge) : goals[next], next < 0 ? goals : goals[..next]);
    }

    /// <summary>Where an army would like to go, the best first. It heals on the way, so it never waits for that.</summary>
    private static IEnumerable<Goal> GoalsOf(CampaignView campaign, Army army, Threats threats, TravelField costs)
    {
        GameRules rules = campaign.Content.Rules;
        if (LeaderOf(campaign, army) is null)
        {
            foreach (GridPoint goal in LastGoals(campaign, army, costs))
            {
                yield return new Goal(goal, Aim.LastStand);
            }
        }

        // An artifact that lies at a place of its own waits for a champion, so an army that has one fetches it first.
        Site[] waiting = army.Squads.Exists(squad => campaign.Content.Units[squad.Unit].Role == UnitRole.Champion)
            ? [.. campaign.State.Sites.Where(site => site.Owner == army.Owner && site.Position != army.Position && campaign.State.Artifacts.Exists(artifact => artifact.Site == site.Id))]
            : [];
        if (waiting.Length > 0)
        {
            foreach ((Site place, int _) in costs.Closest(waiting, site => site.Position))
            {
                yield return new Goal(place.Position, Aim.Artifact);
            }
        }

        if (army.Id == LeadingArmyOf(campaign, army.Owner)?.Id && KitLots.FindSmiths(campaign, army, costs) is { } smiths)
        {
            yield return new Goal(smiths.Position, Aim.Smiths);
        }

        if (CastleLots.FindLord(campaign, army, costs) is { } lord)
        {
            yield return new Goal(lord.Position, Aim.Reward);
        }

        if (HealerLots.FindHealers(campaign, army, costs) is { } healers)
        {
            yield return new Goal(healers.Position, Aim.Healers);
        }

        if (army.Id == ScoutOf(campaign, army.Owner)?.Id && Scout.FindTowns(campaign, army.Owner, costs) is { } hidden)
        {
            yield return new Goal(hidden, Aim.Seek);
        }

        if (LeaderOf(campaign, army) is { } leader)
        {
            yield return new Goal(leader.Position, Aim.Join);
        }

        if (army.Squads.Count < rules.Opponent.Reserve && army.Id != LeadingArmyOf(campaign, army.Owner)?.Id
            && campaign.State.Sites.Where(site => site.Owner == army.Owner && campaign.PlaceOf(site).HasGuilds).MaxBy(site => campaign.PlaceOf(site).Fame) is { } home)
        {
            // Alone they would only die one by one, so they wait for others at home. Until then they take what nobody defends.
            foreach ((Target free, int _) in costs.Closest(Targets(campaign, army.Owner).Where(target => target.Needed == 0), target => target.Position))
            {
                yield return new Goal(free.Position, Aim.Empty);
            }

            yield return new Goal(home.Position, Aim.Gather);
            yield break;
        }

        int strength = campaign.StrengthOf(army.Squads);
        int perTurn = campaign.NetIncomeOf(army.Owner);

        // Whoever runs out of gold looks for places that pay first. Whoever does not hunt yet takes what they know of before
        // they look around.
        bool isShort = campaign.GoldOf(army.Owner) + ((long)perTurn * rules.Opponent.PlannedTurns) < 0;
        bool isHunting = IsHunting(campaign, army);
        ILookup<bool, Target> targets = Targets(campaign, army.Owner)
            .Where(target => IsEnough(campaign, strength, army.Squads.Count, target)).ToLookup(IsFirstChoice);
        IEnumerable<Goal> others = Closest(targets[false]);
        foreach (Goal goal in isHunting ? Closest(targets[true].Where(target => (threats.IsAlarming(target.Position) || KeepsAlive(campaign, target)) && CanCatch(target))) : [])
        {
            yield return goal;
        }

        // Whoever hunts, but does not know where, looks around first. Whoever knows it and is too weak grows stronger with creatures and free places.
        bool isSearching = isHunting && !KnowsTownOfRival(campaign, army.Owner);
        foreach (Goal goal in Closest(targets[true]).Concat(isSearching ? [] : others))
        {
            yield return goal;
        }

        if (!campaign.State.Armies.Exists(IsCatchingUp) && Scout.FindLookout(campaign, costs) is { } lookout)
        {
            yield return new Goal(lookout, Aim.Look);
        }

        foreach (Goal goal in isSearching ? others : [])
        {
            yield return goal;
        }

        IEnumerable<Goal> Closest(IEnumerable<Target> all) => costs.Closest(all, target => target.Position)
            .Select(target => new Goal(target.Item.Position, threats.IsAlarming(target.Item.Position) ? Aim.Alarm : target.Item.Owner == Player.Nobody ? Aim.Nobody : Aim.Rival));

        // An army marches as far as whoever hunts it, so one out of reach would run ahead of them for ever. Places cannot run.
        bool CanCatch(Target target) => campaign.SiteAt(target.Position) is not null || costs.IsWithin(target.Position, CampaignView.MovementLeft(army.Squads));

        // Those who follow the leading army would never reach it if it only looked around all the time.
        bool IsCatchingUp(Army other) => other.Obeys(army.Owner) && IsFree(other) && LeaderOf(campaign, other)?.Id == army.Id
            && costs.IsWithin(other.Position, 2 * campaign.FullMovement(other.Squads));

        bool IsFirstChoice(Target target) =>
            (isHunting && target.Owner != Player.Nobody) || (isShort && campaign.SiteAt(target.Position) is { } site && campaign.PlaceOf(site).Kind != PlaceKind.Lair)
                || threats.IsAlarming(target.Position);
    }

    /// <summary>Everything that could be attacked.</summary>
    private static IEnumerable<Target> Targets(CampaignView campaign, int owner)
    {
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner != owner && SiegeLots.CanTry(campaign, owner, army.Position)))
        {
            yield return TargetAt(campaign, owner, army.Position, army.Owner, campaign.DefendersAt(army.Position), campaign.Content.Rules.Opponent.SiteOdds);
        }

        // A lair that was emptied by someone else is not worth the way.
        foreach (Site site in campaign.State.Sites.Where(site => site.Owner != owner && campaign.ArmyAt(site.Position) is null && !campaign.IsAtPeace(site) && SiegeLots.CanTry(campaign, owner, site.Position)
            && (site.EmptyUntil is null || campaign.PlaceOf(site).Kind != PlaceKind.Lair)))
        {
            yield return TargetAt(campaign, owner, site.Position, site.Owner, ExpectedAt(campaign, site), OddsAt(campaign, site));
        }
    }

    /// <summary>Whether an army is as strong as a computer player wants to be before it attacks a place.</summary>
    public static bool Dares(CampaignView campaign, Army army, Site site) => IsEnough(
        campaign, campaign.StrengthOf(army.Squads), army.Squads.Count,
        TargetAt(campaign, army.Owner, site.Position, site.Owner, ExpectedAt(campaign, site), OddsAt(campaign, site)));

    /// <summary>
    /// Everybody whom a computer player expects at a place. An army that it saw there counts for some turns, although it may have left. If
    /// not, it would forget whoever is too strong for it as soon as it turned away, and come back at once, again and again.
    /// </summary>
    public static List<Squad> ExpectedAt(CampaignView campaign, Site site) =>
        campaign.LastSeenAt(site.Position) is { } army && campaign.State.Turn - campaign.SeenOn(site.Position) <= campaign.Content.Rules.Opponent.Remembers
            ? [.. army.Squads, .. site.Defenders()] : campaign.DefendersAt(site.Position);

    private static bool IsEnough(CampaignView campaign, int strength, int squads, Target target) =>
        Combat.StrengthWithSlots(strength, squads, campaign.SlotsAt(target.Position)) * (long)FixedMath.Whole >= target.Needed;

    /// <summary>
    /// Fights with creatures bring gold, so they must not cost more than that. Villages and towns are worth more, and a rival has to be
    /// beaten in any case. All who defend a place count, also those who have to wait until there is room for them.
    /// </summary>
    private static Target TargetAt(CampaignView campaign, int owner, GridPoint position, int other, List<Squad> defenders, int odds) =>
        new(position, other, campaign.StrengthAt(position, defenders) * (long)(other == Player.Nobody ? odds : campaign.State.Players[owner].RivalOdds ?? RivalOddsAt(campaign, owner, position)));

    /// <summary>
    /// Whoever attacks a town and loses gives the war away, so an army comes with enough for that. But a rival who only stays at home
    /// gets no weaker by itself, so whoever has waited for long enough risks a little more in every turn.
    /// </summary>
    private static int RivalOddsAt(CampaignView campaign, int owner, GridPoint position)
    {
        OpponentRules rules = campaign.Content.Rules.Opponent;
        return campaign.SiteAt(position) is { } site && campaign.PlaceOf(site).IsStronghold
            ? Math.Max(rules.RivalOdds, rules.SiegeOdds - (rules.SiegeHaste * Math.Max(0, campaign.State.Turn - PatienceOf(campaign, owner)))) : rules.RivalOdds;
    }

    /// <summary>For a place that nobody owns.</summary>
    private static int OddsAt(CampaignView campaign, Site site) =>
        campaign.PlaceOf(site).Home is null ? campaign.Content.Rules.Opponent.SiteOdds : campaign.Content.Rules.Opponent.PlaceOdds;

    /// <summary>After so many turns this player goes for its rivals first. Some do so much earlier than others.</summary>
    private static int PatienceOf(CampaignView campaign, int player)
    {
        OpponentRules rules = campaign.Content.Rules.Opponent;
        return Rng.ForPurpose(campaign.State.Seed, $"patience-{player}", 0).Between(rules.Patience, Math.Max(rules.Patience, rules.LatestPatience));
    }

    /// <summary>Why a computer player sends an army somewhere.</summary>
    public enum Aim
    {
        /// <summary>It has lost all of its towns and risks everything.</summary>
        LastStand,

        /// <summary>An artifact waits at a place of its own.</summary>
        Artifact,
        Smiths,
        Healers,

        /// <summary>The lord of a castle, who owes it something.</summary>
        Reward,

        /// <summary>To the leading army.</summary>
        Join,

        /// <summary>A place that nobody defends, for squads that wait for others.</summary>
        Empty,

        /// <summary>Home, to wait for others there.</summary>
        Gather,

        /// <summary>An enemy who could be at one of its places next.</summary>
        Alarm,

        /// <summary>A place or an army of a rival.</summary>
        Rival,

        /// <summary>Creatures, or a place that belongs to nobody.</summary>
        Nobody,

        /// <summary>To see what is there.</summary>
        Look,

        /// <summary>To find a town of a rival.</summary>
        Seek,

        /// <summary>A place of its own, away from somebody stronger.</summary>
        Refuge,
    }

    /// <summary>Where an army of a computer player would like to go, and why.</summary>
    public readonly record struct Goal(GridPoint Place, Aim Aim);

    private readonly record struct Project(Site Town, BuildingDef Building);

    /// <summary>What towns still have to build for certain buildings. Each town is looked at once, because the computer asks about all that it could begin.</summary>
    /// <param name="wanted">Ids of the buildings that matter in a town.</param>
    private sealed class Ways(GameContent content, Func<Site, IEnumerable<string>> wanted)
    {
        private readonly Dictionary<string, HashSet<string>> _needed = [];

        /// <summary>Whether a building is one of them, or has to stand before one of them.</summary>
        public bool Contain(Project project)
        {
            if (!_needed.TryGetValue(project.Town.Id, out HashSet<string>? needed))
            {
                needed = [.. wanted(project.Town).Distinct().SelectMany(last => content.NeededFor(content.Buildings[last], project.Town.Buildings)).Select(building => building.Id)];
                _needed.Add(project.Town.Id, needed);
            }

            return needed.Contains(project.Building.Id);
        }
    }

    /// <param name="Owner">Number of the player to whom it belongs, or <see cref="Player.Nobody"/>.</param>
    /// <param name="Needed">How strong an army should be there, in basis points of strength.</param>
    private readonly record struct Target(GridPoint Position, int Owner, long Needed);
}
