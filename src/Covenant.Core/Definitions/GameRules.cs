using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <summary>Balance constants shared by every unit. Percentages are in basis points.</summary>
public sealed record GameRules
{
    public required int RollMinimum { get; init; }

    public required int RollMaximum { get; init; }

    /// <summary>How often blows and shots of somebody are critical whose unit file does not say it, see <see cref="UnitDef.CriticalChance"/>.</summary>
    public required int CriticalChance { get; init; }

    /// <summary>Damage of a critical hit.</summary>
    public required int CriticalDamage { get; init; }

    /// <summary>Damage against a role the attacker is strong against.</summary>
    public required int AdvantageDamage { get; init; }

    /// <summary>Health and attack gained per level above 1.</summary>
    public required int TroopGrowth { get; init; }

    public required int ChampionGrowth { get; init; }

    public required LevelRules Levels { get; init; }

    /// <summary>Share of their experience that ordinary squads keep, for factions of one, two and three races. Champions keep all of it.</summary>
    public required IReadOnlyList<int> ExperienceByRaces { get; init; }

    /// <summary>In a pack that says nothing about it, all together learn as much as the enemy has lost, however many they are.</summary>
    public SharingRules Sharing { get; init; } = new(Absent: 0, Usual: 1);

    /// <summary>Share of lost health regained per turn on the world map.</summary>
    public required int HealingPerTurn { get; init; }

    /// <summary>Nobody parries or dodges more often than this, in basis points.</summary>
    public required int MostAvoidance { get; init; }

    /// <summary>Levels that a hero who stays in a town, in an army that stands there, gives to the recruits of their guild.</summary>
    public required int HeroTraining { get; init; }

    /// <summary>What comes back of the price of a building that is called off later than in the turn in which it began, in basis points.</summary>
    public int Refund { get; init; } = FixedMath.Whole / 2;

    /// <summary>
    /// How often a mount outlives a rider whom somebody of about normal size has killed, in basis points. It can be seen, and changes
    /// nothing in a battle.
    /// </summary>
    public int MountsLive { get; init; } = FixedMath.Whole / 2;

    public required LordRules Lord { get; init; }

    public SkillRules Skills { get; init; } = new();

    public StudyRules Studies { get; init; } = new();

    public HealerRules Healers { get; init; } = new();

    public InjuryRules Injuries { get; init; } = new();

    /// <summary>Whom everyone starts with whose faith has no army of its own. The first champion is the lord.</summary>
    public required IReadOnlyList<SquadSpec> StartingArmy { get; init; }

    public required int StartingGold { get; init; }

    public required TradeRules Trade { get; init; }

    public required FoodRules Food { get; init; }

    public required SurchargeRules Surcharges { get; init; }

    public required ChargeRules Charge { get; init; }

    public required PoiseRules Poise { get; init; }

    public required PricingRules Pricing { get; init; }

    public required OpponentRules Opponent { get; init; }

    public required WildRules Wild { get; init; }

    public required SightRules Sight { get; init; }

    public required ResistanceRules Resistance { get; init; }

    public required FollowerRules Followers { get; init; }

    public required GarrisonRules Garrisons { get; init; }

    /// <summary>Who can be held captive in lairs, for every tier of danger where anybody can.</summary>
    public IReadOnlyList<CaptiveDef> Captives { get; init; } = [];

    public required TravellerRules Travellers { get; init; }

    public SpyRules Spies { get; init; } = new();

    public ScryRules Scrying { get; init; } = new();

    /// <summary>In a pack that says nothing about it, everybody fights as the unit files say.</summary>
    public EquipmentRules Equipment { get; init; } = new();

    /// <summary>In a pack that says nothing about it, nobody steals or sabotages, and no ability may be for that.</summary>
    public DeedRules? Deeds { get; init; }

    /// <summary>In a pack that says nothing about it, nobody sets out from the castles of marauders to raid.</summary>
    public RaidRules? Raids { get; init; }

    /// <summary>In a pack that says nothing about it, everybody can attack a castle like any other place.</summary>
    public SiegeRules? Sieges { get; init; }

