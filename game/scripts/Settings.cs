using Godot;

namespace Covenant.Game;

/// <summary>Player options. Every change is written at once, so there is no way to lose one.</summary>
public static class Settings
{
    public const double SlowestSpeed = 0.5;
    public const double FastestSpeed = 10.0;
    public const double SpeedStep = 0.5;
    public const double SmallestInterface = 0.75;
    public const double LargestInterface = 2.5;
    private const string FilePath = "user://settings.cfg";
    private static readonly ConfigFile File = Open();

    /// <summary>Whether the game tests itself. See <see cref="UseForTest"/>.</summary>
    public static bool IsTest { get; private set; }

    /// <summary>Battle speed, where 1.0 is real time.</summary>
    public static double BattleSpeed
    {
        get => Math.Clamp(File.GetValue("game", "battle_speed", 1.0).AsDouble(), SlowestSpeed, FastestSpeed);
        set => Set("game", "battle_speed", Math.Clamp(Math.Round(value / SpeedStep) * SpeedStep, SlowestSpeed, FastestSpeed));
    }

    /// <summary>How loud the game is, in percent. 0 is silent.</summary>
    public static int Volume
    {
        get => Math.Clamp(File.GetValue("sound", "volume", 70).AsInt32(), 0, 100);
        set => Set("sound", "volume", Math.Clamp(value, 0, 100));
    }

    /// <summary>
    /// Size of text and buttons. Until the player chooses, everything is as large as on a screen of 1080 lines, or as large as
    /// Windows shows its own text, whichever is larger.
    /// </summary>
    public static double InterfaceScale
    {
        get => Math.Clamp(File.GetValue("video", "interface_scale", UsualInterfaceScale).AsDouble(), SmallestInterface, LargestInterface);
        set => Set("video", "interface_scale", Math.Clamp(value, SmallestInterface, LargestInterface));
    }

    /// <summary>
    /// Whether the game fills the whole screen, as a window without a frame, so that it is quick to switch to other programs.
    /// F11 and Alt+Enter change it.
    /// </summary>
    public static bool IsFullScreen
    {
        get => File.GetValue("video", "full_screen", true).AsBool();
        set => Set("video", "full_screen", value);
    }

    /// <summary>Whether the mouse stays inside of the game while it can move the view at an edge, in a window as well as on a full screen.</summary>
    public static bool KeepsMouse
    {
        get => File.GetValue("video", "keeps_mouse", true).AsBool();
        set => Set("video", "keeps_mouse", value);
    }

    /// <summary>Whether the game asks before the player ends a turn in which armies of theirs could still move.</summary>
    public static bool AsksBeforeEndTurn
    {
        get => File.GetValue("game", "ask_before_end_turn", true).AsBool();
        set => Set("game", "ask_before_end_turn", value);
    }

    /// <summary>
    /// Whether champions choose spells and abilities by themselves at the beginning of a battle that the player leads. Abilities are
    /// there once in every battle, so whoever wants to choose does not have to say so each time before they are gone.
    /// </summary>
    public static bool ChampionsActAlone
    {
        get => File.GetValue("game", "champions_act_alone", true).AsBool();
        set => Set("game", "champions_act_alone", value);
    }

    /// <summary>Whether maps may explain the game to the player.</summary>
    public static bool Explains
    {
        get => File.GetValue("game", "explains", true).AsBool();
        set => Set("game", "explains", value);
    }

    /// <summary>All who took part in the last random world, or could have, the player first. Each of them is a <see cref="Covenant.Content.FactionWish"/> in one line.</summary>
    public static IReadOnlyList<string> Factions
    {
        get => File.GetValue("game", "factions", System.Array.Empty<string>()).AsStringArray();
        set => Set("game", "factions", value.ToArray());
    }

    /// <summary>How many rivals the last random world had.</summary>
    public static int Rivals
    {
        get => File.GetValue("game", "rivals", 1).AsInt32();
        set => Set("game", "rivals", value);
    }

    /// <summary>Id of the land of the last random world, or nothing if luck decided.</summary>
    public static string Landscape
    {
        get => File.GetValue("game", "landscape", string.Empty).AsString();
        set => Set("game", "landscape", value);
    }

    /// <summary>Id of the last difficulty, or nothing at first.</summary>
    public static string Difficulty
    {
        get => File.GetValue("game", "difficulty", string.Empty).AsString();
        set => Set("game", "difficulty", value);
    }

    /// <summary>The build of the game that ran here last, or nothing at first. See <see cref="OlderSaves"/>.</summary>
    public static string LastBuild
    {
        get => File.GetValue("game", "last_build", string.Empty).AsString();
        set => Set("game", "last_build", value);
    }

    /// <summary>Forgets and never writes the player's options, so a test is the same everywhere and leaves them alone.</summary>
    public static void UseForTest()
    {
        IsTest = true;
        File.Clear();
        InterfaceScale = 1;
        IsFullScreen = false;

        // The computer that runs the tests may be in use. Only the test of the window turns it on.
        KeepsMouse = false;

        // The tests end many turns on the map that explains the game, and turn both on where they look at them.
        AsksBeforeEndTurn = false;
        Explains = false;
    }

    private static double UsualInterfaceScale => Math.Max(1, Math.Max(DisplayServer.ScreenGetDpi() / 96.0, DisplayServer.ScreenGetSize().Y / 1080.0));

    private static ConfigFile Open()
    {
        ConfigFile file = new();
        Error error = file.Load(FilePath);
        if (error is not (Error.Ok or Error.FileNotFound))
        {
            GD.PushWarning($"Options could not be read ({error}). Using defaults.");
        }

        return file;
    }

    private static void Set(string section, string key, Variant value)
    {
        // A text or a list has to stay until the engine has copied it. See HandOver.
        using Variant kept = value;
        File.SetValue(section, key, kept);
        Error error = IsTest ? Error.Ok : File.Save(FilePath);
        if (error != Error.Ok)
        {
            GD.PushError($"Options could not be saved: {error}");
        }
    }
}
