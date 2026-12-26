using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The loaded content and the campaign being played. Scenes show what the player knows of it, and send their commands here.
/// </summary>
public sealed class GameSession
{
    /// <summary>Whoever reads the content while it is being read already waits for it.</summary>
    private static readonly Lock Reading = new();
    private static (string Folder, GameContent Content)? _read;

    /// <summary>How many entries of their journal the player has been told.</summary>
    private int _told;

    private bool _isRevealed;

    /// <summary>The turn in which the player began or loaded this game.</summary>
    private readonly int _firstTurn;

    /// <summary>Whether <see cref="AutoSave"/> holds this game, and not one that was played before it.</summary>
    private bool _savesItself;

    /// <summary>The files into which this game has been saved since the player began or loaded it.</summary>
    private readonly HashSet<string> _written = [];

    private GameSession(GameContent content, MapFile map, Campaign campaign)
    {
        Content = content;
        Map = map;
        Truth = campaign;
        Land = new LandColors(map.HomelandsOf(content), campaign.Map.Grid);
        HumanPlayer = campaign.State.Players.FindIndex(player => player.IsHuman);
        HumanStart = campaign.State.Starts.ElementAtOrDefault(HumanPlayer);
        View = campaign.ViewOf(HumanPlayer);
        _firstTurn = campaign.State.Turn;
    }

    /// <summary>The folder with the content packs.</summary>
    public static string ContentFolder { get; set; } = FindContentFolder();

    public static string QuickSave { get; set; } = ProjectSettings.GlobalizePath("user://saves/quick.save.json");

    /// <summary>What the game saves by itself. It has a file of its own, so that it never takes the place of what the player has saved.</summary>
    public static string AutoSave { get; set; } = ProjectSettings.GlobalizePath("user://saves/auto.save.json");

    /// <summary>The folder with the maps that the player made.</summary>
    public static string OwnMaps { get; set; } = ProjectSettings.GlobalizePath("user://maps");

    public GameContent Content { get; }

    public MapFile Map { get; }

    /// <summary>What the land looks like. It is only the look of what the <see cref="View"/> shows, so it never says what is there.</summary>
    internal LandColors Land { get; }

    public int HumanPlayer { get; }

    /// <summary>Where the player began.</summary>
    public GridPoint HumanStart { get; }

    /// <summary>The campaign as the player knows it. Everything on the screen comes from here, so that it never gives away a secret.</summary>
    public PlayerView View { get; private set; }

    /// <summary>Everything, even what the player cannot know. Only tests may look at it.</summary>
    internal Campaign Truth { get; }

    public IEnumerable<Army> HumanArmies => View.State.Armies.Where(army => army.Owner == HumanPlayer);

    /// <summary>All places of the human but lairs. An empty one is not worth a look.</summary>
    public IEnumerable<Site> HumanPlaces =>
        View.State.Sites.Where(site => site.Owner == HumanPlayer && View.PlaceOf(site).Kind != PlaceKind.Lair);

    /// <summary>The turn that the player can go back to, and whether it had just begun. Null as long as nobody has saved this game.</summary>
    public (int Turn, bool HadJustBegun)? LastSaved { get; private set; }

    /// <summary>Over for the human, even if several rivals are still fighting each other.</summary>
    public bool IsOver => View.State.Winner is not null || View.State.Players[HumanPlayer].IsDefeated;

    /// <summary>Whether the others have to move before the player can go on.</summary>
    public bool IsWaiting => CampaignAi.IsToMove(Truth);

    /// <summary>Everything that the maker of the map let happen to the player, the oldest first. Some of it has nothing to tell.</summary>
    public IReadOnlyList<(int Turn, string Name, string Text)> Journal
    {
        get
        {
            Player player = View.State.Players[HumanPlayer];
            return [.. player.Journal.Select(entry => (entry.Turn, Event: View.State.Events.Find(planned => planned.Id == entry.Event)!))
                .Select(entry => (entry.Turn, entry.Event.Name, EffectText.Describe(Content, player.Faction, entry.Event.Then)))];
        }
    }

    /// <summary>What the places of the rivals pay, in percent of what they would pay the player.</summary>
    public int IncomeOfRivals => View.State.Players.Where((_, number) => number != HumanPlayer).Max(player => player.Income) / 100;