    /// <summary>In a pack that says nothing about it, the lords of castles give nothing for what somebody does in their land.</summary>
    public RewardRules? Rewards { get; init; }

    /// <summary>How hard the computer players can be, the easiest first. On one of these levels the game is fair.</summary>
    public required IReadOnlyList<DifficultyDef> Difficulties { get; init; }
}

/// <summary>How much experience a level takes. There is always a next one, but it takes longer and longer.</summary>
/// <param name="First">Experience for level 2.</param>
/// <param name="Step">Every further level takes this much more than the one before it.</param>
public sealed record LevelRules(int First, int Step);

/// <summary>
/// How everybody who was on the field shares the experience of a battle, in equal shares. Fewer squads learn faster, but all of
/// them together learn more, the more of them there were.
/// </summary>
/// <param name="Absent">There are as many shares as if so many more squads had been there. Nobody gets those. With 0, all together always learn the same.</param>
/// <param name="Usual">So many squads together learn exactly as much as the enemy has lost.</param>
public sealed record SharingRules(int Absent, int Usual);

/// <summary>What it means to be a lord, in basis points. They also need nothing for themselves.</summary>
/// <param name="Experience">How much more they learn than other champions.</param>
/// <param name="Relief">The share that the squads in their army do without.</param>
public sealed record LordRules(int Experience, int Relief);

/// <summary>How much champions can learn.</summary>
/// <param name="Ranks">How often a champion can choose the same skill.</param>
/// <param name="OwnRanks">How many ranks there are of the skill that is their own. They know the first one from the day they join.</param>
public sealed record SkillRules(int Ranks = 2, int OwnRanks = 3);

/// <summary>What goods are worth. The first units trade one for one. Shares are in basis points of a gold piece.</summary>
/// <param name="SurplusStep">After each of these many units that are left over, the next ones bring less.</param>
/// <param name="Discount">How much less.</param>
/// <param name="ShortageStep">After each of these many units that are missing, the next ones cost more.</param>
/// <param name="Surcharge">How much more.</param>
/// <param name="FoodPrice">What food is worth, to buy and to sell, as a share of the other goods. Its steps are as much longer.</param>
/// <param name="RawPrice">What raw goods bring that nobody works up, as a share of what the goods made of them would bring.</param>
public sealed record TradeRules(int SurplusStep, int Discount, int ShortageStep, int Surcharge, int FoodPrice, int RawPrice);

/// <summary>How much followers eat, and what happens when there is neither food nor gold to buy it. Shares are in basis points.</summary>
/// <param name="Followers">So many of them eat one food per turn.</param>
/// <param name="Leave">The chance that a follower leaves in a turn without any food. With some of it, it is as much smaller.</param>
/// <param name="Starve">The same for dying.</param>
/// <param name="Weaken">The share of their full health that all soldiers who eat lose in a turn without any food. Hunger alone kills none of them.</param>
public sealed record FoodRules(int Followers, int Leave, int Starve, int Weaken);

/// <summary>What recruits of a captured town ask for on top of the usual, at once and every turn, in basis points.</summary>
public sealed record SurchargeRules(int Wary, int Distant)
{
    /// <summary>Null when nobody joins.</summary>
    public int? For(Attitude attitude) => attitude switch
    {
        Attitude.Loyal => 0,
        Attitude.Wary => Wary,
        Attitude.Distant => Distant,
        _ => null,
    };
}

/// <summary>What the momentum of riders does. Momentum is a share of a full charge, in basis points.</summary>
/// <param name="Speed">Extra speed at full momentum.</param>
/// <param name="Least">With less momentum than this a rider stops for a fight.</param>
/// <param name="Drain">Momentum lost to a victim as tough as the rider. A tougher one takes more.</param>
/// <param name="BraceMs">How long a spearman has to stand still to be ready.</param>
/// <param name="BraceDamage">Blow of a ready spear against a full charge, compared to a normal one.</param>
public sealed record ChargeRules(int Speed, int Least, int Drain, int BraceMs, int BraceDamage);

