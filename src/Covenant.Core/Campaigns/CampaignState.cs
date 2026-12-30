using System.Buffers.Binary;
using System.Text.Json.Serialization;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// Everything that changes during a campaign, and nothing else. This is what a save file contains.
/// Only <see cref="Campaign"/> may change it.
/// </summary>
public sealed class CampaignState
{
    /// <summary>
    /// How often the content of the game has changed in a way that running games follow. New games begin with it, and
    /// <see cref="Campaign.CatchUp"/> does for all others what they have missed.
    /// </summary>
    public const int NewestEdition = 4;

    public required ulong Seed { get; init; }

    /// <summary>What this game knows of <see cref="NewestEdition"/>. Saves that say nothing about it are from before the first one, so it has no usual value here.</summary>
    public int Edition { get; set; }

    public required List<Player> Players { get; init; }

    /// <summary>Where the players began, in the same order. The land around them is less dangerous. Nobody knows it of others, so it is empty in their views.</summary>
    public List<GridPoint> Starts { get; init; } = [];

    public required List<Army> Armies { get; init; }

    public required List<Site> Sites { get; init; }

    public List<Artifact> Artifacts { get; init; } = [];

    /// <summary>Followers on their way, the oldest first. Nobody knows of those of others.</summary>
    public List<Journey> Journeys { get; init; } = [];

    /// <summary>
    /// Mercenaries and merchants, always in the same order. Players see those whose tile they see, and only know more of those
    /// who stay at their own places.
    /// </summary>
    public List<Traveller> Travellers { get; init; } = [];

    /// <summary>Everything that the maker of the map has planned. Players only know what has happened to them.</summary>
    public List<MapEvent> Events { get; init; } = [];

    public int Turn { get; set; } = 1;

    public int ActivePlayer { get; set; }

    public int NextId { get; set; } = 1;

    /// <summary>Battles fought so far. Each battle's randomness depends only on the seed and this number.</summary>
    public int BattleCount { get; set; }

    /// <summary>Set while an attack waits to be fought. Nothing else can happen until then.</summary>
    public PendingBattle? Pending { get; set; }

    /// <summary>
    /// Set when the game is over: the last player standing, the first one who reached the goal of the map, or
    /// <see cref="Player.Nobody"/> when the last rivals fell together.
    /// </summary>
    public int? Winner { get; set; }

    public int TakeId() => NextId++;

    /// <summary>
    /// Places as somebody remembers them: a player, or a traveller who is going to tell of them. Whoever changes all places when a saved
    /// game is opened changes these as well.
    /// </summary>
    public IEnumerable<Site> RememberedSites() =>
        Players.SelectMany(player => player.Knowledge.Sites).Concat(Travellers.SelectMany(traveller => traveller.SeenPlaces)).Select(seen => seen.Site);

    /// <summary>The same for armies.</summary>
    public IEnumerable<Army> RememberedArmies() =>
        Players.SelectMany(player => player.Knowledge.Armies).Concat(Travellers.SelectMany(traveller => traveller.SeenArmies).Select(seen => seen.Army));

    public ulong Hash()
    {
        StateHash hash = new();
        hash.Add(unchecked((long)Seed));
        hash.Add(Edition);
        hash.Add(Turn);
        hash.Add(ActivePlayer);
        hash.Add(NextId);
        hash.Add(BattleCount);
        hash.Add(Winner ?? -2);
        hash.Add(Pending?.AttackingArmy ?? -1);
        hash.Add(Pending is { } pending ? (pending.Target.X * 100_000L) + pending.Target.Y : -1);
        foreach (GridPoint start in Starts)
        {
            hash.Add(start.X);
            hash.Add(start.Y);
        }

        foreach (Player player in Players)
        {
            AddFaction(hash, player.Faction);
            hash.Add(player.IsHuman ? 1 : 0);
            hash.Add(player.Income);
            hash.Add(player.RivalOdds ?? -1);
            hash.Add(player.Home ?? -1);
            hash.Add(player.Gold);
            hash.Add(player.Lord ?? 0);
            hash.Add(player.HasLostLord ? 1 : 0);
            hash.Add(player.IsDefeated ? 1 : 0);
            hash.Add(player.FameLeftOver);
            hash.Add(player.DirectsFollowers ? 1 : 0);
            hash.Add(player.TradeDeal);

            // Only with a goal, so that whoever has none has the same state as before there were any.
            if (player.Goal is { } goal)
            {
                hash.Add(goal.Site);
                hash.Add(goal.Building);
            }

            hash.Add(player.WatchUntil);

            // Only castles ask for it, so a world without any has the same state as before there were some.
            if (Sites.Exists(site => site.Castle is not null))
            {
                player.Cleared.ForEach(hash.Add);
            }

            foreach (Debt debt in player.Debts)
            {
                hash.Add(debt.Lair);
                hash.Add(debt.Turn);
            }

            foreach (NewSet set in player.NewSets)
            {
                hash.Add(set.Squad);
                AddKit(hash, set.Set);
            }

            foreach (FallenHero fallen in player.Fallen)
            {
                hash.Add(fallen.Turn);
                AddSquads(hash, [fallen.Hero]);
            }

            foreach (JournalEntry entry in player.Journal)
            {
                hash.Add(entry.Turn);
                hash.Add(entry.Event);
            }

            player.Chronicle.AddTo(hash);
            hash.Add(Convert.ToHexString(player.Knowledge.Seen));
            foreach (SeenSite seen in player.Knowledge.Sites)
            {
                hash.Add(seen.Turn);
                AddSite(hash, seen.Site);
            }

            player.Knowledge.Armies.ForEach(army => AddArmy(hash, army));
        }

        Armies.ForEach(army => AddArmy(hash, army));
        Sites.ForEach(site => AddSite(hash, site));
        foreach (Artifact artifact in Artifacts)
        {
            hash.Add(artifact.Id);
            hash.Add(artifact.Bearer ?? -1);
            hash.Add(artifact.Site ?? string.Empty);
        }

        Journeys.ForEach(journey => AddJourney(hash, journey));
        foreach (Traveller traveller in Travellers)
        {
            hash.Add((int)traveller.Kind);
            hash.Add(traveller.Host);
            hash.Add(traveller.Position.X);
            hash.Add(traveller.Position.Y);
            hash.Add(traveller.Site ?? string.Empty);
            hash.Add(traveller.Goal ?? string.Empty);
            hash.Add(traveller.Until);
            hash.Add(traveller.Artifact ?? string.Empty);
            AddSquads(hash, traveller.Squads);
            hash.Add(traveller.Sets.Count);
            traveller.Sets.ForEach(set => AddKit(hash, set));

            // Only on the way to a tavern, so that a world without any has the same state as before there were some.
            foreach (SeenSite seen in traveller.SeenPlaces)
            {
                hash.Add(seen.Turn);
                AddSite(hash, seen.Site);
            }

            foreach (SeenArmy seen in traveller.SeenArmies)
            {
                hash.Add(seen.Turn);
                AddArmy(hash, seen.Army);
            }
        }

        Events.ForEach(planned => hash.Add(planned.Id));

        return hash.Value;
    }

