using Covenant.Core.Battles;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <summary>Says what captains expect of a battle, in words and as swords. Both come from the same forecast, so they always agree.</summary>
internal static class ForecastText
{
    public const string Thinking = "Your captains are weighing it up";

    /// <summary>What the swords on the map mean, for whoever asks.</summary>
    public const string Swords = "Swords beside the name of a place say what your captains expect if this army attacks it: "
        + "one for a victory that costs little, two if it costs much or can go either way, three for a defeat.";

    /// <summary>A victory is cheap if this much of the strength is left, in basis points.</summary>
    private const int Cheap = 7000;

    /// <summary>One sword for a victory that costs little, two for one that is dear or that nobody can be sure of, three for a defeat.</summary>
    public static Danger DangerOf(Forecast forecast) => forecast.Outlook switch
    {
        Outlook.Victory => forecast.Strength >= Cheap ? Danger.Weaker : Danger.Even,
        Outlook.LikelyVictory or Outlook.Open => Danger.Even,
        _ => Danger.Stronger,
    };

    /// <summary>A line that says who should win and what that costs, and a second one if the lord is in danger.</summary>
    public static string Describe(Forecast? forecast)
    {
        if (forecast is null)
        {
            return Thinking;
        }

        string words = forecast.Outlook switch
        {
            Outlook.Victory => $"Your captains expect: a victory, {Losses(forecast)}",
            Outlook.LikelyVictory => $"Your captains expect: probably a victory, {Losses(forecast)}",
            Outlook.LikelyDefeat => $"Your captains expect: probably a defeat, {Survivors(forecast)}",
            Outlook.Defeat => $"Your captains expect: a defeat, {Survivors(forecast)}",
            _ => "Your captains cannot tell: it can go either way",
        };
        return forecast.LordFalls == 0 ? words : $"{words}\nYour lord {(forecast.LordFalls * 2 > forecast.Battles ? "would" : "could")} fall";
    }

    /// <summary>The same words, and a line that is too wide goes on in the next one after its comma, not anywhere.</summary>
    public static string Broken(string words, float widest, Func<string, float> widthOf) => string.Join('\n', words.Split('\n').Select(line =>
    {
        int comma = widthOf(line) > widest ? line.LastIndexOf(", ", StringComparison.Ordinal) : -1;
        return comma < 0 ? line : $"{line[..(comma + 1)]}\n{line[(comma + 2)..]}";
    }));

    private static string Losses(Forecast forecast)
    {
        int lost = Rounded((forecast.Squads * 100) - forecast.Left);
        return lost > 0 ? $"about {(lost == 1 ? "one squad" : $"{lost} of {forecast.Squads} squads")} lost"
            : forecast.Strength >= FixedMath.Whole * 9 / 10 ? "hardly any losses"
            : forecast.Strength >= Cheap ? "some losses"
            : "heavy losses";
    }

    private static string Survivors(Forecast forecast)
    {
        // Figures are lost in every defeat, so "everybody" would never be true.
        int left = Rounded(forecast.Left);
        return forecast.Left == 0 ? "nobody would come back"
            : left == 0 ? forecast.Squads == 1 ? "with little hope to get away" : "few would come back"
            : left < forecast.Squads ? $"about {left} of {forecast.Squads} squads would get away"
            : forecast.Squads == 1 ? $"but your squad {(forecast.Left == 100 ? "would" : "could")} get away"
            : forecast.Left == forecast.Squads * 100 ? "but every squad would get away"
            : "but nearly every squad would get away";
    }

    /// <summary>From hundredths.</summary>
    private static int Rounded(int hundredths) => (hundredths + 50) / 100;
}

/// <summary>Says what captains expect of a battle as soon as they know.</summary>
internal sealed partial class ForecastLabel(Expectation expectation) : Label
{
    public override void _Ready()
    {
        HorizontalAlignment = HorizontalAlignment.Center;
        AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Resized += Tell;
        Tell();
    }

    public override void _Process(double delta)
    {
        if (expectation.Forecast is not null)
        {
            Tell();
        }
    }

    private void Tell()
    {
        Text = ForecastText.Broken(ForecastText.Describe(expectation.Forecast), Size.X, line => GetThemeFont("font").GetStringSize(line, fontSize: GetThemeFontSize("font_size")).X);
        AddThemeColorOverride("font_color", Banner.ColorOf(expectation.Forecast is { } forecast ? ForecastText.DangerOf(forecast) : Danger.Unknown));
        SetProcess(expectation.Forecast is null);
    }
}