/// <summary>
/// What keeps figures on their feet, and what throws them off. Force and poise are both counted in kilograms times basis
/// points, so a hit that carries the whole mass of an ordinary human has the poise of one. Shares are in basis points.
/// </summary>
/// <param name="Mass">Share of poise that comes from mass.</param>
/// <param name="Health">Share that comes from full health.</param>
/// <param name="Defence">
/// Share that comes from defence. A figure without any gets exactly this, like an ordinary human. 100 points of defence give a
/// third more, and no amount twice as much.
/// </param>
/// <param name="UsualMass">Mass of an ordinary human, in kilograms. Health and defence give their shares of the poise of this mass.</param>
/// <param name="UsualHealth">Full health that gives exactly its share. Three times as much gives half as much again, and no amount twice as much.</param>
/// <param name="Blow">Share of the mass of the attacker that a blow carries, unless its unit says otherwise.</param>
/// <param name="Shot">The same for a shot.</param>
/// <param name="Charge">The same for a collision at full momentum. Less momentum carries less.</param>
/// <param name="Roll">How much three dice change the force at most, up or down.</param>
/// <param name="Limits">Force as a share of poise from which a hit staggers lightly, staggers heavily, throws back, knocks down and flings.</param>
/// <param name="ReelMs">How long a heavy stagger or a parry that can be seen interrupts a figure.</param>
/// <param name="ThrowMs">How long being thrown back interrupts it.</param>
/// <param name="DownMs">How long whoever falls lies on the ground.</param>
/// <param name="SteadyMs">Time after that in which it cannot fall again.</param>
/// <param name="Throw">
/// How far a hit at the limit of a flight throws a figure, in milli-tiles. Less force throws less far, and up to twice the force
/// twice as far.
/// </param>
/// <param name="Narrow">An avoided attack was narrowly avoided when the roll came within this much of failing.</param>
/// <param name="ComposureMs">After an interruption a figure resists ordinary ones for this long.</param>
/// <param name="Interruptions">After this many ordinary interruptions its next attack goes through to the end.</param>
public sealed record PoiseRules(
    int Mass, int Health, int Defence, int UsualMass, int UsualHealth, int Blow, int Shot, int Charge, int Roll, IReadOnlyList<int> Limits,
    int ReelMs, int ThrowMs, int DownMs, int SteadyMs, int Throw, int Narrow, int ComposureMs, int Interruptions);

/// <summary>The battle that the price formula has in mind.</summary>
/// <param name="Squads">Squads on each side.</param>
/// <param name="Seconds">How long a figure fights.</param>
/// <param name="ClosingSpeed">How fast the enemy of a shooter comes closer, in milli-tiles per second.</param>
/// <param name="Collisions">Collisions at full momentum that one rider has.</param>
/// <param name="Mana">Gold that a point of mana is worth to an army on top of the price of its caster, in basis points.</param>
/// <param name="Skills">
/// The share of what skills add to a squad on paper that counts for the strength of its army, in basis points. In trial battles an
/// army gets less out of them than a squad alone.
/// </param>
/// <param name="Swept">How many of those whom a wide swing can hit beside its victim are there to be hit, on average, in basis points.</param>
/// <param name="Crashes">How many enemies a large creature runs down while it fights, in basis points.</param>
/// <param name="Abilities">The share of what the abilities of champions are worth that counts for the strength of their army, in basis points.</param>
/// <param name="Burst">How many others stand within one tile of somebody who is hit by a shot that bursts, on average, in basis points.</param>
/// <param name="Burnt">How many enemies the breath of a creature meets on every square tile that it covers, on average, in basis points.</param>
public sealed record PricingRules(
    int Squads, int Seconds, int ClosingSpeed, int Collisions, int Mana = 0, int Skills = 0, int Swept = 0, int Crashes = 0, int Abilities = 0, int Burst = 0, int Burnt = 0);

/// <summary>How hard a computer player is to beat. On every level it follows the same rules and knows no more than it should.</summary>
/// <param name="Income">What its places pay, as a share of what they pay a human.</param>
/// <param name="RivalOdds">How strong it wants to be against others, instead of <see cref="OpponentRules.RivalOdds"/>. Null for the usual.</param>
/// <param name="Home">The share of the home defence that stands up at its places, in basis points, see <see cref="PlaceDef.Home"/>. Null for all of it.</param>
/// <param name="Usual">Whoever has never chosen a level plays on this one. If none says so, it is the fair one.</param>
public sealed record DifficultyDef(string Id, string Name, int Income, int? RivalOdds = null, int? Home = null, bool Usual = false)
{
    /// <summary>Computer players have what a human has.</summary>
    public bool IsFair => Income == FixedMath.Whole && RivalOdds is null && Home is null;
}