    /// <summary>
    /// The same for everything that decides what the places of a player make: all about each of them, who is on the way there, and what is
    /// different for that player. What their armies need is not in it.
    /// </summary>
    internal ulong HashOfPlaces(int number)
    {
        StateHash hash = new();
        Player player = Players[number];
        AddFaction(hash, player.Faction);
        hash.Add(player.Income);
        hash.Add(player.DirectsFollowers ? 1 : 0);
        hash.Add(player.TradeDeal > 0 ? 1 : 0);
        Sites.Where(site => site.Owner == number).ToList().ForEach(site => AddSite(hash, site));
        Journeys.Where(journey => journey.Owner == number).ToList().ForEach(journey => AddJourney(hash, journey));
        return hash.Value;
    }

    private static void AddJourney(StateHash hash, Journey journey)
    {
        hash.Add(journey.Owner);
        hash.Add(journey.Followers);
        hash.Add(journey.From);
        hash.Add(journey.To);
        hash.Add(journey.Arrives);
        hash.Add(journey.Guard ?? string.Empty);
        hash.Add(journey.Settles ? 1 : 0);
    }

    private static void AddFaction(StateHash hash, FactionDef faction)
    {
        hash.Add(faction.Faith);
        hash.Add(faction.Culture);
        hash.Add((int)faction.Grip);
        foreach (string race in faction.Races)
        {
            hash.Add(race);
        }
    }

    private static void AddKit(StateHash hash, Kit? kit)
    {
        hash.Add(kit?.Craft ?? 0);
        hash.Add((int?)kit?.Weapon ?? -1);
        hash.Add((int?)kit?.Grip ?? -1);
        hash.Add(kit?.Blessing ?? 0);

        // Only for kits that are not equally well made everywhere, so that all others have the same state as before there were kinds.
        if (kit is { Armour: not null } or { Bow: not null } or { Arrows: not null })
        {
            hash.Add(kit.StepsOf(GearKind.Armour));
            hash.Add(kit.StepsOf(GearKind.Bow));
            hash.Add(kit.StepsOf(GearKind.Arrows));
        }

        // The same for enchantment, for which one number was enough until there was an Enchanter.
        if (kit is { EnchantedArmour: not null } or { EnchantedBow: not null } or { EnchantedArrows: not null })
        {
            hash.Add(kit.EnchantmentOf(GearKind.Armour));
            hash.Add(kit.EnchantmentOf(GearKind.Bow));
            hash.Add(kit.EnchantmentOf(GearKind.Arrows));
        }
    }

    private static void AddArmy(StateHash hash, Army army)
    {
        hash.Add(army.Id);
        hash.Add(army.Owner);
        hash.Add(army.Position.X);
        hash.Add(army.Position.Y);
        hash.Add(army.HasFled ? 1 : 0);
        AddSquads(hash, army.Squads);
        if (army.Castle is not null)
        {
            hash.Add(army.Castle);
            hash.Add(army.Booty);
            hash.Add(army.IsGoingHome ? 1 : 0);
        }
    }

