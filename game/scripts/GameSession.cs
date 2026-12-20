using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>The loaded content and the campaign being played. Scenes read it and send commands to it.</summary>
public sealed class GameSession
{
    private const int RandomMapSize = 64;

    private GameSession(GameContent content, MapFile map, Campaign campaign)
    {
        Content = content;
        Map = map;
        Campaign = campaign;
    }

    public static string ContentFolder { get; set; } = FindContentFolder();

    public static string QuickSave { get; set; } = ProjectSettings.GlobalizePath("user://saves/quick.save.json");

    public GameContent Content { get; }

    public MapFile Map { get; }

    public Campaign Campaign { get; }

    public int HumanPlayer => Campaign.State.Players.FindIndex(player => player.IsHuman);

    public bool IsHumanTurn => Campaign.State.Players[Campaign.State.ActivePlayer].IsHuman;

    public IEnumerable<Army> HumanArmies => Campaign.State.Armies.Where(army => army.Owner == HumanPlayer);

    /// <summary>Temples and villages of the human. An empty lair is not worth a look.</summary>
    public IEnumerable<Site> HumanPlaces =>
        Campaign.State.Sites.Where(site => site.Owner == HumanPlayer && Campaign.PlaceOf(site).Kind != PlaceKind.Lair);

    /// <summary>Over for the human, even if several rivals are still fighting each other.</summary>
    public bool IsOver => Campaign.State.Winner is not null || Campaign.State.Players[HumanPlayer].IsDefeated;

    /// <summary>Every game that the content offers: each playable faction in a random world, and each start of each map.</summary>
    public static IReadOnlyList<GameOffer> Offers()
    {
        GameContent content = ContentLoader.Load(ContentFolder);
        MapSettings random = new(RandomMapSize, content.PlayableFactions());
        return
        [
            .. random.Factions.Select((faction, start) =>
                new GameOffer($"{faction.Name}, random world", seed => Begin(MapGenerator.Generate(content, random, seed), start, seed))),
            .. MapFile.LoadAll(ContentFolder, content).SelectMany(map => map.Starts.Select((place, start) =>
                new GameOffer($"{place.Faction.Name}, {map.Name}", seed => Begin(map, start, seed)))),
        ];

        GameSession Begin(MapFile map, int start, ulong seed) => new(content, map, map.StartCampaign(content, seed, start));
    }

    public static GameSession Load(string file)
    {
        GameContent content = ContentLoader.Load(ContentFolder);
        (MapFile map, Campaign campaign) = SaveFile.Load(file, content);
        return new GameSession(content, map, campaign);
    }

    public void Save(string file) => SaveFile.Write(file, Map, Campaign.State);

    public Color ColorOf(int owner) =>
        owner < 0 ? Colors.DimGray : new Color(Campaign.State.Players[owner].Faction.Color);

    public string NameOf(int owner) => owner < 0 ? "Nobody" : Campaign.State.Players[owner].Faction.Name;

    /// <summary>Beside the program in an exported game, beside the project folder while developing.</summary>
    private static string FindContentFolder()
    {
        string exported = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "content", "base");
        return Directory.Exists(exported) ? exported : ProjectSettings.GlobalizePath("res://../content/base");
    }
}

/// <param name="Name">Whom the player leads, and where.</param>
/// <param name="Start">Starts the game with this seed.</param>
public sealed record GameOffer(string Name, Func<ulong, GameSession> Start);