/// <summary>How a computer player weighs a fight on the world map.</summary>
/// <param name="SiteOdds">How strong it wants to be, as a share of the strength of creatures and of the guards of a place that nobody owns.</param>
/// <param name="RivalOdds">The same against the armies and hamlets of other players.</param>
/// <param name="PlannedTurns">It spends gold only when the rest lasts for this many turns.</param>
/// <param name="Payback">
/// A building that pays comes first when it has earned its price within this many turns from the one in which it begins, the turns
/// until it stands among them. Otherwise it is never built.
/// </param>
/// <param name="BuildingOdds">Chance that the next thing it draws is another building instead of a squad, in basis points.</param>
/// <param name="Patience">After this many turns it goes for its rivals first, even if its army could still grow. Each player draws a number from here to <paramref name="LatestPatience"/> for the whole campaign.</param>
/// <param name="DangerOdds">It stays out of the reach of enemies who are this strong, as a share of its own strength.</param>
/// <param name="FocusOdds">Chance that a player buys buildings for troops in only one branch, chosen at random, for the whole campaign.</param>
/// <param name="Guards">It sends followers from their work until each of its places has this many squads of guards.</param>
/// <param name="CreatureOdds">Chance that the next thing it draws has to do with the creatures of its people, if it can: a building on the way to them, or one of them.</param>
/// <param name="CreaturesAfter">How many buildings of its own branch have to stand before that, because a second branch too early makes it much weaker.</param>
/// <param name="OwnOdds">Chance that the next thing it draws has to do with the troops of its own branch that nobody has from the beginning, if it can: a building that brings the first of them, or one of them.</param>
/// <param name="FavouredLots">How often a branch is in the draw for which the customs of its culture are made. Every other one is in it once.</param>
/// <param name="LatestPatience">The longest patience that a player can have. Nobody has more than <paramref name="Patience"/> if this is less.</param>
/// <param name="Reserve">
/// Squads whom the leading army does not want any more gather at home until there are this many of them, and only take what nobody
/// defends. Then they are an army of their own. With one of them, everybody sets out alone.
/// </param>
/// <param name="SquadsFirst">
/// Until the leading army has this many squads, they come before buildings that do not pay soon. A building for new troops only
/// makes an army stronger once no more squads fit into it, because everybody costs what they are worth.
/// </param>
/// <param name="SkillMarch">What twice as long a march is worth when it chooses a skill, as a share of the worth of the army, in basis points.</param>
/// <param name="SkillHealing">The same for twice as much healing every turn.</param>
/// <param name="SkillSight">The same for seeing twice as far.</param>
/// <param name="SkillLoot">Gold that it expects to find in every turn until its patience ends.</param>
/// <param name="GearAfter">
/// Workshops and merchants equip the leading army once it has this many squads. With fewer of them, only if nobody is there to
/// join it, because another squad is worth more than better weapons for the same gold.
/// </param>
/// <param name="PlaceOdds">The same as <paramref name="SiteOdds"/> for villages and towns that nobody owns. They are worth more than what a fight costs.</param>
/// <param name="FullArmy">
/// So many squads are enough for one army of a computer player. No other army joins it once it would have more, and the leading
/// army has nothing left to wait for then. Whoever stands at a place that recruits somebody gets them all the same.
/// </param>
/// <param name="LatePayback">The same as <paramref name="Payback"/> once its leading army has <paramref name="SquadsFirst"/> squads, because then few more squads make it stronger.</param>
/// <param name="HealAt">An army stays with healers for a turn once it has lost this share of its worth to wounds, in basis points.</param>
/// <param name="TempleAfter">It builds a temple that brings champions back once one of this level has fallen. Before that only if it pays.</param>
/// <param name="HeroPremium">What it pays at most to bring back a champion, as a share of what squads of the same strength would cost, in basis points.</param>
/// <param name="WorkshopsAfter">Once the leading army has this many squads, it can want a workshop for them. Until then another squad is worth more.</param>
/// <param name="WorkshopTurns">So many turns it expects to have something of a workshop, and to pay the goods for it. A school has to be worth its price by the lessons for which they are enough.</param>
/// <param name="WorkshopWorth">
/// What better squads are worth to it for every gold that they are worth more, in basis points. They need no more followers and no
/// more goods than others, so they are worth more than new squads for the same gold.
/// </param>
/// <param name="EnchantingWorth">
/// How much it makes of what an Enchanter adds to a squad, as a share of what that is worth, in basis points. The reports find out with it
/// what becomes of a player who always wants an Enchanter.
/// </param>
/// <param name="SiegeOdds">The same as <paramref name="RivalOdds"/> for the towns, villages and temples of other players, if this is more.</param>
/// <param name="SiegeHaste">So much of <paramref name="SiegeOdds"/> it gives up in every turn after its patience has ended, until only <paramref name="RivalOdds"/> are left.</param>
/// <param name="ScoutAfter">Somebody looks for the towns of rivals once the leading army has this many squads, as long as the player knows none.</param>
/// <param name="Remembers">For so many turns it expects an army at a place of a rival where it has seen it.</param>
/// <param name="StudyWorth">
/// What a rank of a skill that a champion could study is worth to it, as a share of what it adds to the leading army in gold, in basis
/// points. It stays for the rest of the game and needs neither followers nor goods, so it is worth more than squads for the same gold.
/// </param>
/// <param name="StudyAbsence">What each turn costs that a champion spends at a school, as a share of their own strength, in basis points.</param>
/// <param name="SchoolsAfter">It builds a school, and has champions study there, once the leading army has this many squads. A champion who comes back to it from there is one of them.</param>
public sealed record OpponentRules(
    int SiteOdds, int RivalOdds, int PlannedTurns, int Payback, int BuildingOdds, int Patience, int DangerOdds, int FocusOdds, int Guards, int CreatureOdds = 0,
    int CreaturesAfter = 0, int OwnOdds = 0, int FavouredLots = 1, int LatestPatience = 0, int Reserve = 1, int SquadsFirst = 0,
    int SkillMarch = 2500, int SkillHealing = 400, int SkillSight = 500, int SkillLoot = 30, int GearAfter = 8, int FullArmy = 12, int LatePayback = 20,
    int HealAt = 3333, int TempleAfter = 3, int HeroPremium = FixedMath.Whole, int PlaceOdds = 16000,
    int WorkshopsAfter = 8, int WorkshopTurns = 15, int WorkshopWorth = 25_000, int SiegeOdds = 0, int SiegeHaste = 0, int ScoutAfter = 6, int Remembers = 10,
    int EnchantingWorth = FixedMath.Whole, int StudyWorth = 20_000, int SchoolsAfter = 10, int StudyAbsence = 150);

