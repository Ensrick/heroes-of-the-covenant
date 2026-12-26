using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// A campaign as it is, or as somebody knows it, with everything that follows from it by the rules. Nothing here changes
/// it: only <see cref="Campaign"/> carries out commands.
/// </summary>
public partial class CampaignView(GameContent content, WorldMap map, CampaignState state)
{
    /// <summary>From here everyone is seen, even those who hide best: from two tiles away in any direction.</summary>
    public const int SmallestVisibility = 2 * Torus.DiagonalStep;

    public GameContent Content { get; } = content;

    public WorldMap Map { get; } = map;

    public CampaignState State { get; } = state;

    public Army? FindArmy(int id) => State.Armies.Find(army => army.Id == id);

    /// <summary>A squad on the march. Those who guard a place are not among them.</summary>
    public Squad? FindSquad(int id) => State.Armies.SelectMany(army => army.Squads).FirstOrDefault(squad => squad.Id == id);

    public Army? ArmyAt(GridPoint point) => State.Armies.Find(army => army.Position == point);

    public Site? SiteAt(GridPoint point) => State.Sites.Find(site => site.Position == point);

    /// <summary>False during the turn of the creatures that roam the world, which comes last in each round.</summary>
    public bool IsHumanTurn => IsHuman(State.ActivePlayer);

    /// <summary>Whether a human has to defend themselves in the battle that is waiting.</summary>
    public bool IsHumanAttacked => State.Pending is { } battle && IsHuman(OwnerAt(battle.Target));

    /// <summary>Player who would defend a tile, or <see cref="Player.Nobody"/>.</summary>
    public int OwnerAt(GridPoint point) => ArmyAt(point)?.Owner ?? SiteAt(point)?.Owner ?? Player.Nobody;

    /// <summary>The army on a tile, side by side with the guards of the site there and those who defend their homes. Empty when nobody would defend it.</summary>
    public List<Squad> DefendersAt(GridPoint point) => [.. ArmyAt(point)?.Squads ?? [], .. SiteAt(point)?.Defenders() ?? []];

    /// <summary>Gold that the places of a player pay every turn, with what the followers who work there make.</summary>
    public int IncomeOf(int player) => RealmOf(player).Income;

    /// <summary>Gold that a place pays every turn, unless the difficulty changes it for its owner. What a settlement makes out of raw goods counts for the hamlet.</summary>
    public int IncomeOf(Site site) => MadeBy(site).Income + WorkAt(site).Sum(industry => industry.Workers * industry.Income) + WorkedUp(site, MarketOf(site)).Income;

    /// <summary>Goods that the places of a player make every turn, with what the followers who work there make.</summary>
    public Goods YieldsOf(int player) => RealmOf(player).Yields;

    /// <summary>Goods that a place makes every turn, unless the difficulty changes it for its owner. What a settlement makes out of raw goods counts for the hamlet.</summary>
    public Goods YieldsOf(Site site) => MadeBy(site).Yields + Goods.Sum(WorkAt(site).Select(industry => industry.Yields.Each(amount => industry.Workers * amount)))
        + WorkedUp(site, MarketOf(site)).Yields;

    /// <summary>
    /// Goods that the armies, guards, followers and buildings of a player need every turn. Guards need less, and so do armies
    /// that stay at a place of their own. Levels change nothing.
    /// </summary>
    public Goods NeedsOf(int player) => NeedsOf(player, default, null);

    /// <summary>
    /// Goods that a squad needs every turn, before its lord or a place of its own saves anything. Whoever comes from a town of
    /// another faith can ask its ruler for more, and a lord asks for nothing.
    /// </summary>
    public Goods NeedsOf(int player, Squad squad)
    {
        Goods needs = squad.Id == State.Players[player].Lord ? default : Content.Units[squad.Unit].Needs;
        return squad.Faith is { } faith ? WithSurcharge(needs, Content.AttitudeOf(faith, State.Players[player].Faction.Faith)) : needs;
    }

    /// <summary>Gold that a player has more or less after every turn, when everything left over or missing has been traded.</summary>
    public int NetIncomeOf(int player) => RealmOf(player).Net;

    /// <summary>The same for the owner of a place when one more squad has been recruited there. Whoever joins no longer works.</summary>
    public int NetIncomeOf(Site place, UnitDef recruit)
    {
        (int player, int leaving) = (place.Owner, FollowersFor(place, recruit));
        return RealmOf(player, TradeRulesOf(player), NeedsOf(player, NeedsAt(place, recruit), place, leaving: leaving), place, leaving: leaving).Net;
    }

    /// <summary>The same for the owner of a place when one of its guards, or mercenaries who stay there, have joined the army there.</summary>
    public int NetIncomeOf(Site place, Squad guard)
    {
        int player = place.Owner;
        return RealmOf(player, TradeRulesOf(player), NeedsOf(player, NeedsOf(player, guard), place, guard)).Net;
    }

    /// <summary>
    /// The same for the owner of a town when one more building stands there, and so does everything that is under way. It pays
    /// only as far as there are followers to work in it.
    /// </summary>
    public int NetIncomeOf(Site town, BuildingDef building) => RealmWith(town, building).Net;

    /// <summary>What goods are worth to a player right now: more while they trade with a merchant.</summary>
    public TradeRules TradeRulesOf(int player) => State.Players[player].TradeDeal > 0 ? Content.Rules.Travellers.Trade : Content.Rules.Trade;

    /// <summary>What <see cref="NetIncomeOf(int)"/> of a player would be while they trade with a merchant.</summary>
    public int NetIncomeWithDeal(int player) => RealmOf(player, Content.Rules.Travellers.Trade, NeedsOf(player)).Net;