    private static void AddSite(StateHash hash, Site site)
    {
        hash.Add(site.Id);
        hash.Add(site.Place);
        if (site.People is { } people)
        {
            AddFaction(hash, people);
        }

        hash.Add(site.Owner);
        hash.Add(site.Loot);
        hash.Add(site.Recruited);
        hash.Add(site.Followers);
        hash.Add(site.Settled);
        hash.Add(site.KeepsEveryone ? 1 : 0);
        foreach (WorkOrder order in site.Work)
        {
            hash.Add(order.District);
            hash.Add(order.Workers);
        }

        hash.Add(site.EmptyUntil ?? -1);
        hash.Add(site.WatchUntil);
        hash.Add(site.IsRobbed ? 1 : 0);
        hash.Add(site.Rests);
        hash.Add(site.IsResting ? 1 : 0);
        site.Buildings.ForEach(hash.Add);
        hash.Add(site.UnderWay.Count);
        foreach (Construction work in site.UnderWay)
        {
            hash.Add(work.Building ?? string.Empty);
            hash.Add(work.Begun);
            hash.Add(work.Stands);
            hash.Add(work.Paid);
        }

        AddSquads(hash, site.Guards);
        AddSquads(hash, site.Home);
        hash.Add(site.HomeBack ?? -1);
        hash.Add(site.HomeFor ?? -2);

        // Only castles and their land, so that all others have the same state as before there were any.
        if (site.RidersBack is not null)
        {
            AddSquads(hash, site.Riders);
            hash.Add(site.RidersBack.Value);
        }

        if (site.Castle is not null)
        {
            hash.Add(site.TakenFrom ?? -1);
        }

        if (site.TakenOn is { } takenOn)
        {
            hash.Add(nameof(site.TakenOn));
            hash.Add(takenOn);
        }

        if (site.Ruins > 0)
        {
            hash.Add(nameof(site.Ruins));
            hash.Add(site.Ruins);
        }

        if (site.Siege is { } siege)
        {
            hash.Add(nameof(site.Siege));
            hash.Add(siege.Player);
            hash.Add(siege.Ready);
        }

        // Only where somebody has done so, so that all others have the same state as before anybody could.
        if (site.Vision is { } vision)
        {
            hash.Add(vision.Turn);
            hash.Add(vision.Spot.X);
            hash.Add(vision.Spot.Y);
        }
    }

    private static void AddSquads(StateHash hash, List<Squad> squads)
    {
        hash.Add(squads.Count);
        foreach (Squad squad in squads)
        {
            hash.Add(squad.Id);
            hash.Add(squad.Unit);
            hash.Add(squad.Faith ?? string.Empty);
            hash.Add(squad.Level);
            hash.Add(squad.Experience);
            hash.Add(squad.Movement);
            hash.Add(squad.StaysToday ? 1 : 0);
            if (squad.HealedToday)
            {
                hash.Add(nameof(squad.HealedToday));
            }

            hash.Add(squad.Mana);
            if (squad.HomeTown is not null || squad.Taught.Count > 0)
            {
                hash.Add(squad.HomeTown ?? string.Empty);
                hash.Add(squad.Taught.Count);
                squad.Taught.ForEach(hash.Add);
            }

            hash.Add(squad.Specialization ?? string.Empty);
            hash.Add(squad.Skills.Count);
            squad.Skills.ForEach(hash.Add);

            // Only for those who have been at a school, so that all others have the same state as before there were any.
            if (squad.Studied.Count > 0 || squad.Study is not null)
            {
                hash.Add(squad.Studied.Count);
                squad.Studied.ForEach(hash.Add);
                hash.Add(squad.Study?.Site ?? string.Empty);
                hash.Add(squad.Study?.Skill ?? string.Empty);
                hash.Add(squad.Study?.Until ?? 0);
                hash.Add(squad.Study?.Paid ?? 0);
            }

            AddKit(hash, squad.Kit);
            foreach (int health in squad.FigureHealth)
            {
                hash.Add(health);
            }
        }
    }
}

public sealed class Player
{
    /// <summary>Owner number of things that belong to nobody, and of the creatures that roam the world. They move last in each round.</summary>
    public const int Nobody = -1;

    /// <summary>Who they are. That never changes, but for the names of their races: only <see cref="Campaign.JoinRaces"/> sets it.</summary>
    public required FactionDef Faction { get; set; }

    public required bool IsHuman { get; init; }

    /// <summary>The champion who leads the faction, by the id of their squad. Null while there is none.</summary>
    public int? Lord { get; set; }

    /// <summary>Whether a lord of the faction has ever fallen.</summary>
    public bool HasLostLord { get; set; }

    public required Knowledge Knowledge { get; init; }

    /// <summary>
    /// Ids of the lairs where the player has beaten somebody, or stood while they were empty. It stays so when others move in, because the lord of
    /// a castle does not ask for the same thing twice, see <see cref="CampaignView.WishesOf"/>.
    /// </summary>
    public List<string> Cleared { get; init; } = [];

    /// <summary>For what the lords of castles still owe the player something, see <see cref="RewardRules"/>.</summary>
    public List<Debt> Debts { get; init; } = [];

    /// <summary>What the places of the player pay, in basis points. Only <see cref="DifficultyDef"/> changes it, and only for computer players.</summary>
    public required int Income { get; set; }

    /// <summary>How strong a computer player wants to be against others, if its <see cref="DifficultyDef"/> says so.</summary>
    public int? RivalOdds { get; set; }

    /// <summary>How many of those who defend their homes stand up for a computer player, in basis points, if its <see cref="DifficultyDef"/> says so.</summary>
    public int? Home { get; set; }

    /// <summary>Only <see cref="Campaign.Pay"/> and <see cref="Campaign.Earn"/> change it, and <see cref="Campaign.GiveGold"/> before a game begins.</summary>
    [JsonInclude]
    public int Gold { get; internal set; }

    public bool IsDefeated { get; set; }

    /// <summary>Fame that has not brought a follower yet. It counts again in the next turn, so that nothing is lost.</summary>
    public int FameLeftOver { get; set; }

