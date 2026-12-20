using Godot;

namespace Covenant.Game;

/// <summary>Player options. Every change is written at once, so there is no way to lose one.</summary>
public static class Settings
{
    public const double SlowestSpeed = 0.5;
    public const double FastestSpeed = 10.0;
    public const double SpeedStep = 0.5;
    private const string FilePath = "user://settings.cfg";
    private static readonly ConfigFile File = Open();
    private static bool _isTest;

    /// <summary>Battle speed, where 1.0 is real time.</summary>
    public static double BattleSpeed
    {
        get => Math.Clamp(File.GetValue("game", "battle_speed", 2.0).AsDouble(), SlowestSpeed, FastestSpeed);
        set => Set("game", "battle_speed", Math.Clamp(Math.Round(value / SpeedStep) * SpeedStep, SlowestSpeed, FastestSpeed));
    }

    /// <summary>Size of text and buttons. It follows the screen until the player chooses.</summary>
    public static double InterfaceScale
    {
        get => Math.Clamp(File.GetValue("video", "interface_scale", Math.Max(1, DisplayServer.ScreenGetDpi() / 96.0)).AsDouble(), 0.75, 2.5);
        set => Set("video", "interface_scale", Math.Clamp(value, 0.75, 2.5));
    }

    /// <summary>Whether the game fills the whole screen. F11 and Alt+Enter switch it.</summary>
    public static bool IsFullScreen
    {
        get => File.GetValue("video", "full_screen", false).AsBool();
        set => Set("video", "full_screen", value);
    }

    /// <summary>The faction that the player put together last, as <see cref="FactionForm.Remember"/> wrote it.</summary>
    public static string Faction
    {
        get => File.GetValue("game", "faction", string.Empty).AsString();
        set => Set("game", "faction", value);
    }

    /// <summary>Forgets and never writes the player's options, so a test is the same everywhere and leaves them alone.</summary>
    public static void UseForTest()
    {
        _isTest = true;
        File.Clear();
        InterfaceScale = 1;
    }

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
        File.SetValue(section, key, value);
        Error error = _isTest ? Error.Ok : File.Save(FilePath);
        if (error != Error.Ok)
        {
            GD.PushError($"Options could not be saved: {error}");
        }
    }
}
