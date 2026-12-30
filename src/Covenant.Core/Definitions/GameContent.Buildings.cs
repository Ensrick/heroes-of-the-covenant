using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Runtime.CompilerServices;

namespace Covenant.Core.Definitions;

/// <summary>
/// Which buildings belong together, and what has to stand before each of them. The rules, the computer and every text ask here, so
/// that all of them give the same answer. What is standing are always the ids of the buildings of one town.
/// </summary>
public sealed partial record GameContent
{
    /// <summary>
    /// What <see cref="BranchOf"/> says about every building of a content. The computer asks for all of them before every step, so
    /// they are worked out once. A changed copy of a content is another one, and gets answers of its own.
    /// </summary>
    private static readonly ConditionalWeakTable<GameContent, FrozenDictionary<string, BuildingDef>> Branches = [];

    /// <summary>
    /// With which building each one that somebody has asked about begins, and for what each of them waits where nothing stands yet.
    /// Every step of a workshop asks for steps of its guildhall, so without this the computer would look through all buildings again
    /// and again. One at a time, because the checks ask as well, and they have to find content that leads nowhere.
    /// </summary>
    private static readonly ConditionalWeakTable<GameContent, ConcurrentDictionary<string, string>> Beginnings = [];
    private static readonly ConditionalWeakTable<GameContent, ConcurrentDictionary<string, BuildingDef[]>> Needs = [];

    /// <summary>All buildings of a branch in the order of their tiers, for the branches that somebody has asked about.</summary>
    private static readonly ConditionalWeakTable<GameContent, ConcurrentDictionary<string, BuildingDef[]>> StepsOfBranches = [];

    /// <summary>
    /// What <see cref="NeededFor"/> has found: first for everything that stands in a town, and then for each building there. Towns stay the same
    /// from one step of the computer to the next, and it asks for dozens of buildings in each of them.
    /// </summary>
    private static readonly ConditionalWeakTable<GameContent, ConcurrentDictionary<string, ConcurrentDictionary<string, BuildingDef[]>>> Found = [];

    /// <summary>So many different towns it remembers, before it begins again.</summary>
    private const int MostTowns = 500;

    /// <summary>
    /// A building and those that it extends, the first one first. All that begin with the same one are a branch. Other things can have
    /// to stand before it as well, see <see cref="NeededFor"/>.
    /// </summary>
    public IReadOnlyList<BuildingDef> WayTo(BuildingDef building) => building.After is { } before ? [.. WayTo(Buildings[before]), building] : [building];

    /// <summary>Whether the rest of its district waits for this building. See <see cref="DistrictDef.Main"/>.</summary>
    public bool IsMain(BuildingDef building) => Districts[building.District].Main == building.Id;