/// <summary>What the creatures of the world do by themselves. The land around a start is all that is closer to it than to any other.</summary>
/// <param name="RefillTurns">The longest time until creatures move into an empty lair. The shortest is one turn.</param>
/// <param name="BandOdds">Chance per turn that a band sets out from one of the guarded lairs around a start, in basis points.</param>
/// <param name="BandsPerStart">No more bands set out around a start while there are this many, nor anywhere while there are as many for every start.</param>
/// <param name="TurnsPerTier">A lair sends out bands only after this many turns for each tier of danger it has.</param>
/// <param name="TurnsPerLevel">
/// After each of these, everybody who holds a place that belongs to nobody gains a level, one more squad joins those in every
/// lair that has room for it, and new creatures come as strong as that.
/// </param>
/// <param name="Levels">What levels new creatures have at first, by how far their lair is from the closest start. The closest come first.</param>
/// <param name="FightOdds">How strong a band wants to be, as a share of the strength of its prey.</param>
/// <param name="Range">The longest way to a prey, in movement points.</param>
/// <param name="Roam">How far a band without prey wanders in a turn to each side, in movement points over open ground.</param>
/// <param name="ArtifactTier">Lairs of this tier of danger and above hold the artifacts.</param>
/// <param name="SquadsPerTier">Room for squads in a lair, for each tier of danger above the first. So nobody joins those closest to a start. A lair can have less, see <see cref="PlaceDef.Most"/>.</param>
public sealed record WildRules(
    int RefillTurns, int BandOdds, int BandsPerStart, int TurnsPerTier, int TurnsPerLevel, IReadOnlyList<LevelRange> Levels, int FightOdds, int Range, int Roam,
    int ArtifactTier, int SquadsPerTier)
{
    /// <summary>How many squads of creatures come together in a lair as time goes by: what its tier brings, but no more than it has room for. A map can put more of them there from the beginning.</summary>
    public int RoomIn(PlaceDef lair) => Math.Min(SquadsPerTier * (lair.Tier - 1), lair.Most ?? int.MaxValue);
}