    /// <summary>
    /// Whether the player has turned off that followers go to work and on guard by themselves, and sends all of them on their
    /// own. The computer never does. Nobody else knows.
    /// </summary>
    public bool DirectsFollowers { get; set; }

    /// <summary>The building for which the player gathers what it takes. Null without one, and always for the computer. Nobody else knows.</summary>
    public BuildingGoal? Goal { get; set; }

    /// <summary>For how many more turns the player trades at the better prices of a merchant. Nobody else knows.</summary>
    public int TradeDeal { get; set; }

    /// <summary>
    /// Until this turn begins everybody in the realm is on watch, because somebody has done a deed there, see
    /// <see cref="DeedRules.Watch"/>. Everybody knows.
    /// </summary>
    public int WatchUntil { get; set; }

    /// <summary>Weapons and armour that the player has found in this turn, and who puts them on when it ends. Nobody else knows.</summary>
    public List<NewSet> NewSets { get; init; } = [];

    /// <summary>The champions whom the player has lost in battle, the oldest first, whom a temple can bring back. Nobody else knows.</summary>
    public List<FallenHero> Fallen { get; init; } = [];

    /// <summary>What has happened to the player by the plan of the map, the oldest first.</summary>
    public List<JournalEntry> Journal { get; init; } = [];

    /// <summary>The story of the game as the player lived it. It stays empty for the computer.</summary>
    public Chronicle Chronicle { get; init; } = new();
}

/// <summary>A building that somebody wants to stand in one of their own places one day. It does not stand there yet.</summary>
public sealed record BuildingGoal(string Site, string Building);

/// <summary>Weapons and armour for a whole squad that nobody has put on yet.</summary>
/// <param name="Squad">Id of the squad that will.</param>
/// <param name="Set">As it was found. What it is in the hands of that squad says <see cref="GameContent.Fit"/>.</param>
public sealed record NewSet(int Squad, Kit Set);

/// <summary>A champion who has fallen.</summary>
/// <param name="Turn">When that was.</param>
/// <param name="Hero">Who they were in their last battle, with their level, skills and equipment. Nobody of them is alive.</param>
public sealed record FallenHero(int Turn, Squad Hero);

/// <param name="Event">Id of a <see cref="MapEvent"/>.</param>
public sealed record JournalEntry(int Turn, string Event);

/// <summary>What a player has learned about the world.</summary>
public sealed class Knowledge
{
    private readonly List<int> _discoveries = [];

    /// <summary>The turn in which the player last saw each tile, or 0: two bytes for every tile, by tile index.</summary>
    public required byte[] Seen { get; init; }

    /// <summary>The places of others, as the player last saw them.</summary>
    public List<SeenSite> Sites { get; init; } = [];

    /// <summary>
    /// Armies of others that the player has seen since their last turn began, where they last saw them, and those that stood at a place of
    /// their own when the player last saw it.
    /// </summary>
    public List<Army> Armies { get; init; } = [];

    /// <summary>
    /// All tiles that were new to the player since the game began or was loaded, the oldest first. Nothing ever leaves it, so
    /// whoever remembers how many there were can tell which ones came later. A save does not hold it.
    /// </summary>
    internal IReadOnlyList<int> Discoveries => _discoveries;

    /// <summary>That of someone who has not seen anything of a world with this many tiles.</summary>
    public static Knowledge None(int tiles) => new() { Seen = new byte[tiles * sizeof(ushort)] };

    /// <summary>The turn in which the player last saw a tile. 0 if they never did.</summary>
    public int SeenOn(int tile) => BinaryPrimitives.ReadUInt16LittleEndian(Seen.AsSpan(tile * sizeof(ushort)));

    public bool IsExplored(int tile) => SeenOn(tile) > 0;

    /// <returns>Whether the tile is new to the player.</returns>
    internal bool See(int turn, int tile)
    {
        bool isNew = !IsExplored(tile);
        BinaryPrimitives.WriteUInt16LittleEndian(Seen.AsSpan(tile * sizeof(ushort)), (ushort)Math.Min(turn, ushort.MaxValue));
        if (isNew)
        {
            _discoveries.Add(tile);
        }

        return isNew;
    }

    /// <returns>Whether someone stands guard there now, or no longer does. That can open a way, or close it.</returns>
    internal bool Remember(int turn, Site site)
    {
        SeenSite seen = new(turn, site.AsSeen());
        int known = Sites.FindIndex(other => other.Site.Id == site.Id);
        if (known < 0)
        {
            Sites.Add(seen);
            return true;
        }

        bool wasGuarded = Sites[known].Site.IsDefended;
        Sites[known] = seen;
        return wasGuarded != site.IsDefended;
    }

    /// <summary>
    /// The turn of the player begins. Whoever stood at a place of their own is most likely still there, until the player sees otherwise.
    /// Everybody else could be anywhere by now.
    /// </summary>
    internal void ForgetWhoPassed() =>
        Armies.RemoveAll(army => !Sites.Exists(seen => seen.Site.Position == army.Position && seen.Site.Owner == army.Owner && army.Owner != Player.Nobody));

    /// <param name="armies">All armies of others that the player sees right now.</param>
    /// <param name="wouldBeSeen">Whether the player would see an army right now if it were still where it was last. If so, it is gone.</param>
    internal void Remember(IReadOnlyCollection<Army> armies, Predicate<Army> wouldBeSeen)
    {
        Armies.RemoveAll(seen => wouldBeSeen(seen) || armies.Any(army => army.Id == seen.Id));
        Armies.AddRange(armies.Select(army => army.AsSeen()));
    }
}