    /// <summary>What a district begins with: its main building, or else the first one of the lowest tier. Null if nothing is ever built there.</summary>
    public BuildingDef? FirstOf(string district) => Districts[district].Main is { } main ? Buildings[main]
        : Buildings.Values.Where(building => building.District == district).OrderBy(building => building.Tier).ThenBy(building => building.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>
    /// What a building itself waits for. Of each group one building is enough, and without any group it can begin. Those in the
    /// groups can have to wait as well: <see cref="NeededFor"/> says for what.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<BuildingDef>> LacksOf(BuildingDef building, IReadOnlyCollection<string> standing)
    {
        List<IReadOnlyList<BuildingDef>> lacks = [];

        // Whatever extends another building leaves it to that one to wait for the main building.
        if ((building.After ?? (IsMain(building) ? null : Districts[building.District].Main)) is { } before && !standing.Contains(before))
        {
            lacks.Add([Buildings[before]]);
        }

        foreach (AskDef ask in building.Asks ?? [])
        {
            if (!ask.Of.Any(branch => StepsOf(branch, standing) >= ask.Steps))
            {
                lacks.Add([.. ask.Of.SelectMany(branch => StepsThatLead(branch, ask.Steps, standing))]);
            }
        }

        return lacks;
    }

    /// <summary>
    /// Everything that is still missing before a building, and then the building itself, in an order in which all of it can be
    /// built. Where one of several is enough, it is the one that takes the fewest others, and then the cheapest.
    /// </summary>
    /// <returns>Nothing if it stands already.</returns>
    public IReadOnlyList<BuildingDef> NeededFor(BuildingDef building, IEnumerable<string> standing)
    {
        // Somebody can ask what would be needed for a changed copy of a building.
        string[] there = [.. standing.Order(StringComparer.Ordinal)];
        if (!Buildings.TryGetValue(building.Id, out BuildingDef? known) || !ReferenceEquals(known, building))
        {
            return FindNeeded(building, there);
        }

        ConcurrentDictionary<string, ConcurrentDictionary<string, BuildingDef[]>> towns = Found.GetValue(this, _ => new(StringComparer.Ordinal));
        string town = string.Join(' ', there);
        if (!towns.TryGetValue(town, out ConcurrentDictionary<string, BuildingDef[]>? found))
        {
            if (towns.Count >= MostTowns)
            {
                towns.Clear();
            }

            found = towns.GetOrAdd(town, _ => new(StringComparer.Ordinal));
        }

        return found.GetOrAdd(building.Id, _ => [.. FindNeeded(building, there)]);
    }

    private List<BuildingDef> FindNeeded(BuildingDef building, IEnumerable<string> standing)
    {
        HashSet<string> there = [.. standing];
        List<BuildingDef> needed = [];
        if (there.Contains(building.Id))
        {
            return needed;
        }

        // Where there is no choice comes first, because what has to be built anyway can be enough for the rest.
        while (LacksOf(building, there).MinBy(options => options.Count) is { } options)
        {
            List<BuildingDef> way = options.Select(option => FindNeeded(option, there))
                .OrderBy(steps => steps.Count).ThenBy(steps => steps.Sum(step => step.Price)).ThenBy(steps => steps[^1].Id, StringComparer.Ordinal).First();
            needed.AddRange(way);
            there.UnionWith(way.Select(step => step.Id));
        }

        needed.Add(building);
        return needed;
    }

    /// <summary>How many steps of a branch stand. Each of its buildings is one.</summary>
    /// <param name="branch">Id of the building with which it begins.</param>
    public int StepsOf(string branch, IEnumerable<string> standing) => standing.Count(id => BeginningOf(id) == branch);

    /// <summary>Id of the first building on the <see cref="WayTo"/> another one.</summary>
    private string BeginningOf(string building) => Beginnings.GetValue(this, _ => new(StringComparer.Ordinal)).GetOrAdd(building, id => WayTo(Buildings[id])[0].Id);

    /// <summary>
    /// The building with which somebody begins who has decided for a branch, as the computer does. That can be the main building of the
    /// district: whoever wants creatures begins with the tower of the mages. A main building that stands in every new town is no
    /// decision, so there each branch has its own first building. What other districts have to build before that belongs to branches of theirs.
    /// </summary>
    public BuildingDef BranchOf(BuildingDef building) =>
        Branches.GetValue(this, content => content.Buildings.ToFrozenDictionary(pair => pair.Key, pair => content.FindBranch(pair.Value)))[building.Id];

    private BuildingDef FindBranch(BuildingDef building)
    {
        BuildingDef start = WayTo(building)[0];
        return NeededFor(start, []).FirstOrDefault(step => step.District == start.District && !Places.Values.Any(place => place.Buildings?.Contains(step.Id) == true)) ?? start;
    }

    /// <summary>Whether a building could be the first one of its district now. Whichever is brings the hero of a guild.</summary>
    /// <param name="standing">What stands in one town, or in all towns of somebody whose heroes only join elsewhere.</param>
    public bool BeginsDistrict(BuildingDef building, IReadOnlyCollection<string> standing) => !standing.Any(id => Buildings[id].District == building.District)
        && !LacksOf(building, standing).Any(options => options.All(option => option.District == building.District));

    /// <summary>
    /// Ids of all buildings that do something for whoever has these troops and spells, and of those that have to stand before any
    /// of them. A hero who comes with a guild is no reason to build it: there have to be others who come from there, or spells.
    /// </summary>
    public HashSet<string> UsefulFor(IReadOnlyCollection<UnitDef> troops, IReadOnlyCollection<SpellDef> spells)
    {
        Queue<BuildingDef> found = new(Buildings.Values.Where(building => DoesSomething(building, troops, spells)));
        HashSet<string> useful = [];
        ConcurrentDictionary<string, BuildingDef[]> needs = Needs.GetValue(this, _ => new(StringComparer.Ordinal));
        while (found.TryDequeue(out BuildingDef? building))
        {
            if (useful.Add(building.Id))
            {
                foreach (BuildingDef needed in needs.GetOrAdd(building.Id, id => [.. LacksOf(Buildings[id], []).SelectMany(options => options)]))
                {
                    found.Enqueue(needed);
                }
            }
        }

        return useful;
    }

    /// <summary>
    /// The same for one building, without what comes after it. The hall of a guild does nothing by itself: it only brings the hero
    /// and some fame, and everybody else needs it. Workshops and the Enchanter are for those who can use what they work on, a tavern
    /// is for a world with travellers, and a school for champions whom it takes in. They are never among the troops of a town.
    /// </summary>
    public bool DoesSomething(BuildingDef building, IReadOnlyCollection<UnitDef> troops, IReadOnlyCollection<SpellDef> spells) =>
        building.Pays || building.Room > 0 || building.Healing > 0 || building.BringsBack || (building.Mana > 0 && spells.Count > 0)
            || building.Spies is not null || building.Scries > 0 || (building.IsSchool && HasStudents(building.District))
            || (building.Hosts is not null && Rules.Travellers.Bands + Rules.Travellers.Merchants > 0)
            || (building.Crafts is { } crafts && Kit.Kinds.Any(kind => crafts.Of(kind) > 0 && troops.Any(unit => Uses(unit, kind))))
            || (building.Enchants > 0 && Kit.Kinds.Any(kind => Rules.Equipment.Blessing?.Of(kind) is not null && troops.Any(unit => Uses(unit, kind))))
            || spells.Any(spell => spell.Building == building.Id)
            || troops.Any(unit => unit.Building is { } own && (own == building.Id || (building.Training > 0 && Buildings.TryGetValue(own, out BuildingDef? home) && home.District == building.District)));

    /// <summary>Whether somebody who casts learns anything there: a spell of any faith, or more mana.</summary>
    public bool Teaches(BuildingDef building) => building.Mana > 0 || Spells.Values.Any(spell => spell.Building == building.Id);

    /// <summary>Whether there is any champion at all who studies at the school of a guild.</summary>
    /// <param name="district">Id of the district.</param>
    public bool HasStudents(string district) => Units.Values.Any(unit => unit.Role == UnitRole.Champion && unit.SchoolDistrict == district);

    /// <summary>What these steps of a school teach together, sorted by id.</summary>
    public IReadOnlyList<SkillDef> TaughtBy(IEnumerable<BuildingDef> school) =>
        [.. school.SelectMany(building => building.Studies ?? []).Distinct().Order(StringComparer.Ordinal).Where(Skills.ContainsKey).Select(skill => Skills[skill])];

    /// <summary>What a champion of a guild could learn from other guilds, and at which buildings. The open set has none yet, and no rule asks for it.</summary>
    /// <param name="guild">Id of the district that brings the champion.</param>
    public IReadOnlyList<(BuildingDef Building, PathDef Path)> PathsFor(string guild) =>
    [
        .. Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal)
            .SelectMany(building => building.Paths ?? [], (building, path) => (Building: building, Path: path)).Where(offer => offer.Path.From == guild),
    ];