/// <summary>How marauders raid the hamlets and villages of players from the castles that they hold, and what it means to pillage or raze a place, for players too.</summary>
/// <param name="From">The first turn on which anybody sets out.</param>
/// <param name="Odds">The chance that they do so, for every castle and turn. Nobody follows as long as others of the same castle are outside.</param>
/// <param name="Squads">How many squads ride together, at most.</param>
/// <param name="Range">The longest way to a goal, in movement points.</param>
/// <param name="TakenTurns">What they take from a place is what it brings its owner in so many turns, if the owner has that much. Goods are worth one gold each.</param>
/// <param name="PillagedTurns">For how many turns a pillaged place brings nothing but its food.</param>
/// <param name="RazedTurns">The same for one that has been razed.</param>
/// <param name="RazeOdds">The chance that they raze a place where there is less than half as much to take as usual, because it has been pillaged already or its owner is poor.</param>
public sealed record RaidRules(int From, int Odds, int Squads, int Range, int TakenTurns, int PillagedTurns, int RazedTurns, int RazeOdds);

/// <summary>What siege equipment takes. Nobody can attack a castle that somebody defends without it.</summary>
/// <param name="Price">Gold that an army beside the castle pays for it.</param>
/// <param name="Turns">How long it takes to build.</param>
public sealed record SiegeRules(int Price, int Turns);

/// <summary>What the lord of a castle gives to whoever has beaten the creatures of a lair in their land.</summary>
/// <param name="Least">Gold, at least.</param>
/// <param name="Most">Gold, at most.</param>
/// <param name="SetOdds">The chance that it is weapons and armour for a whole squad instead, as good as those that such a lair can hold.</param>
public sealed record RewardRules(int Least, int Most, int SetOdds);

/// <param name="Distance">Where it begins, in movement points over open ground.</param>
public sealed record LevelRange(int Distance, int Lowest, int Highest);

/// <summary>How far everyone sees on the world map, in movement points over open ground.</summary>
/// <param name="Army">What an army sees. Places have their own sight.</param>
/// <param name="Homeland">The land around their start that every player knows when the game begins.</param>
/// <param name="PerSquad">How much farther away an army is seen for every squad in it, but never from beyond the sight of whoever looks.</param>
/// <param name="Smallest">From where an army would be seen that has no squads.</param>
public sealed record SightRules(int Army, int Homeland, int Smallest, int PerSquad);

/// <summary>How much of what is harmful about a spell somebody is spared, in basis points.</summary>
/// <param name="PerElement">Each element of a faith gives its people this much against itself, and takes as much away against its opposite.</param>
/// <param name="Most">No sum is higher.</param>
public sealed record ResistanceRules(int PerElement, int Most);

/// <summary>Where new followers come from, and how they travel.</summary>
/// <param name="Fame">Fame that brings one new follower every turn. Whatever is left over counts in the next turn.</param>
/// <param name="VillageKeeps">Followers whom a village keeps. All others set out for the closest town of its owner.</param>
/// <param name="March">How far followers travel in a turn, in movement points.</param>
/// <param name="FleeLeast">The share of its followers that flees from a conquered place, at least, in basis points. Chance decides how many.</param>
/// <param name="FleeMost">The same, at most.</param>
public sealed record FollowerRules(int Fame, int VillageKeeps, int March, int FleeLeast, int FleeMost);