/// <param name="Turn">When the player saw it like this.</param>
/// <param name="Site">See <see cref="Site.AsSeen"/>.</param>
public sealed record SeenSite(int Turn, Site Site);

/// <param name="Turn">When somebody saw it there.</param>
/// <param name="Army">See <see cref="Army.AsSeen"/>.</param>
public sealed record SeenArmy(int Turn, Army Army);

/// <summary>A champion studies the next rank of a skill, and stays in the town for it.</summary>
/// <param name="Site">Id of the town.</param>
/// <param name="Skill">Id of the <see cref="SkillDef"/>.</param>
/// <param name="Until">They know it when their side begins this turn.</param>
/// <param name="Paid">Gold that is lost if they leave before that.</param>
public sealed record Study(string Site, string Skill, int Until, int Paid);

public sealed class Squad
{
    /// <summary>The <see cref="Culture"/> of mercenaries and of whoever was held captive: they never lived in a town of anybody whom the game knows.</summary>
    public const string OfNoPeople = "";

    public required int Id { get; init; }

    /// <summary>Id of the <see cref="UnitDef"/>. Nobody ever becomes another one: only <see cref="Campaign.JoinRaces"/> sets it.</summary>
    public required string Unit { get; set; }

    /// <summary>The faith of the town that they come from. Null when it is that of their ruler.</summary>
    public string? Faith { get; init; }

    /// <summary>
    /// The culture of that town, in the same way, or <see cref="OfNoPeople"/>. It only decides what they are called, see
    /// <see cref="CampaignView.TitleOf(Squad, int, Site)"/>. No rule asks for it, so it is no part of <see cref="CampaignState.Hash"/>. In older
    /// saved games nobody has one, and everybody counts as people of their ruler.
    /// </summary>
    public string? Culture { get; init; }

    public int Level { get; set; } = 1;

    public int Experience { get; set; }

    /// <summary>What is left of this turn's march. Each squad has its own, so changing armies never gives any back.</summary>
    public int Movement { get; set; }

    /// <summary>
    /// Whether it stays at its place for the rest of the turn because workshops, a temple or healers have worked for it. The others there
    /// can still do so, although nothing is left of its march.
    /// </summary>
    public bool StaysToday { get; set; }

    /// <summary>Whether healers have already worked for it in this turn. They do so only once.</summary>
    public bool HealedToday { get; set; }

    /// <summary>What a caster has left for spells. It returns every turn.</summary>
    public int Mana { get; set; }

    /// <summary>
    /// For somebody who casts, the id of the town that they come from. It never changes, whoever holds it. Null as long as they have
    /// none, for everybody who casts nothing, and wherever others look at them.
    /// </summary>
    public string? HomeTown { get; set; }

    /// <summary>
    /// Ids of the buildings there that have taught somebody who casts, the oldest first. Nobody forgets any of it. Who asks what they
    /// know and what mana they have asks <see cref="CampaignView.SpellsOf"/> and <see cref="CampaignView.FullMana"/>.
    /// </summary>
    public List<string> Taught { get; init; } = [];

    /// <summary>
    /// The skill that is a champion's own: they know its first rank from the day they join, and can learn more of it than others.
    /// Null for everyone who is no champion of a player.
    /// </summary>
    public string? Specialization { get; set; }

    /// <summary>Ids of what a champion has learned, one for every choice, the oldest first. Who chose the same skill twice has two ranks of it.</summary>
    public List<string> Skills { get; init; } = [];

    /// <summary>
    /// Ids of what a champion has studied at schools, one for every rank, the oldest first. It adds to <see cref="Skills"/>, and whoever
    /// chooses at a new level has as many choices as without it. Who asks how well somebody knows something asks <see cref="CampaignView.RankOf"/>.
    /// </summary>
    public List<string> Studied { get; init; } = [];

    /// <summary>What a champion is studying now. Null for everybody else, and wherever others look at them.</summary>
    public Study? Study { get; set; }

    /// <summary>What it carries instead of the usual things of its faction. Null for those. Whoever sees the squad sees it, too.</summary>
    public Kit? Kit { get; set; }

    /// <summary>Health of each living figure.</summary>
    public required List<int> FigureHealth { get; init; }

    internal Squad Copy() => new()
    {
        Id = Id,
        Unit = Unit,
        Faith = Faith,
        Culture = Culture,
        Level = Level,
        Experience = Experience,
        Movement = Movement,
        StaysToday = StaysToday,
        HealedToday = HealedToday,
        Mana = Mana,
        HomeTown = HomeTown,
        Taught = [.. Taught],
        Specialization = Specialization,
        Skills = [.. Skills],
        Studied = [.. Studied],
        Study = Study,
        Kit = Kit,
        FigureHealth = [.. FigureHealth],
    };

    /// <summary>What anyone can see of it right now. Nobody sees where somebody has learned, or what, and neither what they are studying now.</summary>
    internal Squad AsSeen()
    {
        Squad seen = Copy();
        seen.HomeTown = null;
        seen.Taught.Clear();
        seen.Study = null;
        return seen;
    }

    /// <summary>Whether <see cref="AsSeen"/> would leave something out.</summary>
    internal bool HasSecrets => HomeTown is not null || Taught.Count > 0 || Study is not null;

