using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// All questions on the way to a game: which world, whom the player leads and how hard it shall be. Also those about the
/// maps that players make.
/// </summary>
/// <param name="start">Begins the game that the player has chosen.</param>
/// <param name="edit">Opens a map in the editor. A new one has no file yet.</param>
/// <param name="stills">Pictures of units, for those who lead the factions.</param>
internal sealed class GameMenu(Dialog dialog, Action<GameSession> start, Action<GameContent, MapFolder, MapFile, string?> edit, Stills stills)
{
    /// <summary>The map that explains the game.</summary>
    private const string FirstMap = "base:first-steps";
    private const string CannotStart = "The game could not start";
    private const string CannotRead = "The maps could not be opened";
    private const string Starting = "Starting the game";
    private const string MakingAWorld = "Making a world";

    /// <summary>The first screen: go on with a game, begin one, or do something else.</summary>
    /// <param name="resume">Goes on with the game that was saved last, or null if there is none.</param>
    /// <param name="others">What else the player can do.</param>
    public void Begin(Choice? resume, params Choice[] others)
    {
        dialog.Try(CannotStart, LoadWorlds, loaded => Ask(loaded.Content, loaded.Maps), back: null);

        void Ask(GameContent content, IReadOnlyList<MapFile> maps) => dialog.AskOnThePicture(
            [.. resume is { } last ? [last] : (Choice[])[], .. WorldsOf(content, maps, Again, isFirstGame: resume is null), .. others], resume?.Pressed);

        void Again() => Begin(resume, others);
    }

    /// <summary>Asks for a world to play in.</summary>
    /// <param name="back">What to do when the player wants none.</param>
    public void ChooseWorld(Action back)
    {
        dialog.Try(CannotStart, LoadWorlds, loaded => Ask(loaded.Content, loaded.Maps), back);

        void Ask(GameContent content, IReadOnlyList<MapFile> maps) => dialog.Ask(
            "New game",
            "Choose a world. Random ones are different every time, and fair to everyone.",
            back,
            [WorldsOf(content, maps, Again, isFirstGame: false)],
            ("Back", back));

        void Again() => ChooseWorld(back);
    }

    private static (GameContent Content, IReadOnlyList<MapFile> Maps) LoadWorlds()
    {
        GameContent content = GameSession.LoadContent();
        return (content, GameSession.LoadMaps(content));
    }

    /// <summary>Every world that somebody can play in.</summary>
    /// <param name="isFirstGame">Whether to tell the player where to start.</param>
    private Choice[] WorldsOf(GameContent content, IReadOnlyList<MapFile> maps, Action back, bool isFirstGame) =>
    [
        .. maps.SelectMany(map => map.Id == FirstMap ? WaysInto(content, map, back, isFirstGame) : [new Choice(map.Name, () => Prepare(content, map, back))]),
        new Choice("Random world", () => Prepare(content, map: null, back)),
        new Choice("Your own maps", () => ChooseMap(back)),
    ];

    /// <summary>
    /// The map that explains the game begins at once, because whoever plays for the first time knows nothing yet about what there
    /// is to choose. Whoever does chooses on the way beside it.
    /// </summary>
    private Choice[] WaysInto(GameContent content, MapFile map, Action back, bool isFirstGame) =>
    [
        new Choice(
            isFirstGame ? $"{map.Name}\nStart here, it explains the game" : map.Name,
            () => dialog.Load(Starting, CannotStart, () => Begin(content, map), start, back),
            $"You lead {map.Starts[0].Faction.Name}, and the game begins at once."),
        new Choice($"{map.Name} with other factions", () => Prepare(content, map, back), "Choose who you are and whom you meet, and how hard it is."),
    ];

    private static Func<GameSession> Begin(GameContent content, MapFile map)
    {
        (ulong seed, DifficultyDef difficulty) = (GameSession.NewSeed(), NewGameForm.UsualDifficulty(content));
        return () => GameSession.OnMap(content, map, start: 0, seed, difficulty);
    }

    /// <summary>Asks which map of their own the player wants to play or to change.</summary>
    /// <param name="back">What to do when they want neither.</param>
    public void ChooseMap(Action back) => dialog.Try(CannotRead, GameSession.LoadContent, content => ChooseMap(content, back), back);

    /// <summary>Asks who takes part, and begins the game.</summary>
    /// <param name="map">Where to play, or null for a random world.</param>
    /// <param name="before">What was chosen before something went wrong.</param>
    public void Prepare(GameContent content, MapFile? map, Action back, NewGameForm.Choices? before = null)
    {
        NewGameForm form = new(content, map, before, stills);
        dialog.Ask(
            map?.Name ?? "Random world",
            "Choose who you are and whom you meet. Whatever says Any is different in every game.",
            back,
            Widgets.Scroll(form),
            ("Start", Start),
            ("Back", back));
        dialog.AgreeByRepeating(Start);

        void Start() => dialog.Load(map is null ? MakingAWorld : Starting, CannotStart, form.Start, start, () => Prepare(content, map, back, form.Chosen));
    }

    private void ChooseMap(GameContent content, Action back)
    {
        MapFolder folder = new(GameSession.OwnMaps, content);
        (IReadOnlyList<(string File, MapFile Map)> maps, IReadOnlyList<string> problems) = folder.Load();
        string text = maps.Count == 0 ? "You have not made a map yet." : "Choose a map to play on it, or change it.";
        if (problems.Count > 0)
        {
            GD.PushWarning(string.Join('\n', problems));
            text = $"{text}\n{Dialog.FirstOf(problems)}";
        }

        dialog.Ask(
            "Your own maps",
            text,
            back,
            [
                [.. maps.Select(map => ToPlay(map.Map))],
                [.. maps.Select(map => new Choice("Change", () => edit(content, folder, map.Map, map.File)))],
            ],
            ("New map", () => CreateMap(content, folder, Again)),
            ("Show the files", ShowFiles),
            ("Back", back));

        void Again() => ChooseMap(content, back);

        Choice ToPlay(MapFile map)
        {
            IReadOnlyList<string> missing = map.Check(content);
            return missing.Count == 0 ? new Choice(map.Name, () => Prepare(content, map, Again))
                : new Choice(map.Name, null, $"Not ready to play:\n{string.Join('\n', missing)}");
        }

        void ShowFiles()
        {
            Directory.CreateDirectory(folder.Path);
            OS.ShellShowInFileManager(folder.Path);
            Again();
        }
    }

    private void CreateMap(GameContent content, MapFolder folder, Action back)
    {
        dialog.Ask(
            "New map",
            "How many tiles wide and high shall it be, and what is there at the beginning? You can change everything later except the size.",
            back,
            [
                [.. MapEditor.Sizes.Select(size => new Choice($"Open grass, {size} by {size}", () => Begin(() => MapEditor.Blank("New map", size))))],
                [.. MapEditor.Sizes.Select(size => new Choice($"Random world, {size} by {size}", () => Begin(RandomWorld(size))))],
                [.. GameSession.LoadMaps(content).Select(map => new Choice($"Copy of {map.Name}", () => Begin(() => map)))],
            ],
            ("Back", back));

        void Begin(Func<MapFile> create) => dialog.Load(
            MakingAWorld,
            CannotRead,
            () => create,
            map => edit(content, folder, map.WithName(folder.FreeName(map.Name)), null),
            () => CreateMap(content, folder, back));

        Func<MapFile> RandomWorld(int size)
        {
            ulong seed = GameSession.NewSeed();
            return () => MapGenerator.Generate(content, new MapSettings(size, content.ReadyMadeFactions()), seed).WithName("New map");
        }
    }
}