/// <summary>What holds for those who defend places: the followers who guard them, and armies that stay there.</summary>
/// <param name="Needs">The share of what the same squad would need in an army that a squad of guards needs every turn, in basis points.</param>
/// <param name="ArmyNeeds">The share of what they would need elsewhere that the squads of an army need while it stays at a place of its owner.</param>
/// <param name="HomeTurns">Turns until one of those who defend their homes stands up again after some have fallen, and then until the next one does.</param>
/// <param name="HomeNewOwner">Turns until the first of them stands up for somebody who has just taken the place, unless they have defended them before.</param>
/// <param name="HomeLevelTurns">After each of these, everybody in the world who defends their home gains a level. 0 for never.</param>
public sealed record GarrisonRules(int Needs, int ArmyNeeds, int HomeTurns = 2, int HomeNewOwner = 5, int HomeLevelTurns = 0);

/// <summary>
/// Mercenaries and merchants, who walk across the map from the places of one player to those of the next. Whoever sees their
/// tile sees them, but only the owner of the place where they stay, or an army that stands with them on the road, knows what
/// they offer and can deal with them.
/// </summary>
/// <param name="Bands">Bands of mercenaries who travel at the same time, for every player who begins the game.</param>
/// <param name="Merchants">
/// The same for merchants. Each of them sets out with an artifact, but all of them together with at most half of those that
/// merchants sell.
/// </param>
/// <param name="First">The turn in which the first of them arrive. A new band in place of one that has been hired takes as long.</param>
/// <param name="Stay">How many turns they stay where nobody lives. It is more the more people live there, see <see cref="Campaigns.CampaignView.StayAt"/>.</param>
/// <param name="RoamLeast">The shortest time on the way between two stays, in turns. Chance decides each time.</param>
/// <param name="RoamMost">The longest.</param>
/// <param name="March">
/// How far they could walk in a turn, in movement points, like an army. A way that is too long for the time that chance gave
/// them takes as long as it takes at this pace.
/// </param>
/// <param name="Squads">Squads in a band of mercenaries when it sets out.</param>
/// <param name="TradeTurns">For how many turns better trade with a merchant lasts.</param>
/// <param name="TradePrice">What it costs.</param>
/// <param name="Trade">What goods are worth meanwhile.</param>
/// <param name="Sets">Sets of weapons and armour for a whole squad with which a merchant sets out.</param>
/// <param name="SetPrice">The gold that such a set costs for every step above plain things.</param>
/// <param name="SetTurns">After so many turns, and again after as many, the sets are one step better. At first they are +1.</param>
/// <param name="BlessingPrice">The gold that every step costs on top by which a set is enchanted.</param>
/// <param name="StayMost">They never stay longer than this, however many people live there. Only a tavern keeps them longer.</param>
public sealed record TravellerRules(
    int Bands, int Merchants, int First, int Stay, int RoamLeast, int RoamMost, int March, int Squads, int TradeTurns, int TradePrice, TradeRules Trade,
    int Sets = 0, int SetPrice = 25, int SetTurns = 12, int BlessingPrice = 10, int StayMost = 12);

/// <summary>How far the spies of a town see, and how well. See <see cref="SpyDef"/> for what they look for.</summary>
/// <param name="Reach">How far from their own town they are, in movement points. Nothing else makes it more or less.</param>
/// <param name="Turns">They warn of whoever could reach the town within so many turns.</param>
/// <param name="Guess">They tell how strong somebody is to the nearest multiple of this.</param>
public sealed record SpyRules(int Reach = 1400, int Turns = 2, int Guess = 100);

/// <summary>How far away a spot can be at which a player looks through magic, and how much they see there. See <see cref="BuildingDef.Scries"/> for how often.</summary>
/// <param name="Reach">How far from the town the spot can be, in movement points.</param>
/// <param name="Sight">How far they see from there, in movement points, as if they had a place there.</param>
public sealed record ScryRules(int Reach = 2000, int Sight = 700);