    /// <summary>A rested squad at full strength.</summary>
    /// <param name="faith">See <see cref="Faith"/>.</param>
    /// <param name="culture">See <see cref="Culture"/>.</param>
    public static Squad Fresh(GameContent content, int id, string unitId, int level, string? faith = null, string? culture = null)
    {
        UnitDef unit = content.Units[unitId];
        int health = Combat.AtLevel(content.Rules, unit, unit.Health, level);
        return new Squad
        {
            Id = id,
            Unit = unitId,
            Faith = faith,
            Culture = culture,
            Level = level,
            Experience = Combat.ExperienceFor(content.Rules, level),
            Movement = unit.March,
            Mana = Combat.ManaOf(content.Rules, unit, level, lent: 0),
            FigureHealth = [.. Enumerable.Repeat(health, unit.Figures)],
        };
    }
}

public sealed class Army
{
    public required int Id { get; init; }

    public required int Owner { get; init; }

    public required GridPoint Position { get; set; }

    /// <summary>Whether it got away from a battle since its last turn.</summary>
    public bool HasFled { get; set; }

    public required List<Squad> Squads { get; init; }

    /// <summary>The id of the castle whose <see cref="Site.Riders"/> these are, or from which they have set out to raid. Null for everybody else.</summary>
    public string? Castle { get; init; }

    /// <summary>Gold that raiders carry home. Whoever beats them gets it.</summary>
    public int Booty { get; set; }

    /// <summary>Whether raiders have done what they came for, or found nothing.</summary>
    public bool IsGoingHome { get; set; }

    /// <summary>
    /// The id of the <see cref="ThemeDef"/> of a band: that of the lair that it comes from, whatever becomes of it. Null for the armies
    /// of players and where nobody knows it. Only <see cref="Themes"/> reads this, and it is no part of <see cref="CampaignState.Hash"/>.
    /// </summary>
    public string? Folk { get; init; }

    /// <summary>Whether a player, or nobody, commands and feeds it. Those who ride out of a castle fight for its owner, but take no orders and cost nothing.</summary>
    public bool Obeys(int player) => Owner == player && Castle is null;

    /// <summary>What it is like right now, for those who remember it later.</summary>
    internal Army AsSeen() => new() { Id = Id, Owner = Owner, Position = Position, HasFled = HasFled, Folk = Folk, Castle = Castle, Booty = Booty, IsGoingHome = IsGoingHome, Squads = [.. Squads.Select(squad => squad.AsSeen())] };
}

public sealed class Site
{
    public required string Id { get; init; }

    /// <summary>Which <see cref="PlaceDef"/> it is. It changes when a settlement grows.</summary>
    public required string Place { get; set; }

    /// <summary>It changes when a settlement grows that was only named after its <see cref="PlaceDef"/>.</summary>
    public required string Name { get; set; }

    public required GridPoint Position { get; init; }

    /// <summary>The faction that a town belonged to first. Its people stay who they are, whoever rules them. Null where everyone follows the owner.</summary>
    public FactionDef? People { get; set; }

    /// <summary>How they built it. That stays, too. No rule reads this.</summary>
    public HouseShape Houses { get; init; }

    /// <summary>
    /// Who they were, because a culture can build in other ways under another faith. Null in a save that does not say it, until the
    /// game has found it out. No rule reads this either, and it is no part of <see cref="CampaignState.Hash"/>.
    /// </summary>
    public Builders? BuiltBy { get; set; }

    public int Owner { get; set; } = Player.Nobody;

    /// <summary>Id of the castle whose land it lies in. Null where no castle is close, for castles themselves, and in games from before there were any.</summary>
    public string? Castle { get; set; }

    /// <summary>Gold found by whoever first takes the site.</summary>
    public int Loot { get; set; }

    /// <summary>Squads that its owner has recruited here this turn.</summary>
    public int Recruited { get; set; }

    /// <summary>
    /// People of the place whom its owner can count on. Those who neither work nor travel have nothing to do. Nobody else knows how
    /// many there are.
    /// </summary>
    public int Followers { get; set; }

    /// <summary>
    /// Those among the followers whom the owner has sent here to live. Nothing sends them on by itself, neither the end of the
    /// turn nor a village that keeps only a few. Nobody else knows of them.
    /// </summary>
    public int Settled { get; set; }

    /// <summary>Whether its owner lets this village grow, so that nobody leaves it for a town by themselves. Nobody else knows of it.</summary>
    public bool KeepsEveryone { get; set; }

    /// <summary>
    /// In which districts its owner has decided how many followers work, see <see cref="AssignWorkers"/>. In all others they go
    /// by themselves, see <see cref="CampaignView.WorkAt"/>. Nobody else knows of it.
    /// </summary>
    public List<WorkOrder> Work { get; init; } = [];

    /// <summary>Turn on which creatures move into this lair, unless an army is here. Null while some live here.</summary>
    public int? EmptyUntil { get; set; }

    /// <summary>Ids of every <see cref="BuildingDef"/> that stands here, the oldest first.</summary>
    public List<string> Buildings { get; init; } = [];

    /// <summary>What is being built here, in the order in which it began. Whoever takes the place gets it, and it goes on. Nobody else knows of it.</summary>
    public List<Construction> UnderWay { get; init; } = [];

    /// <summary>The same as <see cref="Player.WatchUntil"/>, for a lair.</summary>
    public int WatchUntil { get; set; }

