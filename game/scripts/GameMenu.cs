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
internal sealed class GameMenu(Dialog dialog, Action<GameSession> start, Action<GameContent, MapFolder, MapFile, string?> edit)
{
    private const string CannotStart = "The game could not start";
    private const string CannotRead = "The maps could not be opened";
    private const string WhomToLead = "Whom do you lead? The computer plays everyone else.";

    /// <summary>How many others can be in a random world.</summary>
    private static readonly int[] Rivals = [1, 2, 3, 5, 7];

    /// <summary>Asks for a world to play in.</summary>
    /// <param name="onEscape">What to do when the player wants none, or null when they have to choose.</param>
    /// <param name="others">What they can do instead.</param>
    public void ChooseWorld(string title, Action? onEscape, params (string Text, Action Pressed)[] others)
    {
        dialog.Try(CannotStart, Load, loaded => Ask(loaded.Content, loaded.Maps), onEscape);

        static (GameContent Content, IReadOnlyList<MapFile> Maps) Load()
        {
            GameContent content = GameSession.LoadContent();
            return (content, GameSession.LoadMaps(content));
        }

        void Ask(GameContent content, IReadOnlyList<MapFile> maps) => dialog.Ask(
            title,
            "Choose a world. Random ones are different every time, and fair to everyone. During a game, F1 shows the controls.",
            onEscape,
            [
                [
                    new Choice("Random world", () => ChooseFaction(content, Again)),
                    .. maps.Select(map => new Choice(map.Name, () => ChooseStart(content, map, Again))),
                ],
            ],
            [("Your own maps", () => ChooseMap(Again)), .. others]);

        void Again() => ChooseWorld(title, onEscape, others);
    }

    /// <summary>Asks which map of their own the player wants to play or to change.</summary>
    /// <param name="back">What to do when they want neither.</param>
    public void ChooseMap(Action back) => dialog.Try(CannotRead, GameSession.LoadContent, content => ChooseMap(content, back), back);

    /// <summary>Asks whom the player leads on a map.</summary>
    public void ChooseStart(GameContent content, MapFile map, Action back)
    {
        (string, Action)[] others = map.Starts.Any(start => start.Kind == StartKind.Open) ? [("Your own faction", () => BringFaction(content, map, Again))] : [];
        dialog.Ask(
            map.Name,
            WhomToLead,
            back,
            [
                .. map.StartsForPlayers().Select(number => GameSession.OnMap(content, map, number)).Select(offer => (offer.Leader, (Action)(() => ChooseDifficulty(offer, Again)))),
                .. others,
                ("Back", back),
            ]);

        void Again() => ChooseStart(content, map, back);
    }

    private void BringFaction(GameContent content, MapFile map, Action back)
    {
        FactionForm form = new(content, Settings.Faction, asksForRival: false);
        dialog.Ask("Your own faction", "Choose who you are.", back, form, ("Next", Next), ("Back", back));

        void Next()
        {
            Settings.Faction = form.Remember();
            (string Owner, GameOffer Offer)[] starts = [.. map.StartsFor(form.Faction).Select(start => (map.Starts[start].Faction.Name, OfferAt(start)))];
            ChoosePlace();

            void ChoosePlace() => dialog.Ask(
                map.Name,
                starts.Length == 0 ? "These people are on the map already." : "Whose place do you take?",
                Again,
                [.. starts.Select(start => ($"That of {start.Owner}", (Action)(() => ChooseDifficulty(start.Offer, ChoosePlace)))), ("Back", Again)]);
        }

        void Again() => BringFaction(content, map, back);

        GameOffer OfferAt(int start)
        {
            FactionDef faction = Factions.Distinguish(content, form.Faction, map.Starts.Where((_, number) => number != start).Select(other => other.Faction));
            return GameSession.OnMap(content, map.WithFaction(content, start, faction), start);
        }
    }

    private void ChooseFaction(GameContent content, Action back)
    {
        dialog.Ask(
            "Random world",
            WhomToLead,
            back,
            [
                .. content.ReadyMadeFactions().Select(faction => (faction.Name, (Action)(() => ChooseRivals(content, [faction], Again)))),
                ("Your own faction", () => CreateFaction(content, Again)),
                ("Back", back),
            ]);

        void Again() => ChooseFaction(content, back);
    }

    private void CreateFaction(GameContent content, Action back)
    {
        FactionForm form = new(content, Settings.Faction, asksForRival: true);
        dialog.Ask("Your own faction", "Choose who you are and whom you fight, in a random world.", back, form, ("Next", Next), ("Back", back));

        void Next()
        {
            Settings.Faction = form.Remember();
            ChooseRivals(content, [form.Faction, form.Rival], () => CreateFaction(content, back));
        }
    }

    /// <param name="chosen">The player's faction first, and then whom they want to fight.</param>
    private void ChooseRivals(GameContent content, IReadOnlyList<FactionDef> chosen, Action back)
    {
        dialog.Ask(
            $"{chosen[0].Name}, random world",
            "How many rivals do you want? The world grows with their number, and they fight each other, too.",
            back,
            [
                .. Rivals.Select(rivals => (
                    rivals == 1 ? "One rival" : $"{rivals} rivals", (Action)(() => ChooseDifficulty(GameSession.RandomWorld(content, chosen, rivals), Again)))),
                ("Back", back),
            ]);

        void Again() => ChooseRivals(content, chosen, back);
    }

    private void ChooseDifficulty(GameOffer offer, Action back) => dialog.Ask(
        $"{offer.Leader}, {offer.World}",
        "How hard shall it be? On every level your rivals follow the same rules as you and know only what they have seen. But the same places pay them "
            + string.Join(", ", offer.Difficulties.Select(level => level.IsFair ? $"as much as you on {level.Name}" : $"{level.Income / 100}% on {level.Name}")) + ".",
        back,
        [
            .. offer.Difficulties.Select(level =>
                (level.Name, (Action)(() => dialog.Try(CannotStart, () => offer.Start(GameSession.NewSeed(), level), start, () => ChooseDifficulty(offer, back))))),
            ("Back", back),
        ]);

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
                [.. MapEditor.Sizes.Select(size => new Choice($"Open grass, {size}", () => Begin(() => MapEditor.Blank("New map", size))))],
                [.. MapEditor.Sizes.Select(size => new Choice($"Random world, {size}", () => Begin(() => RandomWorld(size))))],
                [.. GameSession.LoadMaps(content).Select(map => new Choice($"Copy of {map.Name}", () => Begin(() => map)))],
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