    /// <summary>
    /// The same when one more squad has joined, and all armies of the player are away from their places, where nobody needs
    /// less. This is what everyone needs once they march.
    /// </summary>
    public int NetIncomeOnTheMarch(int player, Squad joining) => NetIncomeOnTheMarch(player, NeedsOf(player, joining), null, leaving: 0);

    /// <summary>The same for the owner of a place when one more squad has been recruited there.</summary>
    public int NetIncomeOnTheMarch(Site place, UnitDef recruit) => NetIncomeOnTheMarch(place.Owner, NeedsAt(place, recruit), place, FollowersFor(place, recruit));

    /// <summary>The same when one of the guards of a place, or mercenaries who stay there, have joined an army of its owner.</summary>
    public int NetIncomeOnTheMarch(Site place, Squad guard)
    {
        int player = place.Owner;
        return RealmOf(player, TradeRulesOf(player), NeedsOf(player, default, null, guard, areAway: true) + NeedsOf(player, guard)).Net;
    }

    private int NetIncomeOnTheMarch(int player, Goods joining, Site? place, int leaving) =>
        RealmOf(player, TradeRulesOf(player), NeedsOf(player, default, null, areAway: true, leaving: leaving) + joining, place, leaving: leaving).Net;

    /// <summary>What <see cref="NeedsOf(int)"/> of a player would be with all of their armies at places of their own, or with all of them away.</summary>
    public Goods NeedsWithArmies(int player, bool areAway) => NeedsOf(player, default, null, areAway: areAway);

    /// <summary>What <see cref="NetIncomeOf(int)"/> of a player would be with all of their armies at places of their own, or with all of them away.</summary>
    public int NetIncomeWithArmies(int player, bool areAway) => RealmOf(player, TradeRulesOf(player), NeedsWithArmies(player, areAway)).Net;

    /// <summary>
    /// How much of its food a player could not even buy if the next turn began now. Food comes first: only when all gold is gone
    /// does anyone go hungry.
    /// </summary>
    public Hunger HungerOf(int player) => HungerOf(RealmOf(player), State.Players[player].Gold);