    /// <summary>Whether somebody has stolen from this lair, which works only once until others live there.</summary>
    public bool IsRobbed { get; set; }

    /// <summary>How often the place still pays nothing but food, because somebody has damaged it.</summary>
    public int Rests { get; set; }

    /// <summary>The same after somebody has pillaged or razed it. That stays as it is when somebody else takes the place.</summary>
    public int Ruins { get; set; }

    /// <summary>Whether it pays nothing but food at the moment, whoever has done that.</summary>
    internal bool IsDamaged => Rests > 0 || Ruins > 0;

    /// <summary>Whether nobody joins and nothing is built here in this turn of its owner, because it is damaged. Others only see that it is.</summary>
    public bool IsResting { get; set; }

    public required List<Squad> Guards { get; init; }

    /// <summary>People of the place who defend it for nothing, see <see cref="PlaceDef.Home"/>. They are no followers and take no room.</summary>
    public List<Squad> Home { get; init; } = [];

    /// <summary>
    /// The turn on which the next squad of home defence stands up, if some are missing. 0 while everybody is there, and null in a save from
    /// before there was any home defence. Nobody else knows.
    /// </summary>
    public int? HomeBack { get; set; }

    /// <summary>The player whom the home defence has served last, or null. Nobody else knows.</summary>
    public int? HomeFor { get; set; }

    /// <summary>Those who ride out of a castle, see <see cref="PlaceDef.Riders"/>, while they are at home. They defend it as well then.</summary>
    public List<Squad> Riders { get; init; } = [];

    /// <summary>The same as <see cref="HomeBack"/> for <see cref="Riders"/>. Null for all places without any.</summary>
    public int? RidersBack { get; set; }

    /// <summary>The player who has lost it last, or null. Their castle sends its riders to win it back. Nobody else knows.</summary>
    public int? TakenFrom { get; set; }

    /// <summary>The turn in which its owner has conquered it, as long as they can still pillage or raze it. Null once that turn is over. Nobody else remembers it.</summary>
    public int? TakenOn { get; set; }

    /// <summary>Who besieges this castle right now, or null. Everybody can see that.</summary>
    public Siege? Siege { get; set; }

    /// <summary>Where its owner has last looked through magic, see <see cref="Campaigns.Scry"/>. Null if they never did. Nobody else knows of it.</summary>
    public Vision? Vision { get; set; }

    /// <summary>Whether anybody would defend it without an army.</summary>
    internal bool IsDefended => Guards.Count > 0 || Home.Count > 0 || Riders.Count > 0;

    /// <summary>Everybody who defends it without an army: the guards first, then those who live there, and then those who would ride out.</summary>
    public List<Squad> Defenders() => [.. Guards, .. Home, .. Riders];

    /// <summary>
    /// The id of the <see cref="ThemeDef"/> of those who hold it while it belongs to nobody. A lair that is empty remembers who has left. Null where
    /// nobody knows it, and for every other place of a player. Only <see cref="Themes"/> reads this, and it is no part of <see cref="CampaignState.Hash"/>.
    /// </summary>
    public string? Folk { get; set; }

    /// <summary>
    /// What anyone can see of it right now. Nobody knows how much loot there is, what the owner does here, how many
    /// followers live here, or when an empty lair fills again.
    /// </summary>
    internal Site AsSeen() => new()
    {
        Id = Id,
        Place = Place,
        Name = Name,
        Position = Position,
        People = People,
        Houses = Houses,
        BuiltBy = BuiltBy,
        Owner = Owner,
        Castle = Castle,
        EmptyUntil = EmptyUntil is null ? null : int.MaxValue,
        Buildings = [.. Buildings],
        WatchUntil = WatchUntil,
        IsRobbed = IsRobbed,
        Rests = Rests,
        Ruins = Ruins,
        Siege = Siege,
        Guards = [.. Guards.Select(squad => squad.AsSeen())],
        Home = [.. Home.Select(squad => squad.AsSeen())],
        Riders = [.. Riders.Select(squad => squad.AsSeen())],
        Folk = Folk,
    };
}

/// <summary>A player has siege equipment before a castle, or has it built. It lasts as long as an army of theirs stays beside the castle.</summary>
/// <param name="Ready">The turn from which on they can attack.</param>
public sealed record Siege(int Player, int Ready);

/// <summary>A player has beaten the creatures of a lair, and the lord of the castle in whose land it lies has not thanked them yet.</summary>
/// <param name="Lair">Id of the lair.</param>
/// <param name="Turn">When that was.</param>
public sealed record Debt(string Lair, int Turn);

/// <summary>A look at a spot through magic. What the player has seen there they remember like everything else.</summary>
/// <param name="Turn">It lasts until the turn of the player ends.</param>
public sealed record Vision(int Turn, GridPoint Spot);

/// <summary>Those who have built a place. They may be long gone.</summary>
/// <param name="Culture">Id of a <see cref="CultureDef"/>. A save can name one that no loaded pack provides.</param>
/// <param name="Faith">Id of a <see cref="FaithDef"/>, in the same way.</param>
public sealed record Builders(string Culture, string Faith)
{
    public static Builders Of(FactionDef people) => new(people.Culture, people.Faith);
}

/// <summary>How many followers work in a district, as its owner has decided. Fewer do if there are not enough.</summary>
public sealed record WorkOrder(string District, int Workers);