    /// <summary>
    /// All packs. They are read only once, because that takes a while and nothing can change them in the game. Broken ones are
    /// read again until they are repaired.
    /// </summary>
    public static GameContent LoadContent()
    {
        lock (Reading)
        {
            if (_read is not { } read || read.Folder != ContentFolder)
            {
                _read = read = (ContentFolder, ContentLoader.LoadToPlay(ContentLoader.PacksIn(ContentFolder)));
            }

            return read.Content;
        }
    }

    /// <summary>The maps that come with the game and its mods.</summary>
    public static IReadOnlyList<MapFile> LoadMaps(GameContent content) => MapFile.LoadAll(content, ContentLoader.PacksIn(ContentFolder));

    /// <param name="start">Number of the start that the player leads.</param>
    /// <param name="difficulty">How hard the rivals are.</param>
    public static GameSession OnMap(GameContent content, MapFile map, int start, ulong seed, DifficultyDef difficulty) =>
        new(content, map, map.StartCampaign(content, seed, start, difficulty));

    /// <summary>In a random world that is large enough for everyone.</summary>
    /// <param name="wishes">Who takes part, the player first.</param>
    /// <param name="landscape">What most of it looks like. Null leaves that to luck.</param>
    public static GameSession InRandomWorld(GameContent content, IReadOnlyList<FactionWish> wishes, LandscapeDef? landscape, ulong seed, DifficultyDef difficulty)
    {
        IReadOnlyList<FactionDef> factions = Factions.ForGame(content, wishes, content.ReadyMadeFactions(), seed);
        return OnMap(content, MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(factions.Count), factions, landscape), seed), 0, seed, difficulty);
    }

    /// <summary>Short enough to tell a friend.</summary>
    public static ulong NewSeed() => GD.Randi() % 1_000_000;

    public static GameSession Load(string file)
    {
        GameContent content = LoadContent();
        (MapFile map, Campaign campaign) = SaveFile.Load(file, content);
        GameSession session = new(content, map, campaign) { _savesItself = file == AutoSave, LastSaved = (campaign.State.Turn, false) };
        session._told = session.Journal.Count;
        session.StoppedCasting = campaign.StoppedCasting;
        return session;
    }

    /// <summary>
    /// The save to go on with: the newer one of both. One that this version cannot read only counts if there is no other, and
    /// comes without a summary. Null if nothing is saved.
    /// </summary>
    public static (string File, SaveSummary? About)? Newest()
    {
        (string File, SaveSummary? About)[] saves = [.. ((string[])[AutoSave, QuickSave]).Where(File.Exists).Select(file => (file, SaveFile.Describe(file)))];
        return saves.Length == 0 ? null : saves.OrderByDescending(save => save.About is not null).ThenByDescending(save => File.GetLastWriteTimeUtc(save.File)).First();
    }

    /// <summary>Whose champions cast spells when this game was saved and do not any more. Empty once the player has been told.</summary>
    public IReadOnlyList<UnitDef> StoppedCasting { get; set; } = [];

    /// <summary>The player gave an order. It may have been refused.</summary>
    public event Action<CampaignCommand, CommandResult>? Executed;

    /// <summary>Whether something is in the journal that the player has not been told.</summary>
    public bool HasNews => Enumerable.Range(_told, Journal.Count - _told).Any(IsNews);

    /// <summary>The next thing in the journal that the player has not been told. Null when they know everything.</summary>
    /// <returns>Where it happened as well, if the player sees that place or has just been shown the land there.</returns>
    public (string Name, string Text, GridPoint? Place, bool IsLesson)? NextNews()
    {
        while (_told < Journal.Count)
        {
            int number = _told++;
            if (IsNews(number))
            {
                MapEvent happened = EventOf(number);
                string troops = ThemeText.OfTroops(View, happened.Then.Troops ?? [], happened.Id);
                return (happened.Name, troops.Length == 0 ? Journal[number].Text : $"{Journal[number].Text}\n{troops}", View.IsInSight(happened.Position) || happened.Then.Reveals > 0 ? happened.Position : null, happened.IsLesson);
            }
        }

        return null;
    }

    /// <summary>
    /// The game that would be lost if this one saved itself now, or null. Whoever only looks at a new world or at an old save does
    /// not lose a long game by that, because this one waits for its next turn. It neither waits for an earlier state of the same
    /// game, nor for a save that nobody can play.
    /// </summary>
    public SaveSummary? WouldReplace => _savesItself || View.State.Turn > _firstTurn || SaveFile.Describe(AutoSave) is not { } saved
        || IsBefore(saved) ? null : saved;

    /// <summary>Whether a save is an earlier state of this game, or the same one.</summary>
    private bool IsBefore(SaveSummary? saved) => saved is not null && saved.Seed == Truth.State.Seed && saved.Turn <= View.State.Turn;

    /// <summary>Saves the game. It goes on even if the disk is full or does not let anybody write. What it takes the place of stays in <see cref="OlderSaves"/>, unless it is an earlier state of this game.</summary>
    /// <param name="hasJustBegun">Whether the player has done nothing in this turn yet.</param>
    /// <returns>What went wrong, or null. All of it is in the log.</returns>
    public string? Save(string file, bool hasJustBegun = false)
    {
        try
        {
            if (!_written.Contains(file) && !IsBefore(SaveFile.Describe(file)))
            {
                OlderSaves.Keep(file);
            }

            SaveFile.Write(file, Map, Truth.State);
            _written.Add(file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(error.ToString());
            return error.Message;
        }

        _savesItself |= file == AutoSave;
        LastSaved = (View.State.Turn, hasJustBegun);
        return null;
    }

    /// <summary>Nobody goes on with a game that is over. What it has not saved by itself stays.</summary>
    public void DeleteAutoSave()
    {
        if (!_savesItself)
        {
            return;
        }

        _savesItself = false;
        try
        {
            File.Delete(AutoSave);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(error.ToString());
        }
    }

    /// <param name="number">Which entry of the journal.</param>
    private MapEvent EventOf(int number)
    {
        string id = View.State.Players[HumanPlayer].Journal[number].Event;
        return View.State.Events.Find(planned => planned.Id == id)!;
    }

    /// <summary>Whether an entry of the journal is worth a window. Whoever has turned the explanations off finds them only in there.</summary>
    private bool IsNews(int number) => Journal[number].Text.Length > 0 && (Settings.Explains || !EventOf(number).IsLesson);

    public CommandResult Execute(CampaignCommand command)
    {
        CommandResult result = Truth.Execute(command);
        RenewView();
        Executed?.Invoke(command, result);
        return result;
    }

    /// <summary>Lets the computer carry out one command for whoever is to move.</summary>
    /// <returns>Everything that happened, even out of the player's sight.</returns>
    public IReadOnlyList<CampaignEvent> LetOthersMove()
    {
        IReadOnlyList<CampaignEvent> events = CampaignAi.Step(Truth);
        RenewView();
        return events;
    }

    /// <summary>The battle that waits for the player.</summary>
    public Battle CreatePendingBattle() => Truth.CreatePendingBattle();

    public CommandResult FinishPendingBattle(Battle battle)
    {
        CommandResult result = Truth.FinishPendingBattle(battle);
        RenewView();
        return result;
    }

    /// <summary>A view stays as it was, so there has to be a new one after every change.</summary>
    internal void RenewView() => View = _isRevealed ? Truth.RevealTo(HumanPlayer) : Truth.ViewOf(HumanPlayer);

    /// <summary>Whoever has come to the end of the game may see everything.</summary>
    public void Reveal()
    {
        _isRevealed = true;
        RenewView();
    }

    public Color ColorOf(int owner) =>
        new(owner < 0 ? Factions.ColorOfNobody : View.State.Players[owner].Faction.Color);

    /// <summary>Null for nobody.</summary>
    public FactionDef? FactionOf(int owner) => owner < 0 ? null : View.State.Players[owner].Faction;

    /// <summary>Whatever belongs to nobody is led by creatures.</summary>
    public string NameOf(int owner) => owner < 0 ? "Creatures" : View.State.Players[owner].Faction.Name;

    /// <summary>Beside the program in an exported game, beside the project folder while developing.</summary>
    private static string FindContentFolder()
    {
        string exported = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "content");
        return Directory.Exists(exported) ? exported : ProjectSettings.GlobalizePath("res://../content");
    }
}
