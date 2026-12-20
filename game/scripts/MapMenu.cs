using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>All questions about the maps that players make.</summary>
/// <param name="play">Goes on with a game on one of them, or back when the player does not want it after all.</param>
/// <param name="edit">Opens a map in the editor. A new one has no file yet.</param>
internal sealed class MapMenu(Dialog dialog, Action<GameOffer, Action> play, Action<GameContent, MapFolder, MapFile, string?> edit)
{
    private const string CannotRead = "The maps could not be opened";

    private static readonly int[] Sizes = [32, 48, 64, 96, 128];

    /// <summary>Asks which map to play or to change.</summary>
    /// <param name="back">What to do when the player wants neither.</param>
    public void ChooseMap(Action back) => dialog.Try(CannotRead, GameSession.LoadContent, content => ChooseMap(content, back), back);

    /// <summary>Asks whom the player leads on a map.</summary>
    public void ChooseStart(GameContent content, MapFile map, Action back) => dialog.Ask(
        map.Name,
        "Whom do you lead? The computer plays everyone else.",
        back,
        [
            .. map.Starts.Select((start, number) => (start.Faction.Name, (Action)(() => play(GameSession.OnMap(content, map, number), () => ChooseStart(content, map, back))))),
            ("Back", back),
        ]);

    private void ChooseMap(GameContent content, Action back)
    {
        MapFolder folder = new(GameSession.OwnMaps, content);
        (IReadOnlyList<(string File, MapFile Map)> maps, IReadOnlyList<string> problems) = folder.Load();
        dialog.Ask(
            "Your own maps",
            string.Join(
                '\n',
                [
                    maps.Count == 0 ? "You have not made a map yet." : "Choose a map to play on it, or change it.",
                    .. problems,
                ]),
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
            return missing.Count == 0 ? new Choice(map.Name, () => ChooseStart(content, map, Again))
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
            "How many tiles wide and high shall it be, and what is there at the beginning? Only the size can never be changed later.",
            back,
            [
                [.. Sizes.Select(size => new Choice($"Open grass, {size}", () => Begin(() => MapEditor.Blank("New map", size))))],
                [.. Sizes.Select(size => new Choice($"Random world, {size}", () => Begin(() => RandomWorld(size))))],
                [.. MapFile.LoadAll(GameSession.ContentFolder, content).Select(map => new Choice($"Copy of {map.Name}", () => Begin(() => map)))],
            ],
            ("Back", back));

        void Begin(Func<MapFile> create) => dialog.Try(
            CannotRead,
            create,
            map => edit(content, folder, map.WithName(folder.FreeName(map.Name)), null),
            () => CreateMap(content, folder, back));

        MapFile RandomWorld(int size) =>
            MapGenerator.Generate(content, new MapSettings(size, content.ReadyMadeFactions()), GameSession.NewSeed()).WithName("New map");
    }
}