/// <summary>Where something precious is right now. What nobody has and no site holds is lost, until a lair has it again.</summary>
public sealed class Artifact
{
    /// <summary>Which <see cref="ArtifactDef"/> it is. Every world has each of them at most once.</summary>
    public required string Id { get; init; }

    /// <summary>The squad that carries it, always a champion. One who has fallen on a field that their side held still has it.</summary>
    public int? Bearer { get; set; }

    /// <summary>The site where it lies.</summary>
    public string? Site { get; set; }
}

/// <summary>Followers who travel together to a place. The map does not show them, and others do not know of them.</summary>
public sealed class Journey
{
    /// <summary>Their side, or <see cref="Player.Nobody"/> for those who were sent away: they have left their side and belong to nobody's on the way.</summary>
    public required int Owner { get; init; }

    /// <summary>How many of them there are.</summary>
    public required int Followers { get; set; }

    /// <summary>The site that they set out from. They go back there when their side has no town left for them.</summary>
    public required string From { get; init; }

    /// <summary>The site that they travel to.</summary>
    public required string To { get; init; }

    /// <summary>The turn in which they arrive: when the turn of their side begins, or for those who belong to nobody, when the turn itself begins.</summary>
    public required int Arrives { get; init; }

    /// <summary>
    /// The unit as which a single follower stands guard where they arrive, one that the guilds of that place train or else those
    /// of the town that they come from. Null for followers who only come to live there. Only <see cref="Campaign.JoinRaces"/> changes it.
    /// </summary>
    public string? Guard { get; set; }

    /// <summary>Whether their owner has sent them. Those who live where they arrive then stay there, see <see cref="Site.Settled"/>.</summary>
    public bool Settles { get; init; }
}

public enum TravellerKind
{
    /// <summary>A band of mercenaries, who can be hired one squad after the other.</summary>
    Mercenaries,

    /// <summary>A merchant, who sells better trade, weapons and armour, and an artifact if they carry one.</summary>
    Merchant,
}

/// <summary>
/// Mercenaries or a merchant, who walk across the map from the places of one player to those of the next, always in the same
/// order. Whoever sees their tile sees them. The owner of the place where they stay knows more of them, and so does whoever has
/// an army with them on the road, see <see cref="CampaignView.TravellersWith"/>.
/// </summary>
public sealed class Traveller
{
    public required TravellerKind Kind { get; init; }

    /// <summary>
    /// The player whose place they stay at, or on the way the one whom they visit next. <see cref="Player.Nobody"/> for those
    /// whom a player only sees, see <see cref="AsSeen"/>.
    /// </summary>
    public required int Host { get; set; }

    /// <summary>Where they are: on their way, or at the place where they stay.</summary>
    public GridPoint Position { get; set; }

    /// <summary>The site where they stay, whoever holds it now. Null while they are on their way.</summary>
    public string? Site { get; set; }

    /// <summary>
    /// On the way, the place that they walk to: one of their host, or while the host has none, of somebody else. Null while they
    /// stay, or while no player has a place for them.
    /// </summary>
    public string? Goal { get; set; }

    /// <summary>While they stay, the turn in which they leave. On the way, the turn in which they arrive.</summary>
    public required int Until { get; set; }

    /// <summary>
    /// The squads of a band of mercenaries who can still be hired. Whenever a band sets out it has others. Without anybody left it
    /// is gone, and a new one sets out from afar.
    /// </summary>
    public List<Squad> Squads { get; init; } = [];

    /// <summary>The artifact that a merchant sells, or null. Nobody else has it meanwhile.</summary>
    public string? Artifact { get; set; }

    /// <summary>The weapons and armour for whole squads that a merchant sells. Whenever they set out they have others.</summary>
    public List<Kit> Sets { get; init; } = [];

    /// <summary>
    /// The places of others that they have seen on the way to a tavern, as they last saw them. They tell of them there, and nobody knows
    /// of it before that. Empty for everybody who goes elsewhere or has arrived.
    /// </summary>
    public List<SeenSite> SeenPlaces { get; init; } = [];

    /// <summary>The same for the armies of players.</summary>
    public List<SeenArmy> SeenArmies { get; init; } = [];

    /// <summary>
    /// What anyone who sees their tile sees: who they are, where, and whether they have settled down at the place there, but not
    /// whom they visit, what they offer, or until when.
    /// </summary>
    internal Traveller AsSeen() => new() { Kind = Kind, Host = Player.Nobody, Position = Position, Site = Site, Until = 0 };

    /// <summary>What anyone who stands with them on the road knows besides: what they offer.</summary>
    internal Traveller AsMet() => new() { Kind = Kind, Host = Player.Nobody, Position = Position, Until = 0, Squads = Squads, Artifact = Artifact, Sets = Sets };
}

/// <param name="Target">Tile being attacked. The attacker has not entered it yet.</param>
public sealed record PendingBattle(int AttackingArmy, GridPoint Target);

/// <summary>Something that is being built at a place.</summary>
/// <param name="Building">Id of the <see cref="BuildingDef"/>, or null when the place itself becomes something larger, see <see cref="PlaceDef.Grows"/>.</param>
/// <param name="Begun">The turn in which it began.</param>
/// <param name="Stands">The turn that begins with it. What it does begins then, and never sooner.</param>
/// <param name="Paid">What its owner has paid for it. Nothing if somebody else has begun it, so nobody can sell what others have paid for.</param>
public sealed record Construction(string? Building, int Begun, int Stands, int Paid);