    /// <summary>All squads of a player who need food: in armies, and on guard.</summary>
    public IEnumerable<Squad> EatersOf(int player) =>
        State.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads)
            .Concat(State.Sites.Where(site => site.Owner == player).SelectMany(site => site.Guards))
            .Where(squad => NeedsOf(player, squad).Food > 0);

    /// <param name="gold">What the player has before their places pay.</param>
    private static Hunger HungerOf(Realm realm, int gold)
    {
        TradeRules rules = realm.Rules;
        Goods balance = realm.Yields - realm.Needs;
        gold += realm.Income + Trade.GoldFor(rules, (balance with { Food = 0 }).Each(amount => Math.Max(0, amount)));
        int missing = Math.Max(0, -balance.Food);
        int bought = missing;
        while (bought > 0 && gold + Trade.GoldForFood(rules, -bought) < 0)
        {
            bought--;
        }

        return new Hunger(realm.Needs.Food, missing - bought);
    }

    /// <summary>All followers of a player who live somewhere or are on their way. Those who guard a place or fight are squads, and not among them.</summary>
    public int FollowersOf(int player) =>
        State.Sites.Where(site => site.Owner == player).Sum(site => site.Followers)
            + State.Journeys.Where(journey => journey.Owner == player).Sum(journey => journey.Followers);

    /// <summary>Mercenaries and merchants who stay at a place, in the order in which they travel.</summary>
    public IReadOnlyList<Traveller> TravellersAt(Site site) => [.. State.Travellers.Where(traveller => traveller.Site == site.Id)];

    /// <summary>Mercenaries and merchants on a tile, on their way or where they stay, in the order in which they travel.</summary>
    public IReadOnlyList<Traveller> TravellersOn(GridPoint point) => [.. State.Travellers.Where(traveller => traveller.Position == point)];

    /// <summary>The squads of mercenaries whom the owner of a place can hire there.</summary>
    public IReadOnlyList<Squad> MercenariesAt(Site site) =>
        [.. TravellersAt(site).Where(traveller => traveller.Kind == TravellerKind.Mercenaries).SelectMany(traveller => traveller.Squads)];

    /// <summary>The merchants who stay at a place.</summary>
    public IReadOnlyList<Traveller> MerchantsAt(Site site) => [.. TravellersAt(site).Where(traveller => traveller.Kind == TravellerKind.Merchant)];

    /// <summary>Whose troops someone recruits at a place. Towns keep their own people, and everywhere else those of the owner come.</summary>
    public FactionDef PeopleOf(Site site) => site.People ?? State.Players[site.Owner].Faction;

    /// <summary>What the people of a place make of a player as their ruler.</summary>
    public Attitude AttitudeAt(Site site, int player) =>
        site.People is { } people ? Content.AttitudeOf(people.Faith, State.Players[player].Faction.Faith) : Attitude.Loyal;

    /// <summary>
    /// Everyone whom the owner of a place can recruit there one day. Only the creatures among their people come to a temple, no
    /// soldiers and no heroes. See <see cref="GameContent.RecruitsOf"/> for the order.
    /// </summary>
    public IReadOnlyList<UnitDef> RecruitsAt(Site site)
    {
        IReadOnlyList<UnitDef> people = AttitudeAt(site, site.Owner) == Attitude.Hostile ? [] : Content.RecruitsOf(PeopleOf(site));
        return PlaceOf(site).Kind == PlaceKind.Temple ? [.. people.Where(unit => unit.Role == UnitRole.Creature && Content.Rules.Trials.TempleCalls != 0)] : people;
    }

    /// <summary>Those among them for whom the right building stands already. Heroes come with any building of their guild.</summary>
    public IReadOnlyList<UnitDef> RecruitableTroops(Site site)
    {
        IReadOnlyCollection<string> standing = BuildingsForRecruitsAt(site);
        return [.. RecruitsAt(site).Where(unit => unit.Building is { } building ? standing.Contains(building)
            : unit.District is not { } district || standing.Any(id => Content.Buildings[id].District == district))
            .Where(unit => unit.Mana == 0 || Content.Rules.Trials.MageBuilding == 0 || standing.Contains(Content.Rules.Trials.MageBuilding == 1 ? "base:library" : "base:larger-library"))];
    }

    /// <summary>Those among them for whom the place has a follower right now, or who need none.</summary>
    public IReadOnlyList<UnitDef> TroopsReadyAt(Site site) => [.. RecruitableTroops(site).Where(unit => CanJoin(site, unit))];

    /// <summary>Trial: the follower that a recruit takes at a place, and how many of them a realm can have.</summary>
    public int FollowersFor(Site site, UnitDef unit) => !unit.TakesFollower ? 0
        : unit.Role != UnitRole.Creature ? 1
        : PlaceOf(site).Kind == PlaceKind.Temple ? Content.Rules.Trials.TempleFollowers : Content.Rules.Trials.CreatureFollowers;

    public bool CanJoin(Site site, UnitDef unit)
    {
        TrialRules trials = Content.Rules.Trials;
        if (site.Followers < FollowersFor(site, unit))
        {
            return false;
        }

        if (unit.Role == UnitRole.Creature && trials.CallsPerTurn != 0)
        {
            int most = trials.CallsPerTurn > 0 ? trials.CallsPerTurn : BuildingsOf(site.Owner).Count(building => Content.Units.Values.Any(other => other.Role == UnitRole.Creature && other.Building == building));
            return State.Players[site.Owner].Called < most;
        }

        return unit.Mana == 0 || trials.MostMages == 0
            || State.Armies.Where(army => army.Owner == site.Owner).Sum(army => army.Squads.Count(squad => Content.Units[squad.Unit].Mana > 0)) < trials.MostMages;
    }

    /// <summary>Whether a place has a follower who could join as this unit. Creatures that come by magic need none.</summary>
    public static bool HasFollowerFor(Site site, UnitDef unit) => !unit.TakesFollower || site.Followers > 0;

    /// <summary>
    /// What the places of a player add up to, and each kind of their buildings once, however many of them have it. It brings new
    /// followers to their villages.
    /// </summary>
    public int FameOf(int player) =>
        State.Sites.Where(site => site.Owner == player).Sum(site => PlaceOf(site).Fame) + BuildingsOf(player).Sum(building => Content.Buildings[building].Fame);

    /// <summary>
    /// Followers of its owner who are on their way to live at a place. Only their own side knows of them. Those who come to stand
    /// guard are not among them, see <see cref="GuardsComingTo"/>.
    /// </summary>
    public int ArrivingAt(Site site) =>
        State.Journeys.Where(journey => journey.To == site.Id && journey.Owner == site.Owner && journey.Guard is null).Sum(journey => journey.Followers);

    /// <summary>The units of the followers of its owner who are on their way to stand guard at a place. Only their own side knows of them.</summary>
    public IReadOnlyList<string> GuardsComingTo(Site site) =>
        [.. State.Journeys.Where(journey => journey.To == site.Id && journey.Owner == site.Owner).Select(journey => journey.Guard).OfType<string>()];

    /// <summary>
    /// The followers of a player who are on their way, together when they set out from the same place to the same place and
    /// arrive in the same turn. Those who arrive first come first. Only their own side knows of them, and those whom a player
    /// has sent away belong to nobody on the way.
    /// </summary>
    public IReadOnlyList<FollowerWay> WaysOf(int player) =>
        [.. State.Journeys.Where(journey => journey.Owner == player)
            .GroupBy(journey => (journey.From, journey.To, journey.Arrives))
            .Select(way => new FollowerWay(
                way.Key.From,
                way.Key.To,
                way.Key.Arrives,
                way.Where(journey => journey.Guard is null).Sum(journey => journey.Followers),
                [.. way.Select(journey => journey.Guard).OfType<string>()]))
            .OrderBy(way => way.Arrives)];

    /// <summary>How many turns followers take on a way that costs this much: as long as the way is, and at least one.</summary>
    public int JourneyTurns(int cost)
    {
        int march = Content.Rules.Followers.March;
        return Math.Max(1, (cost + march - 1) / march);
    }

    /// <summary>
    /// Whom followers of one place can stand guard at another place of their side as: those whom the guilds of that place train,
    /// or else those of the place that they come from. See <see cref="GuardsFrom"/>.
    /// </summary>
    public IReadOnlyList<UnitDef> GuardsOffered(Site from, Site to) => GuardsFrom(to) is { Count: > 0 } own ? own : GuardsFrom(from);

    /// <summary>
    /// The faith of a follower who stands guard like that: of the people whose guilds have trained them, those of the place itself
    /// or of the one that they come from. Null if these people have none of their own.
    /// </summary>
    public string? FaithOfGuard(Site from, Site to, UnitDef unit) => (GuardsFrom(to).Contains(unit) ? to : from).People?.Faith;

    /// <summary>How many squads of guards a place has room for. Room alone brings nobody.</summary>
    public int RoomAt(Site site) => PlaceOf(site).Room + BuildingsAt(site).Sum(building => building.Room);

    /// <summary>The room for guards at a place that is neither taken nor promised to those who are on their way.</summary>
    public int FreeRoomAt(Site site) => Math.Max(0, RoomAt(site) - site.Guards.Count - GuardsComingTo(site).Count);

    /// <summary>
    /// Whom the guilds of a place train as guards: the conventional troops that its owner could recruit there now, in the version
    /// of the leading race of its people. Heroes and creatures are not among them. Only towns have guilds of their own, so all
    /// other places raise no guards by themselves, and neither does a town whose people join nobody.
    /// </summary>
    public IReadOnlyList<UnitDef> GuardsFrom(Site site)
    {
        if (!PlaceOf(site).HasGuilds)
        {
            return [];
        }

        string race = PeopleOf(site).LeadingRace;
        return [.. RecruitableTroops(site).Where(unit => unit.Race == race && unit.Building is not null && unit.Role != UnitRole.Creature)];
    }

    /// <summary>
    /// The unit as whom the next follower guards a place: one who fights hand to hand and one who shoots in turn, counting those
    /// who stand there and those on the way, and the best of each that the guilds offer. Prices are measured in battles, so the
    /// best is the dearest. Whoever comes first among the recruits wins a tie.
    /// </summary>
    public UnitDef ChooseGuard(IReadOnlyList<UnitDef> offered, Site place)
    {
        string[] guards = [.. place.Guards.Select(squad => squad.Unit), .. GuardsComingTo(place)];
        int shooters = guards.Count(unit => Content.Units[unit].Ranged is not null);
        bool wantsShooter = shooters < guards.Length - shooters;
        UnitDef[] wanted = [.. offered.Where(unit => (unit.Ranged is not null) == wantsShooter)];
        return (wanted.Length > 0 ? wanted : offered).MaxBy(unit => unit.Price)!;
    }

    /// <summary>
    /// Level of a squad that is recruited at a place. Whatever trains a district trains everyone who comes from there, and so
    /// does a hero of its guild who stays there, in an army of the owner.
    /// </summary>
    public int LevelOfRecruits(Site site, UnitDef unit)
    {
        if (unit.Building is not { } own)
        {
            return 1;
        }

        string district = Content.Buildings[own].District;
        int training = BuildingsForRecruitsAt(site).Select(id => Content.Buildings[id]).Where(building => building.District == district).Sum(building => building.Training);
        bool isTaught = State.Armies.Exists(army => army.Owner == site.Owner && army.Position == site.Position
            && army.Squads.Exists(squad => Content.Units[squad.Unit].District == district));
        return 1 + training + (isTaught && Content.Rules.Trials.HeroTeaches != 0 ? Content.Rules.HeroTraining : 0);
    }

    /// <summary>Gold that the owner of a place pays there for a squad.</summary>
    public int PriceAt(Site site, UnitDef unit) => WithSurcharge(GoldFor(unit) + StepFor(site.Owner, unit), AttitudeAt(site, site.Owner));

    /// <summary>Trial: see <see cref="TrialRules.HeroStep"/>.</summary>
    private int StepFor(int owner, UnitDef unit) => unit.Role != UnitRole.Champion || Content.Rules.Trials.HeroStep == 0 || owner < 0 ? 0
        : FixedMath.ApplyBasisPoints(GoldFor(unit), Content.Rules.Trials.HeroStep) * State.Armies.Where(army => army.Owner == owner)
            .Sum(army => army.Squads.Count(squad => Content.Units[squad.Unit].Role == UnitRole.Champion && squad.Id != State.Players[owner].Lord));

    /// <summary>Trial: what somebody costs who joins, whatever they are worth.</summary>
    public int GoldFor(UnitDef unit)
    {
        TrialRules trials = Content.Rules.Trials;
        return unit.Role == UnitRole.Creature ? unit.Price * trials.CreatureGold / 10000
            : unit.Id == "base:mage" && trials.MageGold > 0 ? trials.MageGold
            : unit.Id == "base:warrior" && trials.WarriorGold > 0 ? trials.WarriorGold
            : unit.Id == "base:rogue" && trials.RogueGold > 0 ? trials.RogueGold
            : unit.Role == UnitRole.Champion && trials.StrengthGold > 0 ? FixedMath.ApplyBasisPoints(StrengthOf([Squad.Fresh(Content, 0, unit.Id, 1)]), trials.StrengthGold)
            : unit.Price;
    }

    /// <summary>
    /// Gold that a player pays when a squad of their guards joins an army: what a recruit of the same troops costs, and for those
    /// of another faith what recruits of their people ask for, just as for what they need.
    /// </summary>
    public int PriceOf(int player, Squad guard)
    {
        int price = Content.Units[guard.Unit].Price;
        return guard.Faith is { } faith ? WithSurcharge(price, Content.AttitudeOf(faith, State.Players[player].Faction.Faith)) : price;
    }

    /// <summary>Goods that a squad needs every turn when the owner of a place recruits it there.</summary>
    public Goods NeedsAt(Site site, UnitDef unit) => WithSurcharge(unit.Needs, AttitudeAt(site, site.Owner));

    /// <summary>The spells that the casters of a player know.</summary>
    public IReadOnlyList<SpellDef> SpellsOf(int player)
    {
        IReadOnlyCollection<string> standing = BuildingsOf(player);
        return [.. Content.SpellsOf(State.Players[player].Faction.Faith).Where(spell => spell.Building is not { } building || standing.Contains(building))];
    }

    /// <summary>Mana of a rested squad. Buildings, artifacts and skills give more to those who have any, whatever their faith.</summary>
    public int FullMana(int player, Squad squad)
    {
        int lent = player == Player.Nobody ? 0 : BuildingsOf(player).Sum(building => Content.Buildings[building].Mana);
        if (Content.Rules.Trials.LentShared != 0 && Content.Units[squad.Unit].Mana > 0)
        {
            lent /= Math.Max(1, State.Armies.Where(army => army.Owner == player).Sum(army => army.Squads.Count(other => Content.Units[other.Unit].Mana > 0)));
        }

        int mana = Combat.ManaOf(Content.Rules, Content.Units[squad.Unit], squad.Level, lent);
        return mana == 0 ? 0 : mana + BenefitsOf([squad]).Sum(benefit => benefit.Mana);
    }

    /// <summary>What the champions among these squads carry.</summary>
    public IReadOnlyList<ArtifactDef> ArtifactsOf(IReadOnlyCollection<Squad> squads) =>
        [.. State.Artifacts.Where(artifact => artifact.Bearer is { } bearer && squads.Any(squad => squad.Id == bearer)).Select(artifact => Content.Artifacts[artifact.Id])];

    /// <summary>Squads that can still be recruited at a site this turn.</summary>
    public int RecruitsLeftAt(Site site) => site.IsResting ? 0 : Math.Max(0, PlaceOf(site).Recruits - site.Recruited);

    /// <summary>Everything that stands at a site, the oldest first.</summary>
    public IEnumerable<BuildingDef> BuildingsAt(Site site) => site.Buildings.Select(building => Content.Buildings[building]);

    /// <summary>What a settlement can become when enough followers live there. Null when it stays what it is.</summary>
    public GrowthDef? GrowthOf(Site site) => PlaceOf(site).Grows;

    /// <summary>Everyone for whom the buildings of a town are there: its own people, or those of its owner elsewhere if nobody here joins.</summary>
    public IReadOnlyList<UnitDef> TroopsOf(Site town) => RecruitsAt(town) is { Count: > 0 } people ? people : Content.RecruitsOf(State.Players[town.Owner].Faction);

    public PlaceDef PlaceOf(Site site) => Content.Places[site.Place];

    /// <summary>Artifacts are only found in dangerous lairs.</summary>
    public bool CanHoldArtifact(Site site) => PlaceOf(site) is { Kind: PlaceKind.Lair } place && place.Tier >= Content.Rules.Wild.ArtifactTier;

    /// <summary>The army that a player's lord leads. Null when the player has none.</summary>
    public Army? ArmyOfLord(int player) =>
        State.Armies.Find(army => army.Owner == player && army.Squads.Exists(squad => squad.Id == State.Players[player].Lord));

    /// <summary>All champions in the armies of a player. Each of them could be the lord.</summary>
    public IReadOnlyList<Squad> ChampionsOf(int player) =>
        [.. State.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads).Where(squad => Content.Units[squad.Unit].Role == UnitRole.Champion)];

    /// <summary>
    /// Whether a player still has an army, or a town whose people would join them. Without any of it they are out of the
    /// game. It does not matter if they can pay for anyone right now.
    /// </summary>
    public bool CanGoOn(int player) => State.Armies.Exists(army => army.Owner == player)
        || State.Sites.Exists(site => site.Owner == player && PlaceOf(site).Kind == PlaceKind.Town && AttitudeAt(site, player) != Attitude.Hostile);

    /// <summary>
    /// Whether an army stays at a place of its owner, where its squads need less. Only where it stands counts, not since when,
    /// as for healing. Nobody lives in a lair, so it is no place to defend.
    /// </summary>
    public bool IsAtHome(Army army) => SiteAt(army.Position) is { } site && IsHomeOf(site, army.Owner);

    /// <summary>How far squads can march together in a turn. The slowest sets the pace.</summary>
    public int FullMovement(IReadOnlyCollection<Squad> squads) =>
        squads.Min(squad => Content.Units[squad.Unit].March) + BenefitsOf(squads).Sum(benefit => benefit.March);

    /// <summary>How far squads can still march together in this turn.</summary>
    public static int MovementLeft(IEnumerable<Squad> squads) => squads.Min(squad => squad.Movement);

    /// <summary>What moving would do, for showing the path before committing to it.</summary>
    /// <param name="squads">Those who march. Null when everyone does.</param>
    /// <param name="costs">The <see cref="TravelCosts"/> of the army, if they are known already.</param>
    public TravelPlan? PlanTravel(Army army, GridPoint to, IReadOnlyCollection<Squad>? squads = null, TravelField? costs = null)
    {
        squads ??= army.Squads;
        GridPoint destination = Map.Grid.Wrap(to);
        HashSet<GridPoint> hostile = HostileTo(army.Owner);
        bool endsInBattle = hostile.Contains(destination);
        if ((costs ?? new TravelField(Map, army.Position, hostile)).PathTo(destination) is not { } path)
        {
            return null;
        }

        int steps = StepsThisTurn(squads, path);
        if (endsInBattle && steps == path.Steps.Count && IsTaken(steps)
            && Pathfinder.Find(Map, army.Position, destination, hostile.Concat(State.Armies.Select(other => other.Position))) is { } detour
            && StepsThisTurn(squads, detour) == detour.Steps.Count)
        {
            return new TravelPlan(detour, detour.Steps.Count, endsInBattle);
        }

        while (steps > 0 && IsTaken(steps))
        {
            steps--;
        }

        return new TravelPlan(path, steps, endsInBattle);

        // Nobody can stop where a friendly army stands, not even to attack the next tile. Only at the end they join it.
        bool IsTaken(int count)
        {
            int last = endsInBattle && count == path.Steps.Count ? count - 2 : count - 1;
            return last >= 0 && last < path.Steps.Count - 1 && ArmyAt(path.Steps[last].Point) is not null;
        }
    }

    /// <summary>
    /// How many steps of a way are done at the end of each turn, this one first. Nobody knows today who will stand in the way
    /// later, so it may take longer.
    /// </summary>
    /// <param name="squads">Those who march.</param>
    public IReadOnlyList<int> StagesOf(TravelPlan plan, IReadOnlyCollection<Squad> squads)
    {
        List<int> stages = [plan.ReachableSteps];
        while (stages[^1] < plan.Path.Steps.Count)
        {
            stages.Add(stages[^1] + StepsWith(FullMovement(squads), isRested: true, plan.Path.Steps.Skip(stages[^1])));
        }

        return stages;
    }

    /// <summary>What it costs an army to get anywhere. Nobody can pass through others.</summary>
    /// <param name="limit">Tiles that cost more than this count as unreachable.</param>
    public TravelField TravelCosts(Army army, int limit = Pathfinder.Unreachable) => new(Map, army.Position, HostileTo(army.Owner), limit);

    /// <summary>Whether the losers of the battle that is waiting could get away. Beaten attackers stay where they were, and guards never leave their place.</summary>
    public bool CanFlee(int side) => State.Pending is { } pending
        && (side == Battle.Attacker || (ArmyAt(pending.Target) is { } army && RefugeOf(army, FindArmy(pending.AttackingArmy)!) is not null));

    /// <summary>The turn in which the land here was last seen, or 0 if it never was. The campaign itself has no secrets.</summary>
    public int SeenOn(GridPoint point) => SeenOn(Map.Grid.IndexOf(point));

    /// <param name="tile">Its number, see <see cref="Torus.IndexOf"/>.</param>
    internal virtual int SeenOn(int tile) => State.Turn;

    /// <summary>Where a player began, or null if that is not known. The campaign itself has no secrets.</summary>
    public virtual GridPoint? StartOf(int player) => player < State.Starts.Count ? State.Starts[player] : null;

    /// <summary>Armies of others that the player has seen since their last turn began, but no longer sees. The campaign itself has no secrets.</summary>
    public virtual IEnumerable<Army> OutOfSight => [];

    /// <summary>The army that stood here, at a place of its own, when the player last saw that place. Null while they see it, and for the campaign itself.</summary>
    public virtual Army? LastSeenAt(GridPoint point) => null;

    /// <summary>Whether the land here is known. It never changes, so seeing it once is enough.</summary>
    public bool IsExplored(GridPoint point) => SeenOn(point) > 0;

    /// <summary>Whether an army or a place of a player has a tile in sight right now.</summary>
    public bool Sees(int player, GridPoint point) => new Lookout(this, player).Sees(point);

    /// <summary>Whether a player can see an army where it stands.</summary>
    public bool Sees(int player, Army army) => Sees(player, army, army.Position);

    /// <summary>Whether a player could see an army if it stood on this tile.</summary>
    public bool Sees(int player, Army army, GridPoint at) => army.Owner == player || new Lookout(this, player).Sees(army, at);

    /// <summary>
    /// From how far away others can see an army at most. Stealthy squads do not count, and among themselves are only seen from close by.
    /// Whoever leads it quietly makes that less, but never less than for those.
    /// </summary>
    public int VisibilityOf(IReadOnlyCollection<Squad> squads) => squads.Count(squad => !Content.Units[squad.Unit].Stealthy) is > 0 and int noticed
        ? Math.Max(SmallestVisibility, FixedMath.ApplyBasisPoints(Content.Rules.Sight.Smallest + (noticed * Content.Rules.Sight.PerSquad), QuietestOf(squads)?.Quiet ?? FixedMath.Whole))
        : SmallestVisibility;

    /// <summary>Price of a healthy squad of this level.</summary>
    public int WorthOf(Squad squad) => Combat.WorthOf(Content.Rules, Content.Units[squad.Unit], squad.Level);

    /// <summary>What squads are worth with the wounds they have. What one side loses of it in a battle is experience for the other.</summary>
    public int WorthLeftOf(IEnumerable<Squad> squads) =>
        squads.Sum(squad => Combat.StrengthOf(Content.Rules, Content.Units[squad.Unit], squad.Level, squad.FigureHealth.Sum()));

    /// <summary>
    /// How strong squads are together, to compare the two sides of a battle: what they are worth with their wounds, and what better
    /// weapons and armour, the faith that they carry in them, the mana that they have left, and the artifacts, skills and abilities of
    /// their champions add to that. Prices are measured in battles, so this tells who should win.
    /// </summary>
    public int StrengthOf(IReadOnlyCollection<Squad> squads) => StrengthWith(squads, squad => squad.Mana);

    /// <summary>
    /// How strong an army is at the beginning of its next turn, when all of its mana is back. Of others a player may not know all
    /// buildings that give mana, but never less than what is there now.
    /// </summary>
    public int StrengthWhenRested(Army army) => StrengthWith(army.Squads, squad => Math.Max(squad.Mana, FullMana(army.Owner, squad)), army.Owner);

    /// <param name="owner">Whom all of them serve, or null if whoever asks does not say.</param>
    private int StrengthWith(IReadOnlyCollection<Squad> squads, Func<Squad, int> manaOf, int? owner = null)
    {
        IReadOnlyList<IBenefit> benefits = BenefitsOf(squads);
        bool? haveFaith = owner is null ? null : owner != Player.Nobody;
        return squads.Sum(squad =>
        {
            UnitDef unit = Content.Units[squad.Unit];
            int worth = WorthLeftOf([squad]);
            return worth + FixedMath.ApplyBasisPoints(worth, benefits.Count == 0 ? 0 : GainOf(squad, unit)) + StrengthOfKit(squad) + StrengthOfGift(unit, worth)
                + (unit.Mana > 0 ? Combat.MagicOf(Content.Rules, unit, squad.Level, manaOf(squad)) : 0) + StrengthOfAbilities(squad, unit);
        });

        int GainOf(Squad squad, UnitDef unit)
        {
            IReadOnlyList<IBenefit> own = BenefitsOf([squad]);
            int carried = Combat.GainFrom(unit, SquadChange.Sum(HelpFor(unit, benefits.Where(IsCarried), own.Where(IsCarried))));
            int all = Combat.GainFrom(unit, SquadChange.Sum(HelpFor(unit, benefits, own)));
            return carried + FixedMath.ApplyBasisPoints(all - carried, Content.Rules.Pricing.Skills);
        }

        static bool IsCarried(IBenefit benefit) => benefit is ArtifactDef;

        // What a squad gains by the elements that its race carries in it. Whoever serves nobody has no faith, and gains nothing. Only
        // few races have something to look it up for, and the first squad is enough, because all of one side serve the same.
        int StrengthOfGift(UnitDef unit, int worth) =>
            unit.Gift is { Worth: > 0 } gift && (haveFaith ??= !IsOfNobody(squads.First())) ? FixedMath.ApplyBasisPoints(worth, gift.Worth) : 0;
    }

    /// <summary>Whether a squad is among those who defend a place, or in a band, that serve nobody.</summary>
    private bool IsOfNobody(Squad squad) =>
        State.Sites.Exists(site => site.Owner == Player.Nobody && (site.Guards.Exists(guard => guard.Id == squad.Id) || site.Home.Exists(other => other.Id == squad.Id)))
            || State.Armies.Exists(army => army.Owner == Player.Nobody && army.Squads.Exists(other => other.Id == squad.Id));

    /// <summary>
    /// Share of its experience that a squad keeps. A lord gets more than everybody else, and other champions all of it. Only ordinary
    /// squads depend on how many races their people are of, and on the pace of their own.
    /// </summary>
    public int ExperienceShareOf(int owner, Squad squad) =>
        owner != Player.Nobody && squad.Id == State.Players[owner].Lord ? FixedMath.Whole + Content.Rules.Lord.Experience
            : Content.Units[squad.Unit].Role == UnitRole.Champion ? FixedMath.Whole
            : FixedMath.ApplyBasisPoints(ExperienceShareOf(owner), Content.Units[squad.Unit].Learning);

    /// <summary>
    /// Share of their experience that a player's ordinary squads keep. The more races a faction mixes, the slower they learn. A race can
    /// learn more slowly than that, see <see cref="UnitDef.Learning"/>.
    /// </summary>
    public int ExperienceShareOf(int owner) =>
        owner == Player.Nobody ? FixedMath.Whole : Content.Rules.ExperienceByRaces[State.Players[owner].Faction.RaceCount - 1];

    public bool IsHostile(int owner, GridPoint point) =>
        ArmyAt(point) is { } army ? army.Owner != owner : SiteAt(point) is { IsDefended: true } site && site.Owner != owner;

    /// <summary>A free tile that an army on this point can step onto, as far from the other point as possible.</summary>
    internal GridPoint? FreeTileBeside(GridPoint point, GridPoint awayFrom)
    {
        GridPoint? best = null;
        int bestDistance = 0;
        foreach (GridPoint direction in Torus.Directions)
        {
            GridPoint candidate = Map.Grid.Offset(point, direction);
            int distance = Map.Grid.Distance(candidate, awayFrom);
            if (distance > bestDistance && Map.CanStep(point, direction) && ArmyAt(candidate) is null && SiteAt(candidate) is null)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>Where a beaten army flees to. Leaving a battle at once costs nothing, so nobody gets away twice between two turns of their own.</summary>
    private protected GridPoint? RefugeOf(Army army, Army winner) => army.HasFled ? null : FreeTileBeside(army.Position, winner.Position);

    /// <summary>Every tile for which <see cref="IsHostile"/> holds. Much faster than asking for one tile after the other.</summary>
    private protected HashSet<GridPoint> HostileTo(int owner)
    {
        HashSet<GridPoint> held = [.. State.Armies.Select(army => army.Position)];
        HashSet<GridPoint> hostile = [.. State.Sites.Where(site => site.IsDefended && site.Owner != owner && !held.Contains(site.Position)).Select(site => site.Position)];
        hostile.UnionWith(State.Armies.Where(army => army.Owner != owner).Select(army => army.Position));
        return hostile;
    }

    private int StepsThisTurn(IReadOnlyCollection<Squad> squads, TravelPath path) =>
        StepsWith(MovementLeft(squads), squads.All(squad => squad.Movement >= Content.Units[squad.Unit].March), path.Steps);

    private static int StepsWith(int movement, bool isRested, IEnumerable<PathStep> way)
    {
        int steps = 0;
        foreach (PathStep step in way)
        {
            // A rested army can always take one step, however rough the ground, so it can never be stuck.
            if (step.Cost > movement && !(steps == 0 && isRested))
            {
                break;
            }

            movement -= step.Cost;
            steps++;
        }

        return steps;
    }

    /// <param name="recruit">What someone needs who would come on top.</param>
    /// <param name="place">Where they would come, if anyone would. They join the army there, or form a new one.</param>
    /// <param name="enlisted">A guard who would leave their place to be that someone.</param>
    /// <param name="areAway">Whether to count every army as away from home, or none. Null when each counts as it stands.</param>
    /// <param name="leaving">Followers who would become that someone.</param>
    private Goods NeedsOf(int player, Goods recruit, Site? place, Squad? enlisted = null, bool? areAway = null, int leaving = 0)
    {
        Army? led = ArmyOfLord(player);
        Army? host = place is null ? null : ArmyAt(place.Position);
        Goods atHome = default;
        Goods away = default;
        foreach (Army army in State.Armies.Where(army => army.Owner == player))
        {
            Goods needs = Goods.Sum(army.Squads.Select(squad => NeedsOf(player, squad))) + (army == host ? recruit : default);
            needs = army == led ? needs.Each(amount => amount - FixedMath.ApplyBasisPoints(amount, Content.Rules.Lord.Relief)) : needs;
            (atHome, away) = areAway ?? !IsAtHome(army) ? (atHome, away + needs) : (atHome + needs, away);
        }

        if (place is not null && host is null)
        {
            (atHome, away) = IsHomeOf(place, player) ? (atHome + recruit, away) : (atHome, away + recruit);
        }

        Site[] places = [.. State.Sites.Where(site => site.Owner == player)];
        Goods guards = Goods.Sum(places.SelectMany(site => site.Guards).Where(squad => squad != enlisted).Select(squad => NeedsOf(player, squad)));
        return away + atHome.Each(NeededAtHome)
            + guards.Each(amount => FixedMath.ApplyBasisPoints(amount, Content.Rules.Garrisons.Needs))
            + Goods.Sum(places.SelectMany(BuildingsAt).Select(building => building.Needs))
            + new Goods(Food: EatenBy(FollowersOf(player) - leaving));
    }

    /// <summary>Food that followers need every turn, rounded up.</summary>
    private int EatenBy(int followers) => (followers + Content.Rules.Food.Followers - 1) / Content.Rules.Food.Followers;

    /// <summary>What armies that stay at places of their own need of an amount. What they save is rounded down, against the player.</summary>
    private int NeededAtHome(int amount) => amount - (int)((long)amount * (FixedMath.Whole - Content.Rules.Garrisons.ArmyNeeds) / FixedMath.Whole);

    /// <summary>Whether a place belongs to a player and is worth defending, see <see cref="IsAtHome"/>.</summary>
    private bool IsHomeOf(Site site, int player) => site.Owner == player && PlaceOf(site).Kind != PlaceKind.Lair;

    private int WithSurcharge(int amount, Attitude attitude) => amount + FixedMath.ApplyBasisPoints(amount, Content.Rules.Surcharges.For(attitude) ?? 0);

    private Goods WithSurcharge(Goods goods, Attitude attitude) => goods.Each(amount => WithSurcharge(amount, attitude));

    /// <summary>Ids of everything that stands in any town of a player. What helps the whole realm does so once, however many towns have it.</summary>
    private HashSet<string> BuildingsOf(int player) => [.. State.Sites.Where(site => site.Owner == player).SelectMany(site => site.Buildings)];

    /// <summary>Ids of everything that counts for the recruits of a place. A town has to do with its own buildings, and all other places with those of the realm.</summary>
    private IReadOnlyCollection<string> BuildingsForRecruitsAt(Site site) => PlaceOf(site).HasGuilds ? site.Buildings : BuildingsOf(site.Owner);

    private protected bool IsHuman(int player) => player != Player.Nobody && State.Players[player].IsHuman;

    /// <summary>What a player has in sight right now. Whoever asks about many things should ask the same lookout, because it takes a while to find all who look around.</summary>
    private protected sealed class Lookout(CampaignView campaign, int player)
    {
        /// <summary>Everyone who looks around for the player, and how far they see.</summary>
        public IReadOnlyList<(GridPoint Position, int Sight)> Watchers { get; } =
        [
            .. campaign.State.Armies.Where(army => army.Owner == player)
                .Select(army => (army.Position, campaign.Content.Rules.Sight.Army + campaign.BenefitsOf(army.Squads).Sum(benefit => benefit.Sight))),
            .. campaign.State.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).Sight > 0).Select(site => (site.Position, campaign.PlaceOf(site).Sight)),
        ];

        public bool Sees(GridPoint point) => Sees(point, int.MaxValue);

        /// <summary>Whether they see an army of others where it stands.</summary>
        public bool Sees(Army army) => Sees(army, army.Position);

        /// <summary>Whether they would see it if it stood on this tile.</summary>
        public bool Sees(Army army, GridPoint at) => Sees(at, campaign.VisibilityOf(army.Squads));

        private bool Sees(GridPoint point, int visibility)
        {
            foreach ((GridPoint position, int sight) in Watchers)
            {
                if (campaign.Map.Grid.Distance(position, point) <= Math.Min(sight, visibility))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

/// <summary>Followers of one side who have set out from the same place to the same place, and arrive in the same turn.</summary>
/// <param name="From">See <see cref="Journey.From"/>.</param>
/// <param name="To">The site that they travel to.</param>
/// <param name="Arrives">See <see cref="Journey.Arrives"/>.</param>
/// <param name="Followers">How many of them come to live there.</param>
/// <param name="Guards">The units as which the others come to stand guard there, one squad each.</param>
public sealed record FollowerWay(string From, string To, int Arrives, int Followers, IReadOnlyList<string> Guards);