    /// <summary>
    /// What a building is for. It comes from what the content says about the building itself, those before it and those after
    /// it, so it is the same for every owner, and no other building of a pack changes it.
    /// </summary>
    public BuildingUse UseOf(BuildingDef building)
    {
        BuildingDef branch = BranchOf(building);
        IReadOnlyList<BuildingDef> way = NeededFor(building, []);
        BuildingDef part = way[Math.Min(1, way.Count - 1)];
        return building.Healing > 0 ? BuildingUse.Healing
            : building.WorksForSquads ? BuildingUse.Making
            : branch.Training > 0 ? BuildingUse.Practice
            : Units.Values.Any(unit => unit is { Role: UnitRole.Cavalry, Building: { } stable } && BeginningOf(stable) == BeginningOf(building.Id)) ? BuildingUse.Horses
            : Spells.Values.Select(spell => spell.Building).OfType<string>().Distinct().Any(school => NeededFor(Buildings[school], []).Contains(part)) ? BuildingUse.Spells
            : BuildingUse.Other;
    }

    /// <summary>
    /// Those of a branch with one of which it would have as many steps, together with everything that they extend. Where several are
    /// enough, only those that take the fewest others. If none is, because a branch divides, everything that is missing.
    /// </summary>
    private IEnumerable<BuildingDef> StepsThatLead(string branch, int steps, IReadOnlyCollection<string> standing)
    {
        int there = StepsOf(branch, standing);
        BuildingDef[] all = StepsOfBranches.GetValue(this, _ => new(StringComparer.Ordinal)).GetOrAdd(branch, id =>
            [.. Buildings.Values.Where(building => BeginningOf(building.Id) == id).OrderBy(building => building.Tier).ThenBy(building => building.Id, StringComparer.Ordinal)]);
        BuildingDef[] missing = Array.FindAll(all, building => !standing.Contains(building.Id));
        int[] reached = [.. missing.Select(building => there + WayTo(building).Count(step => !standing.Contains(step.Id)))];
        int fewest = reached.Where(count => count >= steps).DefaultIfEmpty().Min();
        return fewest == 0 ? missing : missing.Where((_, number) => reached[number] == fewest);
    }
}
