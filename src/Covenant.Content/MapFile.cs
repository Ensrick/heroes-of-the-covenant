using System.Text.Json;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content;

/// <summary>
/// A world as plain text. Random and hand-made maps use this same format, and nothing that reads it
/// can tell them apart.
/// </summary>
/// <param name="Legend">One character per terrain id.</param>
/// <param name="Rows">The terrain, one character per tile, top row first.</param>
public sealed record MapFile(
    int FormatVersion,
    string Id,
    string Name,
    IReadOnlyDictionary<string, string> Legend,
    IReadOnlyList<string> Rows,
    IReadOnlyList<MapStart> Starts,
    IReadOnlyList<MapSite> Sites)
{
    public const int CurrentVersion = 3;

    /// <summary>How many tiles wide and high a map has to be.</summary>
    public const int SmallestSize = 32;

    /// <summary>How many tiles wide and high a map can be.</summary>
    public const int LargestSize = 512;

    /// <summary>
    /// The most squads in one army or event that a file can name. In a game an army has no largest size, so this only finds slips of
    /// whoever writes the file.
    /// </summary>
    public const int MostSquads = 100;

    /// <summary>The most squads of guards that a place can have or find room for.</summary>
    public const int MostGuards = 40;

    /// <summary>What the maker of the map has planned.</summary>
    public IReadOnlyList<MapEvent> Events { get; init; } = [];

    public static MapFile Load(string file, GameContent content) => Load(file, content, map => map.Check(content));

    /// <summary>Reads a map that may be unfinished, to go on with it. It only has to be made of things that exist.</summary>
    public static MapFile LoadDraft(string file, GameContent content) => Load(file, content, map => map.CheckDraft(content));

    /// <summary>All maps of some content packs, in the order of their file names. A later pack can replace a map of an earlier one by its id.</summary>
    public static IReadOnlyList<MapFile> LoadAll(GameContent content, params IReadOnlyList<string> packFolders)
    {
        OrderedDictionary<string, MapFile> maps = [];
        foreach (string file in packFolders.Select(pack => Path.Combine(pack, "maps")).Where(IsThere).SelectMany(MapsIn))
        {
            // Players can write the names of their own maps as they like, but a pack is checked before others get it.
            MapFile map = Load(file, content, read => [.. read.Check(content), .. ContentChecks.CheckNames(ContentNames.Of(read))]);
            maps[map.Id] = map;
        }

        return [.. maps.Values];
    }

    /// <summary>Also a link to a folder that is gone. Not every system says that such a link is there.</summary>
    private static bool IsThere(string folder) => Directory.Exists(folder) || new DirectoryInfo(folder).LinkTarget is not null;

    private static IEnumerable<string> MapsIn(string folder)
    {
        try
        {
            return Directory.GetFiles(folder, "*.map.json").Order(StringComparer.Ordinal);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Like the folders of a pack, it can lead to a disk that is not there any more, or nobody may look into it.
            throw new ContentException([error.Message], error);
        }
    }

    /// <returns>The same file.</returns>
    public string Write(string file)
    {
        ContentJson.Write(file, ToJson());
        return file;
    }

    /// <summary>The same map under a name that a player gave it.</summary>
    public MapFile WithName(string name) => this with { Id = $"own:{Slug(name)}", Name = name };

    /// <summary>Numbers of the starts that a player can choose.</summary>
    public IReadOnlyList<int> StartsForPlayers() => [.. Enumerable.Range(0, Starts.Count).Where(start => Starts[start].Kind != StartKind.Computer)];

    /// <summary>
    /// The same map with other people on its open starts. Whoever stays keeps the army that the map gives them, also if they carry
    /// other things, and everybody else brings their own.
    /// </summary>
    /// <param name="wishes">One for every start. Those that keep their people do not listen to it.</param>
    /// <param name="seed">Decides about whatever the wishes leave open.</param>
    public MapFile WithFactions(GameContent content, IReadOnlyList<FactionWish> wishes, ulong seed)
    {
        MapFile map = AsPlayed(content);
        FactionDef[] before = [.. map.Starts.Select(start => start.Faction)];
        FactionWish[] all = [.. map.Starts.Zip(wishes, (start, wish) => start.Kind == StartKind.Open ? wish : FactionWish.For(content, start.Faction))];
        foreach ((int start, FactionDef faction) in Factions.ForGame(content, all, before, seed).Index())
        {
            map = faction == before[start] ? map : map.WithFaction(content, start, faction);
        }

        return map;
    }

    /// <summary>The same map with those people on its starts who begin a new game there, see <see cref="GameContent.AsPlayed"/>.</summary>
    /// <returns>The very same map if they are those who stand in the file.</returns>
    public MapFile AsPlayed(GameContent content)
    {
        MapStart[] starts = [.. Starts.Select(start => start with { Faction = content.AsPlayed(start.Faction) })];
        return starts.SequenceEqual(Starts) ? this : this with { Starts = starts };
    }

    /// <summary>
    /// The same map with everybody of the race that they belong to now, see <see cref="GameContent.JoinedRaces"/>. A map does not say whose
    /// people live at a place, so its guards are the usual ones. Where nobody can begin with the new race, whoever has its place does. The map
    /// can be unfinished or broken, because nobody has checked it yet.
    /// </summary>
    /// <returns>The very same map if nobody on it has joined anybody.</returns>
    public MapFile JoinRaces(GameContent content)
    {
        FactionDef[] people = [.. Starts.Select(start => start.Faction)];
        MapStart[] starts = [.. Starts.Select(start => start with { Faction = content.ChoiceNow(start.Faction), Squads = content.SquadsNow(start.Squads, [start.Faction, .. people])! })];
        MapSite[] sites = [.. Sites.Select(site => site with { Guards = content.SquadsNow(site.Guards, [])! })];
        MapEvent[] events = [.. Events.Select(planned => content.EventNow(planned, people))];
        return starts.SequenceEqual(Starts) && sites.SequenceEqual(Sites) && events.SequenceEqual(Events) ? this : this with { Starts = starts, Sites = sites, Events = events };
    }

    /// <summary>The same map, but with another faction in one of its starts. Another people brings its own army.</summary>
    private MapFile WithFaction(GameContent content, int start, FactionDef faction) => this with
    {
        Starts = [.. Starts.Select((other, number) => number == start
            ? other with { Faction = faction, Squads = faction.IsSamePeopleAs(other.Faction) ? other.Squads : content.StartingArmyOf(faction) }
            : other)],
    };

    public string ToJson() => JsonSerializer.Serialize(this, ContentJson.Options) + "\n";

    /// <summary>Everything that would stop a game from starting on this map. Empty when it is fine.</summary>
    public IReadOnlyList<string> Check(GameContent content)
    {
        List<string> problems = [.. CheckDraft(content)];
        if (Starts.Count < 2)
        {
            problems.Add("a map needs at least two starts.");
        }
        else if (StartsForPlayers().Count == 0)
        {
            problems.Add("only the computer can play here. At least one start has to be for players.");
        }

        problems.AddRange(Starts.Where(start => start.Squads.Count is 0 or > MostSquads)
            .Select(start => $"'{start.Faction.Name}' starts with {start.Squads.Count} squads, outside 1 to {MostSquads}."));
        problems.AddRange(Sites.Where(site => site.Guards.Count > MostGuards).Select(site => $"site '{site.Id}' has {site.Guards.Count} squads of guards, more than {MostGuards}."));
        problems.AddRange(ContentChecks.CheckCauses(Events, Starts.Count, [.. Sites.Select(site => site.Id)]));

        if (problems.Count == 0)
        {
            problems.AddRange(CheckPlaces(content));
        }

        return problems;
    }

    /// <summary>The part of the check that even an unfinished map has to pass: it is made of things that exist.</summary>
    private List<string> CheckDraft(GameContent content)
    {
        List<string> problems = [.. CheckLand(content)];
        string[] unknown = [.. Starts.SelectMany(start => ContentChecks.CheckFaction(start.Faction, content))];
        problems.AddRange(unknown);
        if (unknown.Length == 0)
        {
            IReadOnlyList<MapStart> starts = AsPlayed(content).Starts;
            problems.AddRange(starts.Where((start, index) => starts.Take(index).Any(earlier => earlier.Faction.IsSamePeopleAs(start.Faction)))
                .Select(start => $"the faction '{start.Faction.Name}' is the same people as an earlier one."));
        }

        problems.AddRange(Sites.GroupBy(site => site.Id).Where(group => group.Count() > 1).Select(group => $"site id '{group.Key}' is used twice."));
        problems.AddRange(Sites.Where(site => site.Loot < 0).Select(site => $"site '{site.Id}' has a loot of {site.Loot}."));
        problems.AddRange(Sites.Where(site => !content.Places.ContainsKey(site.Place)).Select(site => $"site '{site.Id}' is an unknown place, '{site.Place}'."));
        problems.AddRange(Starts.SelectMany(start => ContentChecks.CheckSquads($"start of '{start.Faction.Name}'", start.Squads, content)));
        problems.AddRange(Sites.SelectMany(site => ContentChecks.CheckSquads($"site '{site.Id}'", site.Guards, content)));
        problems.AddRange(ContentChecks.CheckEvents(Events, content));
        return problems;
    }

    /// <summary>The part of the check that a running game still depends on.</summary>
    internal IReadOnlyList<string> CheckLand(GameContent content)
    {
        if (FormatVersion != CurrentVersion)
        {
            return [$"format version {FormatVersion} is not supported, this game reads {CurrentVersion}."];
        }

        List<string> problems = [];
        if (Rows.Count is < SmallestSize or > LargestSize || Rows[0].Length is < SmallestSize or > LargestSize)
        {
            return [$"a map must be {SmallestSize} to {LargestSize} tiles wide and high."];
        }

        for (int y = 0; y < Rows.Count; y++)
        {
            if (Rows[y].Length != Rows[0].Length)
            {
                problems.Add($"row {y} has {Rows[y].Length} tiles, the first row has {Rows[0].Length}.");
            }

            foreach (char tile in Rows[y].Distinct().Where(tile => !Legend.ContainsKey(tile.ToString())))
            {
                problems.Add($"row {y} uses '{tile}', which is not in the legend.");
            }
        }

        problems.AddRange(Legend.Values.Where(id => id is null || !content.Terrains.ContainsKey(id)).Select(id => $"unknown terrain '{id}'."));
        return problems;
    }

    public WorldMap BuildWorld(GameContent content)
    {
        Torus grid = new(Rows[0].Length, Rows.Count);
        return new WorldMap(grid, [.. Rows.SelectMany(row => row).Select(tile => content.Terrains[Legend[tile.ToString()]])]);
    }

    /// <summary>How the people of a place build: like those of the closest start.</summary>
    public BuildStyle HousesOf(GameContent content, MapSite site) => Starts.Count == 0 ? default : content.StyleOf(ClosestTo(site)).Building;

    /// <summary>Who has built a place: the people of the closest start. Null on a map without any.</summary>
    public Builders? BuildersOf(MapSite site) => Starts.Count == 0 ? null : Builders.Of(ClosestTo(site));

    /// <summary>What the land looks like around those who begin here.</summary>
    public Homelands HomelandsOf(GameContent content) =>
        new(new Torus(Rows[0].Length, Rows.Count), [.. Starts.Select(start => (new GridPoint(start.X, start.Y), content.LandAround(start.Faction)))]);

    private FactionDef ClosestTo(MapSite site) =>
        Starts[new Torus(Rows[0].Length, Rows.Count).ClosestTo(new GridPoint(site.X, site.Y), Starts.Select(start => new GridPoint(start.X, start.Y)))].Faction;

    /// <summary>Starts a new campaign on this map.</summary>
    /// <param name="humanStart">Number of the start that the human plays, or null to let the computer play everyone.</param>
    /// <param name="difficulty">Null for a fair game.</param>
    public Campaign StartCampaign(GameContent content, ulong seed, int? humanStart, DifficultyDef? difficulty = null) =>
        AsPlayed(content).Begin(content, seed, humanStart, difficulty);

    /// <summary>Its people already have the races that they play with.</summary>
    private Campaign Begin(GameContent content, ulong seed, int? humanStart, DifficultyDef? difficulty)
    {
        WorldMap world = BuildWorld(content);
        CampaignState state = new() { Seed = seed, Edition = CampaignState.NewestEdition, Starts = [.. Starts.Select(start => new GridPoint(start.X, start.Y))], Players = [], Armies = [], Sites = [], Events = [.. Events] };
        for (int owner = 0; owner < Starts.Count; owner++)
        {
            MapStart start = Starts[owner];
            Army army = new()
            {
                Id = state.TakeId(),
                Owner = owner,
                Position = new GridPoint(start.X, start.Y),
                Squads = CreateSquads(content, state, start.Squads.Select(squad => squad with { Unit = content.VersionFor(start.Faction, squad.Unit) })),
            };
            state.Armies.Add(army);
            state.Players.Add(new Player
            {
                Faction = start.Faction,
                IsHuman = owner == humanStart,
                Lord = army.Squads.Find(squad => content.Units[squad.Unit].Role == UnitRole.Champion)?.Id,
                Income = owner == humanStart ? FixedMath.Whole : difficulty?.Income ?? FixedMath.Whole,
                RivalOdds = owner == humanStart ? null : difficulty?.RivalOdds,
                Home = owner == humanStart ? null : difficulty?.Home,
                Knowledge = Knowledge.None(world.Grid.Count),
            });
        }

        foreach (MapSite site in Sites)
        {
            // Whoever starts in a town owns it from the beginning, with the guards of its garrison: followers on guard already.
            GridPoint position = new(site.X, site.Y);
            int owner = state.Starts.Contains(position) ? state.Starts.IndexOf(position) : Player.Nobody;
            PlaceDef place = content.Places[site.Place];
            state.Sites.Add(new Site
            {
                Id = site.Id,
                Place = site.Place,
                Name = site.Name,
                Position = position,
                People = place.Kind is PlaceKind.Town or PlaceKind.Castle ? ClosestTo(site) : null,
                Houses = HousesOf(content, site).Houses,
                BuiltBy = BuildersOf(site),
                Owner = owner,
                Loot = owner == Player.Nobody ? site.Loot : 0,
                Followers = place.Followers,
                Buildings = [.. place.Buildings ?? []],
                Guards = CreateSquads(content, state, owner == Player.Nobody ? site.Guards
                    : place.Garrison.Select(squad => squad with { Unit = content.VersionFor(Starts[owner].Faction, squad.Unit) })),
            });
            state.Sites[^1].Folk = Themes.Draw(content, state, state.Sites[^1]);
        }

        Campaign campaign = new(content, world, state);
        campaign.DivideLand();
        for (int player = 0; player < state.Players.Count; player++)
        {
            campaign.GiveGold(player, content.Rules.StartingGold);
        }

        campaign.CallUpHomes();
        campaign.SendTravellers();
        campaign.HideArtifacts();
        campaign.Begin();
        campaign.SetOut();
        return campaign;
    }

    /// <summary>What is left of a name in an id. Names that differ only in signs or capitals have the same one.</summary>
    internal static string Slug(string name)
    {
        string letters = string.Concat(name.ToLowerInvariant().Select(letter => char.IsLetterOrDigit(letter) ? letter : ' '));
        string slug = string.Join('-', letters.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length > 0 ? slug : "map";
    }

    private static MapFile Load(string file, GameContent content, Func<MapFile, IReadOnlyList<string>> check)
    {
        List<string> problems = [];
        if (ContentLoader.Read<MapFile>(file, problems, CurrentVersion) is not { } map)
        {
            throw new ContentException(problems);
        }

        map = map.JoinRaces(content);
        problems.AddRange(check(map).Select(problem => $"{Path.GetFileName(file)}: {problem}"));
        return problems.Count == 0 ? map : throw new ContentException(problems);
    }

    private static List<Squad> CreateSquads(GameContent content, CampaignState state, IEnumerable<SquadSpec> squads) =>
        [.. squads.Select(squad => Squad.Fresh(content, state.TakeId(), squad.Unit, squad.Level))];

    /// <summary>
    /// Every start and site must be on its own dry tile and reachable from the first start. Only starts can share theirs with
    /// a place that is worth owning. Events can be anywhere, unless an army appears there.
    /// </summary>
    private List<string> CheckPlaces(GameContent content)
    {
        List<string> problems = [];
        WorldMap world = BuildWorld(content);
        GridPoint[] starts = [.. Starts.Select(start => new GridPoint(start.X, start.Y))];
        GridPoint[] sites = [.. Sites.Select(site => new GridPoint(site.X, site.Y))];
        List<(string Name, GridPoint Point, bool IsTaken)> places =
        [
            .. Starts.Select((start, number) => ($"start of '{start.Faction.Name}'", starts[number], starts.Take(number).Contains(starts[number]))),
            .. Sites.Select((site, number) => ($"site '{site.Id}'", sites[number],
                sites.Take(number).Contains(sites[number]) || (content.Places[site.Place].Kind == PlaceKind.Lair && starts.Contains(sites[number])))),
        ];
        foreach ((string name, GridPoint point, bool isTaken) in places)
        {
            if (world.Grid.Wrap(point) != point)
            {
                problems.Add($"{name} is outside the map.");
            }
            else if (isTaken)
            {
                problems.Add($"{name} shares its tile with something else.");
            }
            else if (!world.TerrainAt(point).IsPassable)
            {
                problems.Add($"{name} at {point} is on ground that nobody can enter.");
            }
        }

        problems.AddRange(Events.Where(planned => world.Grid.Wrap(planned.Position) != planned.Position).Select(planned => $"event '{planned.Name}' is outside the map."));

        // Routes say nothing while a place itself is wrong, least of all the one they start from.
        if (problems.Count == 0)
        {
            HashSet<GridPoint> reachable = world.ReachableFrom(places[0].Point);
            problems.AddRange(places.Where(place => !reachable.Contains(place.Point))
                .Select(place => $"{place.Name} at {place.Point} cannot be reached from the {places[0].Name}."));
            problems.AddRange(Events.Where(planned => planned.Then is { Troops.Count: > 0 } or { Creatures.Count: > 0 } && !reachable.Contains(planned.Position))
                .Select(planned => $"event '{planned.Name}' brings an army to {planned.Position}, where nobody can go."));
        }

        return problems;
    }
}

/// <param name="Squads">The army that the faction starts with. Its first champion is the lord.</param>
public sealed record MapStart(FactionDef Faction, int X, int Y, IReadOnlyList<SquadSpec> Squads, StartKind Kind = StartKind.Open);

/// <summary>Who can lead the people of a start.</summary>
public enum StartKind
{
    /// <summary>Every player, who can also put a faction of their own in its place.</summary>
    Open,

    /// <summary>Every player, but nobody can take its place, because the map needs these people.</summary>
    Fixed,

    /// <summary>Only the computer.</summary>
    Computer,
}

/// <param name="Place">Id of the <see cref="PlaceDef"/> that says what the site gives to its owner.</param>
/// <param name="Guards">Who holds it when the game begins. In a town of nobody they are a part of its home defence, and the others stand up beside them.</param>
public sealed record MapSite(string Id, string Place, string Name, int X, int Y, int Loot, IReadOnlyList<SquadSpec> Guards);
